#!/usr/bin/env python3
"""compare_vina.py — 用官方 Vina 给我们的打分器做基准对拍（1HVR / XK2）

三件事，一次跑完：
  1. 从复合物 PDB 里拆受体/配体，转成 pdbqt
  2. `vina --score_only` 在**晶体原位**打分 —— 这是「同一姿态下两个打分函数谁更负」的对比
  3. 真跑一次柔性对接，给出最佳分数与到晶体姿态的 RMSD —— 这是「能不能找到正确构象」的对比

用法（容器内）:
    python compare_vina.py /work/1HVR.pdb XK2
本机原生环境:
    pipeline/_env/bin/python compare_vina.py UnityMolVR/Assets/StreamingAssets/1HVR.pdb XK2

输出: results/vina_compare.json + 终端表格
"""
import json
import os
import re
import subprocess
import sys
from pathlib import Path

import numpy as np

BOX_PAD = float(os.environ.get("CMP_BOX", "10"))          # 对接盒半边长 Å（配体最长维约 20 Å 时足够）
EXHAUSTIVENESS = 8
SEED = 42


def run(cmd, **kw):
    p = subprocess.run(cmd, capture_output=True, text=True, **kw)
    if p.returncode != 0:
        raise RuntimeError(f"{' '.join(map(str, cmd))}\n{p.stdout}\n{p.stderr}")
    return p.stdout


def split_pdb(pdb_path, resname, outdir: Path):
    """按 resname 把配体挑出来，其余当受体。返回 (rec_pdb, lig_pdb, lig_atom_count)"""
    rec, lig = [], []
    for line in Path(pdb_path).read_text(errors="ignore").splitlines():
        tag = line[:6].strip()
        if tag == "HETATM" and line[17:20].strip() == resname:
            lig.append(line)
        elif tag in ("ATOM", "HETATM"):
            rec.append(line)
    if not lig:
        raise SystemExit(f"在 {pdb_path} 里找不到 resname={resname} 的配体")
    rec_p, lig_p = outdir / "rec_raw.pdb", outdir / "lig_raw.pdb"
    rec_p.write_text("\n".join(rec) + "\nEND\n")
    lig_p.write_text("\n".join(lig) + "\nEND\n")
    n = sum(1 for l in lig if l.startswith(("ATOM", "HETATM")))
    return rec_p, lig_p, n


def pdbqt(rec_pdb, lig_pdb, outdir: Path):
    rec_q, lig_q = outdir / "rec.pdbqt", outdir / "lig.pdbqt"
    run(["obabel", str(rec_pdb), "-O", str(rec_q), "-xr"])
    run(["obabel", str(lig_pdb), "-O", str(lig_q), "-h"])
    return rec_q, lig_q


def coords(pdb_path, only_resname=None, model=1):
    """读 PDB/pdbqt 里第一个 MODEL 的重原子坐标（无氢）"""
    pts, in_model, seen = [], False, False
    for line in Path(pdb_path).read_text(errors="ignore").splitlines():
        if line.startswith("MODEL"):
            seen = True
            in_model = int(line.split()[1]) == model
            continue
        if not (line.startswith("ATOM") or line.startswith("HETATM")):
            continue
        if seen and not in_model:
            continue
        if only_resname and line[17:20].strip() != only_resname:
            continue
        el = (line[76:78].strip() or line[12:16].strip()[0]).upper()
        if el in ("H", "D"):
            continue
        pts.append([float(line[30:38]), float(line[38:46]), float(line[46:54])])
    return np.array(pts)


def parse_terms(stdout):
    """解析 --score_only 的四项分解"""
    terms = {}
    for line in stdout.splitlines():
        m = re.search(r"\(\d\)\s*([A-Za-z ]+?)\s*[:=]\s*(-?\d+\.?\d*)", line)
        if m:
            terms[m.group(1).strip().lower().replace(" ", "_")] = float(m.group(2))
        m2 = re.search(r"^Total\s+(-?\d+\.?\d*)", line.strip())
        if m2:
            terms["total"] = float(m2.group(1))
        m3 = re.search(r"^Estimated Free Energy of Binding\s*:\s*(-?\d+\.?\d*)", line)
        if m3:
            terms.setdefault("total", float(m3.group(1)))
    return terms


def main():
    if len(sys.argv) < 2:
        raise SystemExit(__doc__)
    pdb_path = Path(sys.argv[1]).resolve()
    resname = sys.argv[2] if len(sys.argv) > 2 else "XK2"
    outdir = Path(os.environ.get("CMP_OUT", Path.cwd() / "results" / "vina_cmp"))
    outdir.mkdir(parents=True, exist_ok=True)

    rec_p, lig_p, n_lig = split_pdb(pdb_path, resname, outdir)
    rec_q, lig_q = pdbqt(rec_p, lig_p, outdir)
    crystal = coords(lig_q)
    cen = crystal.mean(axis=0)

    # --- 1. 晶体原位 score_only ---
    # 这个 build 的 Vina 不认 --autobox，而且缺 box 时 center/size 会是未初始化垃圾值
    # （日志里能看见 X 2.1e-314），所以一律显式给盒。
    box = [
        "--center_x", f"{cen[0]:.3f}", "--center_y", f"{cen[1]:.3f}", "--center_z", f"{cen[2]:.3f}",
        "--size_x", f"{BOX_PAD*2:.1f}", "--size_y", f"{BOX_PAD*2:.1f}", "--size_z", f"{BOX_PAD*2:.1f}",
    ]
    so = parse_terms(run([
        "vina", "--receptor", str(rec_q), "--ligand", str(lig_q),
        "--score_only", *box,
    ]))

    # --- 2. 真对接 ---
    out_lig = outdir / "docked.pdbqt"
    log = outdir / "vina.log"
    # 注意：这个 build 没有 --log 选项（会报 unrecognised option），日志只能从 stdout 拿
    log_text = run([
        "vina", "--receptor", str(rec_q), "--ligand", str(lig_q),
        "--center_x", f"{cen[0]:.3f}", "--center_y", f"{cen[1]:.3f}", "--center_z", f"{cen[2]:.3f}",
        "--size_x", f"{BOX_PAD*2:.1f}", "--size_y", f"{BOX_PAD*2:.1f}", "--size_z", f"{BOX_PAD*2:.1f}",
        "--exhaustiveness", str(EXHAUSTIVENESS), "--seed", str(SEED),
        "--out", str(out_lig),
    ])
    log.write_text(log_text)
    docked = coords(out_lig, model=1)
    rmsd = float(np.sqrt(((docked - crystal) ** 2).sum(axis=1).mean())) if len(docked) == len(crystal) else float("nan")
    best = None
    for line in log_text.splitlines():
        if re.match(r"^\s*1\s+-?\d", line):
            best = float(line.split()[1])
            break

    res = {
        "pdb": str(pdb_path), "ligand_resname": resname, "ligand_atoms": n_lig,
        "center": [round(float(v), 3) for v in cen],
        "vina_score_only_crystal": so,
        "vina_docked_best": best,
        "rmsd_to_crystal_A": None if rmsd != rmsd else round(rmsd, 3),
        "box_half_size": BOX_PAD, "exhaustiveness": EXHAUSTIVENESS, "seed": SEED,
    }
    (outdir / "vina_compare.json").write_text(json.dumps(res, indent=2, ensure_ascii=False))

    print(f"\n配体 {resname}: {n_lig} 个重原子，质心 ({cen[0]:.2f}, {cen[1]:.2f}, {cen[2]:.2f})")
    print("── 晶体原位（同一姿态，只换打分函数）──")
    print(f"  Vina Total           {so.get('total')}")
    for k in ("gauss1", "gauss2", "repulsion", "hydrophobic", "hydrogen_bonding",
              "intermolecular", "internal", "torsional", "unbound"):
        if k in so:
            print(f"  {k:20s} {so[k]}")
    print("── 柔性对接（同一程序，看能否找回晶体构象）──")
    print(f"  Vina 最佳分数        {best} kcal/mol")
    print(f"  最佳姿态 → 晶体 RMSD {res['rmsd_to_crystal_A']} Å")
    print(f"\n写出 {outdir/'vina_compare.json'}")


if __name__ == "__main__":
    main()
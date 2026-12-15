"""用 RCSB 的化学组分 SMILES 当模板，把晶体里的配体补上正确键级，再交给 Meeko 生成 pdbqt。

为什么不能直接 obabel：obabel 从 PDB 猜键，会把 XK2 判成 10 个可旋转键（实际约 5 个），
对接结果不可信。

用法：python prep_ligand_meeko.py <complex.pdb> <RESNAME> <outdir>
前置：outdir 里要有 chemcomp_<RESNAME>.json（RCSB data API 的返回）
"""
import json, subprocess, sys
from pathlib import Path
from rdkit import Chem
from rdkit.Chem import AllChem

pdb, res, outdir = sys.argv[1], sys.argv[2], Path(sys.argv[3])
outdir.mkdir(parents=True, exist_ok=True)

comp = json.loads((outdir / f"chemcomp_{res}.json").read_text())
des = comp["rcsb_chem_comp_descriptor"]
smiles = des.get("SMILES_stereo") or des["SMILES"]
template = Chem.MolFromSmiles(smiles)
if template is None:
    raise SystemExit(f"模板 SMILES 解析失败: {smiles}")
template = Chem.AddHs(template)

lines = [l for l in open(pdb) if l.startswith("HETATM") and l[17:20].strip() == res]
block = "".join(l if l.endswith("\n") else l + "\n" for l in lines) + "END\n"
raw = Chem.MolFromPDBBlock(block, sanitize=False, removeHs=False)
print("crystal atoms:", raw.GetNumAtoms(), "template heavy:", template.GetNumAtoms())

fixed = AllChem.AssignBondOrdersFromTemplate(template, raw)
print("bond orders assigned:", fixed.GetNumBonds(), "torsions:", len(Chem.MolToSmiles(fixed)))
mol_path = outdir / "lig_correct.mol"
Chem.MolToMolFile(fixed, str(mol_path))

pdbqt = outdir / "lig_meeko.pdbqt"
r = subprocess.run(["mk_prepare_ligand.py", "-i", str(mol_path), "-o", str(pdbqt)],
                   capture_output=True, text=True)
print("meeko rc:", r.returncode, (r.stderr or r.stdout)[-400:])
if pdbqt.exists():
    txt = pdbqt.read_text()
    import re
    tors = re.findall(r"REMARK\s+(\d+) active torsions", txt)
    print("active torsions:", tors or "未标注", "| lines:", len(txt.splitlines()))
    print("wrote", pdbqt)

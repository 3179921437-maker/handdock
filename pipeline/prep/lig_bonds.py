"""从复合物 PDB 的 HETATM 里推断配体键级，输出 mol 文件供 meeko 用。

为什么需要：obabel 直接 PDB→PDBQT 会把可旋转键判多（1HVR/XK2 判成 10 个，
实际约 5 个），对接结果会明显变差。RDKit 用 DetermineBonds 能给出正确键级。
"""
import sys
from rdkit import Chem
from rdkit.Chem import rdDetermineBonds

pdb, resname, out = sys.argv[1], sys.argv[2], sys.argv[3]
lines = [l for l in open(pdb) if l.startswith("HETATM") and l[17:20].strip() == resname]
if not lines:
    raise SystemExit(f"no HETATM {resname}")
block = "".join(l if l.endswith("\n") else l + "\n" for l in lines) + "END\n"
m = Chem.MolFromPDBBlock(block, sanitize=False, removeHs=False)
print("atoms", m.GetNumAtoms())
# 电荷未知：PDB 里只给了重原子，净电荷要试。取第一个能成功定键级的。
ok = None
for chg in (0, -1, -2, -3, -4, 1, 2):
    probe = Chem.Mol(m)
    try:
        rdDetermineBonds.DetermineBonds(probe, charge=chg)
        ok = (probe, chg)
        break
    except Exception as e:
        last = e
if ok is None:
    raise SystemExit(f"所有电荷都失败，最后一次: {last}")
m, charge = ok
print("bonds ok:", m.GetNumBonds(), "charge:", charge)

mb = Chem.RemoveHs(m, sanitize=False)
Chem.SanitizeMol(mb)
print("smiles:", Chem.MolToSmiles(mb))
Chem.MolToMolFile(mb, out)
print("wrote", out)

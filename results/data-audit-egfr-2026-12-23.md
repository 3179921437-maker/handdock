# EGFR 宏观→微观线的数据真实性核查（2026-12-23）

**背景**：开题点评后，提议的叙事线是「人体 → 肺 → 肺癌细胞 → EGFR → ATP 口袋 → 1M17 / erlotinib」。
用户要求：**先确认所有数据是否真实齐全，不能瞎扯**。本文件只记录核查结果，未改工程。

## 结论（一句话）

分子层**完全坐实**：4 个 PDB 文件与 RCSB 官方文件逐字节相同；1M17 的配体 AQ4 就是 erlotinib；
4.5 Å 接触残基能复算出 ATP 口袋（铰链 Met769 在内）。
器官层**有可用的真实公开数据**：Z-Anatomy（CC BY-SA 4.0）有全人体 prefab 与肺；BodyParts3D（CC BY 4.0）也有左右肺和肺叶。
**唯一缺的是「细胞 + 膜上全长受体 + 突变态」这几层的真实 3D 数据**——没有可引用的数据集，
只能「示意」或用真实显微镜图（HPA，CC BY 4.0）。**不能说「每一层都是真实数据集」**。

## 1. PDB 文件与 RCSB 官方一致（sha256，2026-12-23 现场下载比对）

| 文件（UnityMolVR/Assets/StreamingAssets/） | sha256（本地 = RCSB 现场下载） |
|---|---|
| 1M17.pdb | `5b020cd186307d657de80611793554b074f6936a3443d33f81d9b1a58004962e` |
| 1HVR.pdb | `c8d3f238d3269a66823454d4681b71467b4677a18751ce094047961620b338cb` |
| 6LU7.pdb | `385497151c2c093d764ffbc694589c2c1db35be638e49d715d4d8af38903966e` |
| 6VXX.pdb | `0de64835498d4e8b52e35b59685a284b65e38c3e32bd14c769b05352ea87ee72` |

四份都 **SAME**（`https://files.rcsb.org/download/<ID>.pdb`）。工程里对它们的裁剪（只取 altLoc A、
去 H、去水、去杂原子、只留指定配体）在 `PdbLoader.cs:77–160`，是「展示/对接前的处理」，不是改数据。

## 2. 1M17 的元数据（RCSB API 实查）

- 标题：**Epidermal Growth Factor Receptor tyrosine kinase domain with 4-anilinoquinazoline inhibitor erlotinib**
- 方法 X-RAY DIFFRACTION；**分辨率 2.60 Å**；初始发布 2002-09-04
- 论文：J Biol Chem. 2002 Nov 29;277(48):46265-72，PMID **12196540**，doi 10.1074/jbc.M207135200
  （Stamos, Sliwkowski, Eigenbrot，Genentech）
- polymer entity 1：EGFR，片段 **tyrosine kinase domain (residues 671–998)**，Homo sapiens (9606)，
  UniProt P00533，**无 mutation 字段**（是野生型激酶 domain，不是 L858R/19del 突变体结构）
- 配体：nonpolymer entity 2，**comp_id AQ4**，formula **C22 H23 N3 O4**，MW 393.436，
  name "[6,7-BIS(2-METHOXY-ETHOXY)QUINAZOLINE-4-YL]-(3-ETHYNYLPHENYL)AMINE"；
  PDB 的 HETSYN 行明确写 **AQ4 ERLOTINIB**（就是 erlotinib 的化学名）
- 文件本身：ATOM 2511 个、HETATM 49 个（AQ4 29 + HOH 20），无氢。配体在 **AQ4 A 999**。

## 3. 「ATP 口袋」不是嘴上说的 —— 从 1M17 坐标复算

用官方 1M17，AQ4 29 个重原子与蛋白原子 ≤4.5 Å 的残基共 **17 个**：

| 残基 | 最近距离 Å | 残基 | 最近距离 Å |
|---|---|---|---|
| PRO770 | 3.11 | PHE771 | 3.84 |
| ASP831 | 3.11 | LEU694 | 4.04 |
| GLN767 | 3.15 | THR830 | 4.18 |
| GLY772 | 3.24 | VAL702 | 4.19 |
| ALA719 | 3.31 | LEU764 | 4.22 |
| LEU768 | 3.50 | LEU820 | 4.42 |
| THR766 | 3.53 | ILE765 | 4.45 |
| LYS721 | 3.70 | | |
| MET769（铰链） | 3.78 | GLU738 | 3.81 |

含铰链区 Met769、Lys721、Glu738 等，**与 ATP 结合裂缝的已知特征一致** →
「配体占据 ATP 口袋」有坐标层面的证据。PDB 也有 `REMARK 800 SITE_DESCRIPTION: BINDING SITE FOR RESIDUE AQ4 A 999`。
（把「它就是 ATP 口袋」写进文案，可引 FDA 的 MOA：erlotinib 可逆抑制 EGFR kinase activity。）

## 4. 药与适应症（FDA 标签，openFDA 实查）

`https://api.fda.gov/drug/label.json?search=openfda.generic_name:"erlotinib"&limit=1`

- 适应症：**metastatic non-small cell lung cancer（NSCLC）**，EGFR **exon 19 deletions** 或
  **exon 21 (L858R) substitution**（FDA 批准的检测），一线/维持/之前至少一种化疗后；另可用于
  局部晚期不可切除或转移性胰腺癌（与吉西他滨联用）。
- MOA 原文：**「Epidermal growth factor receptor (EGFR) is expressed on the cell surface of both
  normal and cancer cells… Erlotinib reversibly inhibits the kinase activity of EGFR…」**
  并且「对 exon 19 缺失 / L858R 突变亲和力 **高于** 野生型」。

> ⚠️ 用语要准：1M17 是**野生型 1M17 激酶 domain** 的结构；不能说它是 L858R 突变结构。
> 能说的是「erlotinib 是一个真实的 NSCLC 靶向药，1M17 是它与 EGFR 激酶 domain 的共晶」。

## 5. 人体 / 肺：真实公开解剖数据（已拿到文件）

### Z-Anatomy（CC BY-SA 4.0，GitHub `LluisV/Z-Anatomy` 的 `PC-Version` 分支）

- LICENSE / README 写 **CC BY-SA 4.0**；models 目录：
  `Resources/Models/FBX/{VisceralSystem100.fbx, SkeletalSystem100.fbx, MuscularSystem100.fbx, …}`
- 仓库 tree 有 `Z-Anatomy PC/Assets/Prefabs/@Human Body.prefab`、`…/Models/Layers/Skin/Skin-1.txt … Skin-10.txt`、
  `…/Visceral/Lung*.mat`、`Resources/Descriptions/…/Lungs.txt`、`Right lung.txt`、左肺段 etc.
- 已下载 `VisceralSystem100.fbx`（**18,401,708 B**，gh-proxy.com），`strings` 验证含
  `Left lung` / `Right lung` / `Superior lobe of right lung` / 各肺段与 `segmental bronchus`。
- 已下载 `Regions of human body100.fbx`（4,433,260 B），含 body regions（arm/leg/head/torso…）。
- 未下载完整 Unity 工程（约 800 MB）——只查 tree + 两个 FBX。

### BodyParts3D（备选，CC BY 4.0 —— 2025-02-25 许可更改为 CC BY 4.0）

- README：https://dbarchive.biosciencedbc.jp/data/bodyparts3d/LATEST/README_e.html
- 署名要求原文：「BodyParts3D, © The Database Center for Life Science licensed under CC Attribution 4.0 International」
- `partof_parts_list_e.txt` 实查有：**right lung** FMA7309→BP9359、**left lung** FMA7310→BP9417、
  upper/lower lobe 等（FMA7333/7337/7370/7371/7383）；下载 `partof_BP3D_4.0_obj_99.zip`。

### Human Protein Atlas（真实的肺癌病人 IHC 图，CC BY 4.0）

- 页面 HTTP 200：`https://www.proteinatlas.org/ENSG00000146648-EGFR/cancer/lung+cancer`
- 许可页原文：HPA 数据库受版权部分 **CC BY 4.0**。
- 用途：**真实显微镜图**（2D），不是 3D 细胞模型。

## 6. 缺口（必须说清的）

| 层 | 有没有真实数据 | 结论 |
|---|---|---|
| 人体 | Z-Anatomy prefab/skin + Regions FBX | ✅ 有（CC BY-SA 4.0） |
| 肺 | Z-Anatomy Visceral FBX；BodyParts3D 左右肺 | ✅ 有 |
| 「肺癌细胞」3D | — | ❌ 没找到权威可引用的 3D 细胞数据集 → 只能**示意**/用 HPA 真实切片图 |
| EGFR 全长 / 细胞膜上二聚体 | 本次未取；1M17 只有 671–998 的 kinase domain | ❌ 不能直接说「真实的全长受体」 |
| 突变态（L858R/19del）结构 | 1M17 是 WT | ❌ 不能说结构是突变体 |
| EGFR kinase + ATP 口袋 + erlotinib | 1M17、AQ4 逐字节核对 + 接触复算 | ✅ 完全坐实 |

所以「所有数据是否真实齐全」的诚实答案：**分子层齐全且真；器官层有真数据；细胞/膜/突变态不齐全**。
如果要求「每一层都必须有真实数据集」，这条线**做不到**；如果接受「器官=真实解剖数据，分子=真实
结构 + 真实药，细胞/膜只是示意过渡」，则可以开工。

## 7. 下一步

- 等用户拍板：是否接受「示意层」；若不接受，则去掉细胞/膜层，直接从「肺 → 我们已有的 EGFR 激酶口袋」。
- 若要开工：先拿 Z-Anatomy 的肺 FBX 进工程（需验证 Unity 导入体积/性能），人体 prefab 是否要整套 skin 需再测。
- 撰写文案时的规范：凡「真实来源」的句子写 PDB ID / 数据集名 / 许可证；示意层写「示意」二字。

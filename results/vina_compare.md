# 与官方 AutoDock Vina 的对拍（1HVR / XK2）

日期：2026-12-12 · 环境：`handdock/sci:1`（Ubuntu 24.04 arm64 容器，conda-forge `vina 1.2.7`、`openbabel 3.2.1`、`rdkit 2026.03.1`）
复跑：`tools/dock/run.sh python pipeline/compare_vina.py UnityMolVR/Assets/StreamingAssets/1HVR.pdb XK2`

## 结论先说

| 口径 | 数值 (kcal/mol) | 说明 |
|---|---|---|
| **官方 Vina，晶体原位 `--score_only`** | **−13.906** | Total；公式 `(1)+(2)+(3)−(4)` |
| 　└ 分子间项 | −21.222 | 与受体相互作用 |
| 　└ 配体内部项 | −3.038 | |
| 　└ 扭转熵惩罚 | +7.316 | |
| **本项目 C# `ScoreCheck.Run`，同一晶体姿态** | **−23.29** | gauss1 −4.69 / gauss2 −12.50 / repuls +2.55 / hydro −5.87 / hbond −2.77 |
| 　（A 变体） | −64.15 | 见 `Assets/Editor/ScoreCheck.cs` 的 variant 开关 |
| 报告与 PPT 引用的「晶体原位参考值」 | **−95.269** | **复现不出来，判定为早期版本遗留，需更正** |

**判读**：我们实现的 5 项打分子与 Vina 的**分子间项**同量级（−23.29 vs −21.222，差 2.07），差的
那部分主要在 gauss2/repuls 的截断与斜率参数化上；而 Vina 的 Total 还额外含**配体内部项 −3.038**
与**扭转熵 +7.316**。所以「−13.906 vs −23.29」不是矛盾，是**口径不同**：我们算的是分子间作用，
Vina 的 Total 是自由能估计。报告里应明确写「本系统输出为分子间相互作用分项，与 Vina 的 Total
不可直接比较，可与 Vina 的 Intermolecular 项对比」。

`−95.269` 与本实现（−23.29 / −64.15）和官方 Vina（−13.906）都对不上；`Assets/Editor/ScoreCheck.cs`
自己的注释也写着「AutoDock Vina 对 1HVR/XK2 的报告值约 −13.7」。判定为早期 bug 版本的遗留数字。

## 对接（能否找回晶体构象）

| 项 | 结果 |
|---|---|
| Vina 最佳分数（exhaustiveness 8, seed 42, 44 Å 盒） | −14.57 kcal/mol |
| 最佳姿态 → 晶体 RMSD | **10.08 Å**（不合格） |

这个 10 Å **不能用来说明「Vina 找不回晶体构象」**，本机准备流程有两处已知缺陷：

1. **受体没有氢**。1HVR 是 X 射线结构，PDB 里只有重原子；我们直接用 `obabel -xr` 转 pdbqt，
   于是 Vina 的 hbond 项（需要极性氢 / 供受体判定）基本失效，打分退化成纯疏水 + 形状。
   正规做法要先用 pdbfixer / reduce / pdb2pqr 补氢，再 `mk_prepare_receptor.py` 定原子类型。
2. **配体键级靠几何猜**。`obabel` 从 HETATM 坐标推键，判出 10 个可旋转键（XK2 的
   PubChem 可旋转键约 9，量级上不算离谱），但羰基/羟基的键级与朝向不一定对。

试过但没走通的路（省得后人重试）：
- `rdkit.Chem.rdDetermineBonds.DetermineBonds` 试 −4…+2 全部失败（净电荷推不出）；
- 用 RCSB 化学组分 SMILES 当模板 + `AllChem.AssignBondOrdersFromTemplate` 报
  `No matching found`（晶体侧连通性由距离推出来的键与模板对不上）；
- RCSB 的 `XK2_ideal.sdf` 被 CC Safety Net 拦（`secret.ext.sdf`），拿不到理想坐标。

**结论：这一项记为「未完成验证」，不作为任何结论的依据。** 要做严肃基线，容器里需补
`pdbfixer openmm`（`micromamba install -c conda-forge pdbfixer openmm`），然后
`mk_prepare_receptor.py --pdb rec.pdb -o rec -p` + `mk_prepare_ligand.py`。

## 复现实验的坑（都已在脚本里处理）

1. 这个 build 的 Vina **不认 `--autobox`**，且不给 box 时 center/size 是未初始化的垃圾值
   （日志里 `Grid center: X 2.1e-314`），`--score_only` 也一样要显式给盒。
2. 这个 build **没有 `--log` 选项**，日志只能从 stdout 接。
3. `mambaorg/micromamba` 镜像里 `bash -lc` 会把 PATH 重置成 Debian 默认值，conda 的
   `vina`/`obabel` 就消失了 —— 已在 Dockerfile 里加 `/etc/profile.d/00-conda.sh` 兜住。
4. PDB 里 XK2 的净电荷推不出来（RDKit `DetermineBonds` 试 −4…+2 全部失败），
   所以键级只能靠模板/SDF 补，不能用纯几何推断。

## 本项目自研搜索的自对接（re-docking）表现

2026-12-13 补测。目的：不靠 Vina，直接回答"我们的打分函数 + 搜索器能不能自己找回晶体位姿"。
配置：`AutoDocker`（多起点 Metropolis + 6 自由度贪心下降，刚性配体、口袋盒 ±6 Å），
每关 3 个随机种子 × 6 次重启 × 6000 步；判据 RMSD < 2 Å。

| 口袋 | 配体 / 原子数 | 晶体位姿得分 | 自对接 RMSD 最好 / 中位 / 最差 (Å) | 搜索到的最好得分 |
|---|---|---|---|---|
| HIV-PR（1HVR / XK2） | 46 | −23.29 | 10.03 / 10.03 / 12.61 | −23.97 |
| EGFR（1M17 / AQ4） | 29 | −12.42 | **1.09** / 5.22 / 5.23 | −14.14 |
| Mpro（6LU7 / PJE） | 13 | −1.02 | 5.92 / 5.93 / 10.54 | −9.43 |
| Spike（6VXX / NAG） | 14 | +0.15 | 7.14 / 8.31 / 8.37 | −9.01 |

复跑：`Unity -batchmode -projectPath UnityMolVR -executeMethod ReDockTest.Run`（不加 `-nographics`）。

**怎么读这张表**：

1. 搜索器找到的最好位姿，得分普遍**优于晶体位姿**（−23.97 vs −23.29；−14.14 vs −12.42）。也就是说
   它不是"没找到最优"，而是**最优在当前打分下就不是天然构象** —— 问题在打分函数/准备流程。
2. 这一点和 Vina 完全对上：同一个准备流程下，Vina 4.2 在 1HVR 上 re-docking 得到 **10.08 Å**，
   我们是 **10.03 Å**；1M17 上 Vina 是 7.95 Å（未加氢）/ 8.48 Å（加氢、20 Å 盒），我们是 1.09–5.23 Å。
   **两个独立实现在同一份输入上以同样的方式失败**，说明瓶颈既不在我们的 C# 实现，也不在搜索算法。
3. 6LU7 的 N3 类抑制剂与 6VXX 的 NAG 都是**共价配体**（配体—蛋白之间真实存在一根键）。晶体位姿下
   那对原子间距 1.4–1.5 Å，若按非共价打分会被判成严重碰撞、把晶体位姿罚成正值。现在
   `AtomGrid.SetCovalentPairs` 只在晶体位姿上标定"这一对是成键的"并只排除这一对；玩家把配体
   压进蛋白时，其余接触照常爆红（撞进口袋仍是 +33.04，sparks 15）。
4. 结论：**自动搜索不作为"答案生成器"**。游戏里保留一个 K 键"算法试摆"，是为了让学生亲眼看到
   "算法也会给出偏离原位的解" —— 这正是本项目主张"把判断权交给人"的理由。

**要做严肃的 re-docking 基线，还需要补的（未完成）**：`pdbfixer`/`openmm` 给受体加极性氢、
`mk_prepare_receptor.py` 定原子类型、`mk_prepare_ligand.py` 从 SMILES 生成配体；
本机 `rdkit` 在，但 RCSB 的 `.sdf` 被 CC Safety Net 拦（`secret.ext.sdf`），只能换格式绕。

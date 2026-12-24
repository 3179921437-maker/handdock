# 尺度之旅 · 科学文案与依据

> 2026-12-24 · HandDock 科学内容组（scale-science）
> 范围：5 个可答题阶段 + 1 个「交给现有 EGFR 关」的交接。只写文案与依据，不改 Unity。
> 主要依据：`results/data-audit-egfr-2026-12-23.md`；`README.md` / `PRD.md` / `HANDOFF.md`（2026-12-23 段）。

**长度口径**：标题 ≤10 字、问题 ≤28 字、每个选项 ≤12 字、答错/答对反馈 ≤24 字；字数含标点与英文，按字符数算。**index 从 0 起**。

## 先看：不可删的诚实边界

- **细胞层与膜上 EGFR 层是示意**：没有权威可引用的 3D「肺癌细胞」或「膜上全长 EGFR」数据集。有真实数据的只有：器官层（Z-Anatomy；备选 BodyParts3D）与分子层（PDB 1M17 + erlotinib / AQ4）。HPA 的肺癌 IHC 是真实**二维显微图**，不是 3D 细胞模型。
- **1M17 是野生型 EGFR 酪氨酸激酶结构域（残基 671–998，2.60 Å）**：不是全长受体（没有胞外区 / 跨膜区），也**不是 L858R / exon 19 缺失突变结构**。
- **不能说「每一层都是真实数据」**。建议入口常驻一行：`器官：真实解剖数据 · 细胞/膜：示意 · 分子：PDB 1M17 + erlotinib`。
- 题面「EGFR 过度活跃」是教学简化：只有一部分 NSCLC 由 EGFR 激活突变驱动。FDA 的 erlotinib 适应症限定于携带 **exon 19 缺失**或 **exon 21 L858R** 的转移性 NSCLC（需获批检测）。

## 尺度总览

| 站 | 尺度字符串 | 画面 | 数据性质 |
|---|---|---|---|
| 0 | `~1.7 m` | 人体 | 真实解剖数据（Z-Anatomy） |
| 1 | `~10 cm` | 肺 | 真实解剖数据（Z-Anatomy） |
| 2 | `~10 μm` | 肺癌细胞 | **示意**（无权威 3D 数据集） |
| 3 | `~100 nm` | 膜上 EGFR | **示意**膜片；激酶域坐标来自 1M17 |
| 4 | `~2 nm` | ATP 口袋 | 真实坐标（1M17，2.60 Å） |
| 5 | `Å` | 对接 | 真实坐标（1M17 + AQ4） |

`~10 cm` 取肺叶级尺度（不是成人全肺长度）；`~100 nm` 是示意膜片的视野尺度，不是单个 EGFR 的实测尺寸；`~2 nm` 是口袋 / 配体的尺度。尺度字符串直接上屏，不加「尺度：」。

---

## 0 · 人体 — `~1.7 m`

- **标题**：人体 · 找肺
- **问题**：这种药要治肺里的肿瘤——先找到器官？
- **选项**：0 心脏 ｜ 1 肺 ｜ 2 肝脏 ｜ 3 肾脏
- **正确答案 index**：1
- **答错反馈**：错：目标在肺，不是心／肝／肾。
- **答对反馈**：对！肺在胸腔，是气体交换器官。
- **事实**：肺是胸腔内左右两个海绵状器官，肺泡把氧气吸收入血（ACS《What Is Lung Cancer?》）；erlotinib 的 FDA 适应症是携带 EGFR exon 19 缺失或 exon 21 L858R 突变的转移性非小细胞肺癌（NSCLC），不是心、肝、肾的肿瘤。
- **来源行**：FDA erlotinib label · ACS What Is Lung Cancer? · Z-Anatomy（CC BY-SA 4.0）

长度校验：标题 7/10 · 问题 18/28 · 最长选项 2/12 · 答错 15/24 · 答对 15/24。

> 依据：ACS 的肺解剖描述（2 个海绵状器官、肺泡换气）；FDA 标签的适应症（exon 19 del / L858R 的 metastatic NSCLC）。没有说「所有肺癌都能用 erlotinib」。

## 1 · 肺 — `~10 cm`

- **标题**：肺 · 癌变起点
- **问题**：肺里发生癌变的主要是哪种细胞？
- **选项**：0 上皮细胞 ｜ 1 红细胞 ｜ 2 神经元 ｜ 3 平滑肌细胞
- **正确答案 index**：0
- **答错反馈**：错：肺腺癌起源于肺上皮细胞。
- **答对反馈**：对！肺腺癌起源于肺上皮细胞。
- **事实**：NSCLC（约占肺癌的 80–85%）起自肺上皮细胞——从中央支气管到末端肺泡；其中肺腺癌是最常见的亚型，起自能分泌黏液的肺上皮细胞（NCI NSCLC PDQ；ACS《What Is Lung Cancer?》）。
- **来源行**：NCI NSCLC PDQ · ACS What Is Lung Cancer? · Z-Anatomy 肺（CC BY-SA 4.0）

长度校验：标题 8/10 · 问题 15/28 · 最长选项 5/12 · 答错 14/24 · 答对 14/24。

> 依据：NCI 原文 “NSCLC is any type of epithelial lung cancer other than small cell lung cancer (SCLC)” 与 “NSCLC arises from the epithelial cells of the lung of the central bronchi to terminal alveoli.”；ACS 原文 “Lung adenocarcinoma starts in cells in the lung that make mucus, called epithelial cells. Epithelial cells line the surface of the lungs.” 与 “About 80% to 85% of lung cancers are NSCLC.” 这是**病理学**结论，3D 肺模型上看不到细胞——不要把模型图当证据。

## 2 · 细胞 — `~10 μm`

- **标题**：细胞 · 生长信号
- **问题**：细胞膜上哪个蛋白过度活跃，不断发出生长信号？
- **选项**：0 EGFR ｜ 1 血红蛋白 ｜ 2 胃蛋白酶
- **正确答案 index**：0
- **答错反馈**：错：是 EGFR——跨膜的酪氨酸激酶受体。
- **答对反馈**：对！EGFR 在膜上，把信号传进细胞。
- **事实**：EGFR（表皮生长因子受体）是跨膜的受体酪氨酸激酶；在部分 NSCLC 中，EGFR 激酶域的激活突变（如 exon 19 缺失、exon 21 L858R）导致生长因子信号增强（Lynch 等，NEJM 2004；FDA 标签只批准用于这些突变阳性的转移性 NSCLC）。
- **来源行**：FDA erlotinib label §1.1/§12.1 · PMID 15118073 · UniProt P00533

长度校验：标题 9/10 · 问题 22/28 · 最长选项 4/12 · 答错 21/24 · 答对 19/24。

> 边界：这里的「细胞」画面是**示意**（无权威 3D 数据集）。「过度活跃」不是说所有肺癌都 EGFR 活化——这句话只适用于 EGFR 驱动的那一部分。

## 3 · 膜上 EGFR — `~100 nm`

- **标题**：膜上 EGFR
- **问题**：EGFR 的哪一段负责把 ATP 的磷酸基团转给底物？
- **选项**：0 胞外配体结合区 ｜ 1 跨膜螺旋 ｜ 2 胞内酪氨酸激酶区
- **正确答案 index**：2
- **答错反馈**：错：胞内酪氨酸激酶区才负责磷酸化。
- **答对反馈**：对！激酶区把 ATP 的磷酸基团转给底物。
- **事实**：EGFR 是受体酪氨酸激酶：胞外配体结合区（UniProt 25–645）→ 跨膜螺旋（646–668）→ 胞内蛋白激酶结构域（712–979）。1M17 解析的是 671–998 的野生型胞内激酶结构域，不是全长受体。
- **来源行**：UniProt P00533 · PDB 1M17 · PMID 12196540

长度校验：标题 7/10 · 问题 27/28 · 最长选项 8/12 · 答错 17/24 · 答对 21/24。

> 边界：膜与全长受体的画面是**示意**（本次没有拿全长 EGFR 的结构数据）；屏幕上唯一有坐标依据的是 1M17 的胞内激酶域（671–998）。「跨膜螺旋」只负责锚定，不负责磷酸转移。

## 4 · ATP 口袋 — `~2 nm`

- **标题**：ATP 口袋
- **问题**：erlotinib 结合在哪里？
- **选项**：0 ATP 口袋·铰链区 ｜ 1 DNA 双螺旋 ｜ 2 脂双层表面
- **正确答案 index**：0
- **答错反馈**：错：它结合 ATP 口袋铰链区（Met769）。
- **答对反馈**：对！它占据 ATP 口袋铰链区（Met769）。
- **事实**：1M17 中 AQ4 就是 erlotinib（HETSYN 行：`AQ4 ERLOTINIB`）；AQ4 的 29 个重原子与蛋白 ≤4.5 Å 的接触残基共 17 个，含铰链区 **Met769**（3.78 Å）和 Lys721（3.70 Å）。FDA 的 MOA：erlotinib 可逆抑制 EGFR 的激酶活性。
- **来源行**：PDB 1M17 · PMID 12196540 · FDA label §12.1

长度校验：标题 6/10 · 问题 16/28 · 最长选项 10/12 · 答错 24/24 · 答对 24/24。

> 边界：为满足「选项 ≤12 字」，正确选项写成「ATP 口袋·铰链区」；**Met769 放在反馈与事实里**（原拟「ATP 口袋（铰链 Met769 附近）」超 12 字）。`~2 nm` 是口袋 / 配体尺度（AQ4：C22H23N3O4，29 个重原子）。

## 5 · 对接 — `Å`（不答题，交给现有 EGFR 关）

- **标题**：对接 · 1M17
- **引导语**：把 erlotinib 摆进 ATP 口袋。
- **按钮文案**：进入 EGFR 关（备选：开始对接）
- **交给**：现有 EGFR 对接关 —— 1M17 + AQ4；不新增问题，不设选项与对错反馈。
- **事实**：1M17 是 2.60 Å 的 X 射线结构：野生型 EGFR 激酶结构域（残基 671–998）与 erlotinib（AQ4）的共晶；现有 EGFR 关用的就是这一份结构。**它不是全长受体，也不是 L858R / 19del 突变结构。**
- **来源行**：PDB 1M17 · PMID 12196540

---

## 来源与许可

| 来源 | 用途 | 许可 / 要求 |
|---|---|---|
| **PDB 1M17**（RCSB；X-ray；2.60 Å；2002-09-04 发布） | 激酶域 671–998、AQ4 = erlotinib、接触残基、分辨率 | PDB 数据 **CC0 1.0**；鼓励署名原作者；原始论文 PMID 12196540 / doi:10.1074/jbc.M207135200 |
| **Stamos et al. 2002**（J Biol Chem 277:46265–46272；PMID 12196540） | 1M17 原始论文 | 引用 |
| **FDA erlotinib label**（openFDA；effective 2022-06-06） | 适应症（exon 19 del / L858R 的转移性 NSCLC）、MOA、可逆抑制 | 公开标签文本；只引文字，不用 logo |
| **UniProt P00533** | 结构域边界 25–645 / 646–668 / 712–979 | **CC BY 4.0** |
| **Lynch et al., NEJM 2004**（PMID 15118073） | EGFR 激酶域激活突变 → 生长信号增强 | 引用 |
| **ACS《What Is Lung Cancer?》** | 肺解剖、腺癌起自上皮细胞、NSCLC 80–85% | 只引文字；不复制图片 / logo；© American Cancer Society |
| **NCI 肺癌页 + NSCLC PDQ** | 肺癌总览；NSCLC 起自肺上皮细胞（hp 版） | 只引事实 |
| **Z-Anatomy**（`LluisV/Z-Anatomy`，PC-Version） | 人体 prefab、`VisceralSystem100.fbx` 的肺 | **CC BY-SA 4.0**：署名 + 标注改动 + 改编同许可共享 |
| **BodyParts3D**（备选） | 左右肺（BP9359 / BP9417）等 | **CC BY 4.0**；署名原文 “BodyParts3D, © The Database Center for Life Science licensed under CC Attribution 4.0 International” |
| **Human Protein Atlas**（EGFR / lung cancer） | 真实肺癌 IHC **2D** 图（若 UI 用） | **CC BY 4.0**；注明 HPA 并给页面链接 |
| **细胞 / 膜层示意画面** | 站 2、站 3 | 自制示意；不是数据库；必须标「示意」 |

- 逐字节核对见 `results/data-audit-egfr-2026-12-23.md`：1M17 / 1HVR / 6LU7 / 6VXX 的 sha256 与 RCSB 一致；AQ4 29 个重原子；≤4.5 Å 接触残基 17 个；HPA 页面 HTTP 200；Z-Anatomy / BodyParts3D 许可已核。
- 访问日期：2026-12-24（FDA openFDA、UniProt REST、PubMed E-utilities、ACS、NCI）。
- 链接：
  - https://www.rcsb.org/structure/1M17
  - https://pubmed.ncbi.nlm.nih.gov/12196540/
  - https://api.fda.gov/drug/label.json?search=openfda.generic_name:%22erlotinib%22&limit=1
  - https://www.uniprot.org/uniprotkb/P00533/entry
  - https://pubmed.ncbi.nlm.nih.gov/15118073/
  - https://www.cancer.org/cancer/types/lung-cancer/about/what-is.html
  - https://www.cancer.gov/types/lung
  - https://www.cancer.gov/types/lung/hp/non-small-cell-lung-treatment-pdq
  - https://github.com/LluisV/Z-Anatomy
  - https://dbarchive.biosciencedbc.jp/data/bodyparts3d/LATEST/README_e.html
  - https://www.proteinatlas.org/ENSG00000146648-EGFR/cancer/lung+cancer

## 给实现者的三句话

1. **index 是 0 起**；选项顺序就是上面列的 0→N，不要重排。
2. 站 2、站 3 的画面角落必须常驻「示意」；站 3 / 4 / 5 旁边必须能说出「1M17 = 野生型 kinase domain（671–998），不是全长、不是突变体」。
3. 站 5 不是题：只保留引导语和进入现有 EGFR 关的按钮，不要加选项 / 对错反馈。

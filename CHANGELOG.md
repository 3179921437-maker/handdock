# CHANGELOG — HandDock

本文件记录**对外交付的版本**。每个版本必须能对上：git tag、三平台产物、`Logs/regress/` 的回归记录。
写法参考 Keep a Changelog；版本号以 `UnityMolVR/ProjectSettings/ProjectSettings.asset` 的
`bundleVersion` 为唯一来源（界面上的 `vX.Y.Z` 由 `AppVersion` 读取 `Application.version`）。

---

## v0.4.0 — 2026-12-24

主题：**开场 · 序章「尺度之旅」重做 —— 从「答题关卡」变成作品启动即入的可交互 3D 开场**
（用户反馈：整合进作品的开头流程、不做成单独的答题关卡；要可交互场景和转场动画）。

### Changed

- **`ScaleJourney.cs` 重做**：同一 3D 场景的六站，去掉选项题与对错反馈。每站一枚发光目标，
  鼠标点中（射线命中 / 屏幕距离 ≤46 px）→ 0.9 s 镜头 dive（FOV 36°→25°，朝目标推进）
  → 1.15 s 下一尺度 reveal（0.82→1.0）→ 文案淡入；转场中忽略点击，点偏只给重试提示。
- **启动即入**：`GameApp.ShouldPlayIntro()` / `IntroOnBoot`（默认开）：启动自动进入序章；
  `-skipintro` / `-autoshot` / `-selftest-back` 不自动播，editmode 测试停在选关
  （`IntroForceInEditMode` 可强制验「启动即入」）。
- `ESC` 随时跳过回选关；走到第 5 站出现「进入选关」按钮 → 选关页；选关脚注改「5 重看序章」。
- 版面重排：顶栏（章节 / 范围 / 口径 / ESC）、尺标、标题、说明、指令、底部提示；
  第 5 站隐藏反馈行给按钮让位；`ScaleJourneyTest` / `ShotScale` 按新交互重写（新增 dive/reveal 中段截图）。
- `ScaleJourneyTest` 重写（388 条 PASS）：点偏/点中、转场吃输入、ESC/Enter、primitive 兜底、启动即入、版面。
- 文档与版本号：0.4.0。

### Tests

- 核心回归 **20/20 PASS**：`Logs/regress/regress-20261224-213158.txt`。
- 六站截图 + dive / reveal 中段经 modlens 复核。

### Known / not done

- 示意层仍为示意；1M17 是野生型激酶结构域，不是全长/突变体（同 v0.3.0 口径）。

---

## v0.3.0 — 2026-12-24

主题：**尺度之旅 —— 从器官到分子**（人体 → 肺 → 细胞 → 膜上 EGFR → ATP 口袋 → 1M17）。

### Added

- **尺度之旅**（`Assets/Scripts/ScaleJourney.cs` + `GameApp.cs`）
  - 选关页按 `5` 进入；六站 `~1.7 m → ~10 cm → ~10 μm → ~100 nm → ~2 nm → Å`：
    人体 · 找肺 → 肺 · 癌变起点 → 细胞 · 生长信号 → 膜上 EGFR → ATP 口袋 → 对接 · 1M17。
  - 每站一道选择题：答错给反馈不前进；答对后 Enter / 空格才继续放大。第 6 站「对接 · 1M17」
    没有选项，只有「把 erlotinib 摆进 ATP 口袋。」与「进入 EGFR 关」→ `StartLevel(1)`。
  - 每站有尺标（当前尺度黄色高亮）、事实 / 来源、常驻口径「器官：真实解剖数据 · 细胞/膜：示意 ·
    分子：PDB 1M17 + erlotinib」；stage 2/3 标「示意」；stage 3–5 写明「1M17 = 野生型 kinase
    domain（671–998），不是全长、不是突变体」。
  - 3D：stage 0 用真 `Scale/body`（Z-Anatomy 肌肉人体，1.70 m）并高亮 `Scale/lung`；
    stage 1 用真 `Scale/lung`；stage 2–4 是程序化示意体（细胞 / 膜 / 口袋）。AnimEnv.On=false
    时瞬时到位；`ScaleJourney.DisableModelResources` 的 primitive 兜底路径也过测试。
  - 输入：`1`–`4` 选项（也可点按钮）、`Enter` / 空格继续、`ESC` 回选关；
    `ScaleJourney.Active` 期间 `GameApp` 的全局热键整体让位。
- **解剖资产管线** `tools/scale-assets/`（Blender 5.2.3 无头脚本，Z-Anatomy → Unity）
  - `Scale/body.fbx` 27,630 tris / 14,803 verts（MuscularSystem100，683 mesh join → Decimate，1.70 m）
  - `Scale/lung.fbx` 27,498 tris / 13,817 verts（Visceral100 五叶 join，材质 LungLeft / LungRight）
  - `results/scale-preview/body.png`、`lung.png`；`results/scale-assets.md`（数字 / 许可 / 坑）
- **`docs/scale-journey-science.md`**：五题文案 + 答题反馈 + 事实 + 一手来源
  （FDA label / UniProt P00533 / PMID 12196540 / 15118073 / ACS / NCI）+ 许可表。
- **`Assets/Editor/ShotScale.cs`**：六站实机截图脚本（batchmode，1280×720）。
- **`Assets/Editor/ScaleJourneyTest.cs`**：按 5 进入 → 错题不前进 → 答对继续 → ESC → 交棒
  EGFR 关 → 禁用真资源兜底路径。

### Tests

- 核心回归 **20/20 PASS**：`Logs/regress/regress-20261224-195752.txt`
  （原 19 + `ScaleJourneyTest`）；`ScaleJourneyTest` 单独一轮 332 条 PASS（`regress-20261224-195626.txt`）。
- 六站截图经 modlens 复核（stage 0 人体 / 肺在画面、文字不越界）。

### Changed

- `GameApp.cs`：选关脚注加「5 尺度之旅」；`StartScaleJourney()`；`ShowSelect` / `StartLevel`
  先 `ScaleJourney.ForceClose()`；`KeyProbe` / `KeyDown` 测试钩子。
- 文档：README / PRD 升 v0.3（新增「尺度之旅」章节与 F14）；
  GOVERNANCE 增加 v0.3.0 记录；`docs/使用说明.md` 增加尺度之旅一节。

### Known / not done

- **细胞 / 膜上 EGFR 层是示意**（无权威 3D 数据集）；1M17 是野生型 EGFR 激酶结构域，不是全长、不是突变体。
- 头显实机仍未验（等设备）；窗口播放器的真实视觉观感建议人眼过一遍（batchmode 截图已做）。

---

## v0.2.0 — 2026-12-24

主题：**看得见的证据 + 看得见的学习过程**（选关任务板 / 关键接触 / 学习档案·监管台）。

### Added

- **选关页「任务板」重做**（`Assets/Scripts/SelectBoard.cs` + `GameApp.cs`）
  四张卡（2×2）每张给：大序号、关卡名、难度色条、原子数、配体、达标线、一句任务简介、
  历次最佳 RMSD 与「按 N 进入」。右上 `TASK BOARD · 4 LEVELS`。
- **关键接触可视化**（`Assets/Scripts/InteractionView.cs` + `DockingDemo.cs` + `VinaScoring.cs`）
  - 氢键：青色虚线（两端各留 0.12 Å，每根 8 颗光点）；≤3.5 Å 且 Vina 氢键项 < −0.05 kcal/mol 才算。
  - 右上角「关键接触」面板：氢键 / 疏水 / 冲突计数 + 前 3 个氢键残基（如 `ASP25.A`）。
  - `H` 开/关；`DockingDemo.InteractionSummary`、`InteractionResidues` 供 HUD / 自检读取。
  - 只读数、不改分（`InteractionTest` 断言开关前后分数完全一致）。
- **学习档案 · 监管台**（`Assets/Scripts/LearningReport.cs` + `GameApp.cs`）
  - 选关页按 `T` 打开；四行看「状态（未开始 / 练习中 / 已达标 ✓）· 提交次数 · 最好 RMSD ·
    最近 RMSD · 达标线」；顶部汇总「已达标 n/4 · 总提交 n · 总体最佳 x.xx Å」。
  - 每次 `Enter` 判分后落库：`handdock.att.<id>`（次数）、`handdock.last.<id>`（最近 RMSD）；
    最好成绩沿用 `handdock.best.<id>`。全部只存本机 `PlayerPrefs`，不联网、不上传。
  - `X` 两次确认清空全部学习记录（第一次只提示，4 秒内再按才清）。
  - 面板打开时 `T` / `ESC` 关闭，其它热键被吃掉，不会误进关。
- **监管与合规文档**：`GOVERNANCE.md`（L1 产品内监管 / L2 流程门禁 / L3 合规与红线）、
  `results/data-audit-egfr-2026-12-23.md`（EGFR 线数据核查）。
- 新增回归：`SelectScreenTest`、`InteractionTest`、`LearningReportTest`；统一入口 `run_tests.sh`。

### Changed

- `bundleVersion` **0.1.0 → 0.2.0**；产物名自动带版本：
  `HandDock-v0.2.0.app`、`Windows-v0.2.0/HandDock.exe`、`HandDock-v0.2.0.apk`。
- `README.md`：怎么玩表加 `H` / `T`；补任务板、关键接触、学习档案说明。
- `PRD.md`：功能范围升到 v0.2（F11–F13）；第二迭代勾掉已交付项。
- `VinaScoring.cs`：把 `IsHydrophobic / IsAcceptor / IsDonor` 三个判定公开给交互层用（逻辑未改）。

### Tests

- 核心回归 **19/19 PASS**（新增 3 项，旧 16 项全绿），命令：`cd UnityMolVR && ./run_tests.sh`。
- 详情见 `UnityMolVR/Logs/regress/` 下本次的 `regress-<时间戳>.txt`。
- `ShotReport` 截图 `/tmp/ui_report.png`：modlens 复核四行文案/数值/列对齐正常，无重叠、无溢出。
- 三平台构建：macOS / Windows / Android `errors=0`，字节数见 `GOVERNANCE.md` §3 的一行记录。

---

## v0.1.0 — 2026-12-17

主题：**第一份可交付的三平台版本**。

- 版本号落地：`AppVersion` 读 `Application.version`；选关页与关卡内两处显示 `v0.1.0`。
- 三平台出包：`HandDock-v0.1.0.app`（110.8 MB）/ `HandDock-v0.1.0-Windows.zip`（36.9 MB）/
  `HandDock-v0.1.0.apk`（67.6 MB）。
- 界面反馈修复（能量音、相机 clear flags、`RuntimeStats.PlaceInFront` 不再 reparent）。
- 数据审计：四份 PDB 与 RCSB sha256 一致；`results/data-audit-egfr-2026-12-23.md` 另记。
- 定位：保留「科研接口」为可拓展前景（v0.1 不实现）。
- 核心回归 16/16 PASS。

---

## v0.1 — 2026-12-15

- GitHub 仓库上线：<https://github.com/3179921437-maker/handdock>
- 首个可玩原型：四关对接（1HVR / 1M17 / 6LU7 / 6VXX）、Vina 打分复现、能量分解、
  精修、动画层、三步引导、自对接评估；三平台构建脚本。

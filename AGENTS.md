# HandDock — Antigravity 交接入口（2026-12-26）

> 你接手的是 **HandDock**：一个已经交付到 v0.3.0 的 Unity 2022.3.62f3c1 项目（VR + 桌面的分子对接教学作品）。
> 本文件是 Antigravity 的 workspace rules（`AGENTS.md`）。**先读本文件，再按下面顺序读。**

## 30 秒速览

- **是什么**：VR / 桌面分子对接教学工作台（元宇宙技术与应用 · 课程大作业）。
  四关：HIV-1 蛋白酶（教学）→ EGFR 酪氨酸激酶（进阶）→ SARS-CoV-2 Mpro（挑战）→ 新冠 Spike（压力测试）。
- **现在版本 v0.3.0**（2026-12-24 22:29 最后一个 commit `32dc853`；main 已推 `ssh://git@ssh.github.com:443/3179921437-maker/handdock.git`）。
- **开场 = 序章「尺度之旅」**：启动即入，同一个 3D 场景 6 站（人体→肺→细胞→膜上 EGFR→ATP 口袋→1M17），
  点发光目标 → 镜头 dive → 新尺度 reveal。**它不是单独关卡，是整个作品的入口**（用户 12-24 明确要求：不要做成答题/单独关卡）。
- **最近状态**：核心回归 20/20 PASS（`UnityMolVR/Logs/regress/regress-20261224-220538.txt`）；
  v0.3.0 三平台包已出（`releases/v0.3.0/`、`UnityMolVR/Builds/`）；**PICO 头显实机还没验**。
- **用户是谁**：课程小组、老师开题点评过「太浅薄 / 面向群体不明 / 蛋白质模型是真是假」→
  后来把「宏观到微观」做成序章（不是答题）。用户讨厌假大空与编造数据。

## 读文件的顺序

1. 本文件（AGENTS.md）
2. `HANDOFF.md` —— 开发进度与踩坑史，**900 行 append-only，时间最新的在文末**。
   最准的是最后一节「2026-12-24 22:08 追加：v0.3.0 修订」；文首「下一步（按优先级）」是 12-15 的，**有几条已过期**
   （例如「VR 可点结果面板按钮」后来已做 `UiClickTest`）。不确定就 `grep` / 看文末。
3. `README.md` —— 对外说明、键位、从源码跑、已知限制、合规致谢
4. 按需：`PRD.md`、`TESTING.md`、`GOVERNANCE.md`、`CHANGELOG.md`、`docs/`、`releases/v0.3.0/RELEASE.md`

## 目录速览

| 路径 | 是什么 |
|---|---|
| `UnityMolVR/Assets/Scripts/` | 运行时 C#（27 个）：GameApp / DockingDemo / ScaleJourney / VinaScoring / MoleculeRenderer / VrRig / SelectBoard / InteractionView / LearningReport … |
| `UnityMolVR/Assets/Editor/` | 47 个 Editor 脚本：自检入口 `*Test.cs` + `Build*.cs` + `Shot*.cs` 截图 |
| `UnityMolVR/Assets/Resources/` | 材质、Noto 字体、`Scale/body.fbx`、`Scale/lung.fbx`（Z-Anatomy，CC BY-SA 4.0） |
| `UnityMolVR/Assets/StreamingAssets/` | 4 个真实结构：1HVR / 1M17 / 6LU7 / 6VXX（RCSB，CC0） |
| `UnityMolVR/run_tests.sh` | 统一回归入口（20 个核心测试） |
| `UnityMolVR/Builds/` | 构建产物（**gitignored 但在磁盘上**） |
| `releases/v0.3.0/` | 归档：RELEASE.md + SHA256SUMS + 三个 zip/apk（**二进制 gitignored**） |
| `pipeline/` | 分子预处理 + 官方 Vina 对拍（`_env` 1.2GB 本地 micromamba 环境，gitignored） |
| `results/` | 实验数据源：vina_compare / unity-loop-experiments / scale-assets / data-audit-egfr |
| `bench/` | Vina 打分参考实现（C# / Python 互校） |
| `build/` | PPT 生成链与讲稿（`开题汇报-HandDock.pptx`、`开题汇报讲稿.md`） |
| `screenshots/` | 各版本截图（`scale_journey_v0.3.0_*` 等） |
| `docs/` | `使用说明.md`、`头显验收清单.md`、`scale-journey-science.md` |
| `tools/archive_release.sh` | 归档脚本 |

> 文档里很多**绝对路径**的旧根是 `/Users/redz/Documents/deepseek-harness/default-workspace/molecular-docking-vr`；
> 迁到 `~/Antigravity/` 后旧目录还在；若不在，就把它当成本仓库的根。
> `tools/dock/`（lima docker 工具，86MB）**不在本仓库**，在旧 workspace 根：
> `/Users/redz/Documents/deepseek-harness/default-workspace/tools/dock`。

## 常用命令（都在 `UnityMolVR/` 下）

```bash
cd UnityMolVR
./run_tests.sh                  # 核心回归 20 项，约 2–3 分钟（脚本自己起 Unity）
./run_tests.sh --list           # 列出所有可跑测试
./run_tests.sh ScaleJourneyTest # 单测（5–10 秒）
./run_tests.sh fast             # 纯逻辑（-nographics）
```

- Unity：`/Applications/Unity/Unity.app/Contents/MacOS/Unity`，**必须 2022.3.62f3c1**（`ProjectSettings/ProjectVersion.txt`）。
- 出包（产物自动带 `bundleVersion` 版本名）：

```bash
U=/Applications/Unity/Unity.app/Contents/MacOS/Unity
$U -batchmode -projectPath . -executeMethod BuildDesktop.Run -quit   # → Builds/Desktop/HandDock-v0.3.0.app
$U -batchmode -projectPath . -executeMethod BuildWindows.Run -quit   # → Builds/Windows-v0.3.0/HandDock.exe
$U -batchmode -projectPath . -executeMethod BuildApk.Run -quit       # → Builds/HandDock-v0.3.0.apk
```

- 截图自检：`-executeMethod ShotUI.Run`（选关 / 关卡 HUD → `/tmp/ui_*.png`）；
  `ShotScale.Run`（序章六站 `/tmp/scale_stage0..5.png` + dive/reveal 中段）；`ShotReport.Run`（学习档案 `/tmp/ui_report.png`）。

## 硬规则 / 雷区（都踩过）

- **同一时间只能有一个 Unity 进程碰这个 project**（batchmode 也锁）。多 agent 并行先抢锁：
  `mkdir /tmp/handdock-unity.lock` 成功才跑，跑完 `rmdir`（见 GOVERNANCE）。
- **不要加 `-nographics` 跑渲染类测试/截图**——会读到黑帧，“通过”是假通过（`./run_tests.sh fast` 的两个纯逻辑测试例外）。
- **editmode 下**：`AddComponent` 不跑 `Awake`、`LateUpdate` 不跑、`Graphics.DrawMeshInstanced` 不执行 →
  组件有 `EnsureInit()`，测试里手动 `RefreshHud()` / `StepAnimation(dt)`；
  `AnimEnv.On` 在 editmode 默认 false（直接落终态），要验动画得 `AnimEnv.Force = true` 再手动 `StepTransition`。
- **不要动 `UnityMolVR/Packages/` 里离线嵌入的 XR 包**（inputsystem / xr.openxr / xri 等；当初删过 `Tests/ Samples~ Documentation~` 是为消 NUnit 报错，别删别的）。
- **HUD 文本改动必须过 `UiCheck`**（所有 Text 不许溢出/重叠/出屏，它按 GameObject 名找）；改版式后跑 `UiCheck`。
  新增文本挂独立 parent 能躲过「同父 overlap」检查，但别真叠在别的字上。
- **别靠桌面播放器 `-autoshot` 截图**（本机播放器起不来第一帧、曾只出白屏）；视觉回归统一用 Editor 的 `Shot*` / `XrShotTest`。
- **版本号唯一来源**：`ProjectSettings.asset` 的 `bundleVersion`（界面读 `Application.version`，产物名自动带版本）。
  版本号回收过一次：当前 v0.3.0；**别把 v0.4.0 当成存在过**（旧答题版在 `releases/_scrapped/`）。
- **改完必写 `HANDOFF.md`**（在文末追加日期节，别改历史）；发版同时更新 `CHANGELOG.md`、`GOVERNANCE.md`（行内数字）、
  `releases/vX.Y.Z/RELEASE.md`、`releases/README.md`、相关 README 段。
- **没实测不要说通过**：文档里每个数字都应能在 `Logs/regress/regress-*.txt` 或 `results/` 找到。
- 不要恢复已作废的「答题版尺度之旅」。

## 发布 / 归档（用户明确要求，别漏步）

1. `bundleVersion` +0.1.0 → `./run_tests.sh` → 三条 `Build*.Run` → `ditto -c -k --keepParent` 打 mac zip、
   `(cd Windows-vX && zip -qrX ../HandDock-vX-Windows.zip .)` 打 win zip
2. 更新 README / PRD / TESTING / GOVERNANCE / CHANGELOG / HANDOFF / docs
3. commit → `git tag vX.Y.Z` → `tools/archive_release.sh vX.Y.Z` → 写 `releases/vX.Y.Z/RELEASE.md`（含哈希）
   → `releases/README.md` 加一行 → commit/push
4. 重建 `~/Desktop/HandDock 版本/` 的带版本号快捷方式（**名字必须带版本号**）
5. `git push origin main`；tag 移动用 `git push --force-with-lease=refs/tags/vX.Y.Z:<旧值> origin vX.Y.Z`

## 迁移别漏（不在 git 里，但在这台机器磁盘上）

| 东西 | 位置 / 大小 | 说明 |
|---|---|---|
| Unity 缓存 | `UnityMolVR/Library` 4.1G | gitignored；带过去省重导入；丢了 Unity 会重建 |
| 构建产物 | `UnityMolVR/Builds` 1.4G | gitignored；`Desktop/HandDock-v0.3.0.app`、`Windows-v0.3.0/`、`HandDock-v0.3.0.apk`、zips |
| 归档二进制 | `releases/v0.3.0/*.zip|*.apk` | gitignored（只 tracked RELEASE.md/SHA256SUMS）—— 要一起 copy |
| python 环境 | `pipeline/_env` 1.2G | gitignored；micromamba，重建见 `pipeline/setup.sh` / `env.yml` |
| docker 工具 | 旧 workspace 的 `tools/dock/` 86MB | 不在本仓库（见上） |
| SSH key | `~/.handdock-keys/handdock_gh` + 仓库 `core.sshCommand` | 推送用 |
| 其它 | `~/Desktop/HandDock 版本/`、`~/.lima/handdock`、`~/.gradle` | 快捷方式 / docker VM / 出 APK |

## 接下来（以 HANDOFF 文末 + 用户最近的话为准）

- **等用户手测**：重开 v0.3.0，转视角 → 点目标 → 下一站应直接显示（12-24 修了「转视角后新站空画面」bug：
  `ScaleJourney.SetOrbit` + `ScaleJourneyTest` 5b）。
- **头显到位后**：照 `docs/头显验收清单.md` 逐项验（有 1a/1b/1c 开场项）；PICO Neo 3 的坑（无人佩戴睡不着/黑屏、
  seethrough 抢会话）在 HANDOFF 的「别踩的坑」。
- **未完成 backlog**：抓取改真正「手抓配体」（扳机+震动）/ 任意 PDB 鲁棒性 / 教程第一步提示 / 演示视频录制脚本 /
  四人分工定稿；结果面板 VR 可点按钮已做（`UiClickTest`）。
- **开题/汇报**：窗口 2027-01-05～07；PPT 15 页 + 讲稿在 `build/`；用户说 PPT 等他叫再动。
- **不要做**：科研「盲测分支/研究模式」= 不做（只作为「科研接口」前景写进 README/PRD）；不要主动做 PPT；不要编数据。

## 和 DSH 环境不一样的地方

- 原环境有 DSH 专属工具（`modlens_read_image`、`mcp__blender-mcp__*`、`cua_run_code` 等）。**Antigravity 里没有**，别假设它们存在。
- `modlens` CLI 在 `~/.dsh/profiles/desktop/node_modules/.bin/modlens`（原截图复核用过）；读图用 Antigravity 自己的视觉能力即可。
- DSH 的全局工作区 AGENTS.md 在旧路径（`default-workspace/AGENTS.md`）；里面的「任务环境隔离（docker）」等规矩适用于原工作区，
  本项目以本文件 + HANDOFF 为准。
- git 的 `core.sshCommand` 指向 `~/.handdock-keys/handdock_gh`；该文件不在时 push 会失败。

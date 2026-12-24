# HandDock v0.4.0 — 2026-12-24

- **tag**：`v0.4.0`（commit __HASH__）
- **主题**：**开场 · 序章「尺度之旅」重做** —— 启动即入的可交互 3D 开场（点击发光目标 → dive → reveal），不是答题关卡
- **版本号来源**：`UnityMolVR/ProjectSettings/ProjectSettings.asset` 的 `bundleVersion: 0.4.0`

## 产物（本目录）

| 文件 | 平台 | 字节 |
|---|---|---|
| `HandDock-v0.4.0-macOS.zip` | macOS（Apple Silicon） | 46,873,331 |
| `HandDock-v0.4.0-Windows.zip` | Windows x64（解压跑 `HandDock.exe`） | 37,596,419 |
| `HandDock-v0.4.0.apk` | Android / PICO | 31,314,939 |

校验：`shasum -a 256 -c SHA256SUMS`（本目录）。

## 验证

- 核心回归 **20/20 PASS**：`UnityMolVR/Logs/regress/regress-20261224-213158.txt`
  （`ScaleJourneyTest` 重写后 388 条 PASS）。
- 三平台构建 `errors=0`：Desktop 112,128,602 B；Windows 89,660,874 B；
  APK BuildReport `bytes=427318720`（不是文件大小，文件 31,314,939 B）。
- 视觉复核：`screenshots/scale_journey_v0.4.0_*.png` + `scale_journey_v0.4.0_transition_*.png`
  （六站 + dive/reveal 中段，modlens 读图）。
- **未验**：PICO 真机（头显未到）；按 `docs/头显验收清单.md` 补。

## 主要变更

- **`Assets/Scripts/ScaleJourney.cs` 重做**：去掉选项题与对错反馈 → 同一个 3D 场景里点发光目标。
  0.9 s 镜头 dive（FOV 36°→25°）→ 1.15 s 下一尺度 reveal（0.82→1.0）→ 文案淡入；转场中吃输入；
  点偏只给重试提示。5 次点击 → 1M17 对接预告 →「进入选关」按钮。
- **启动即入**（`GameApp.IntroOnBoot` / `ShouldPlayIntro`）：启动自动进入序章；`ESC` 跳过；
  选关脚注「5 重看序章」，按 `5` 重播；`-skipintro` / `-autoshot` / `-selftest-back` 不自动播。
- **`ScaleJourneyTest` 重写**（点偏/点中、六站文案、dive/reveal 中段吃输入、ESC/Enter、
  primitive 兜底、`IntroForceInEditMode` 启动即入）；`ShotScale` 新增 dive/reveal 中段截图。
- 版式重排：顶部口径条 / 尺标 / 标题 / 说明 / 指令 / 提示；第 5 站隐藏反馈行给按钮让位。
- 文档升 v0.4：README / PRD §3.4 / 使用说明 / TESTING / GOVERNANCE / CHANGELOG / HANDOFF。
  详见 `CHANGELOG.md` 的 v0.4.0 段。

## 回退

```bash
# 源码：切到本版本（只读查看用 worktree 更稳）
git worktree add ../handdock-v0.4.0 v0.4.0
# 二进制：直接用本目录的包（mac 解压后是 HandDock-v0.4.0.app）
```

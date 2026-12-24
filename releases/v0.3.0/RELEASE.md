# HandDock v0.3.0 — 2026-12-24

- **tag**：`v0.3.0`（commit __HASH__）
- **主题**：**开场 · 序章「尺度之旅」** —— 作品启动即入的可交互 3D 开场
  （人体 → 肺 → 细胞 → 膜上 EGFR → ATP 口袋 → 1M17；点击发光目标 → dive → reveal，无答题）
- **版本号来源**：`UnityMolVR/ProjectSettings/ProjectSettings.asset` 的 `bundleVersion: 0.3.0`
- **说明**：此前的「答题版尺度之旅」与中间编号 v0.4.0 均作废（用户 2026-12-24 22:00 定）。
  旧答题版归档在 `releases/_scrapped/v0.3.0-答题版/`，不再计入版本。

## 产物（本目录）

| 文件 | 平台 | 字节 |
|---|---|---|
| `HandDock-v0.3.0-macOS.zip` | macOS（Apple Silicon） | 46,873,441 |
| `HandDock-v0.3.0-Windows.zip` | Windows x64（解压跑 `HandDock.exe`） | 37,596,529 |
| `HandDock-v0.3.0.apk` | Android / PICO | 31,317,467 |

校验：`shasum -a 256 -c SHA256SUMS`（本目录）。

## 验证

- 核心回归 **20/20 PASS**：`UnityMolVR/Logs/regress/regress-20261224-220538.txt`。
- `ScaleJourneyTest` 新增 **5b** 回归：`SetOrbit(38,-18,0.7)` → `PickTarget` → `StepTransition` ×8 →
  新站朝向 <0.5°、目标在屏内、yaw/pitch/zoom 回到基准。
- 三平台构建 `errors=0`：Desktop 112,128,602 B；Windows 89,660,874 B；
  APK BuildReport `bytes=427331894`（不是文件大小，文件 31,317,467 B）。PlistBuddy 版本 0.3.0。
- 视觉复核：`screenshots/scale_journey_v0.3.0_*.png`（本轮修 bug 后 22:09 重截）；
  六站 + dive/reveal 中段（modlens）。
- **未验**：PICO 真机（头显未到）；按 `docs/头显验收清单.md` 补。

## 主要变更

- **`Assets/Scripts/ScaleJourney.cs`**：去掉选项题 → 同一 3D 场景的六站，每站一枚发光目标；
  点中（屏幕距离 ≤46 px）→ 0.9 s 镜头 dive（FOV 36°→25°）→ 1.15 s 下一尺度 reveal（0.82→1.0）→ 文案淡入。
  转场中忽略点击，点偏只给重试提示。
- **启动即入**（`GameApp.IntroOnBoot` / `ShouldPlayIntro`）：启动自动进入序章；`ESC` 跳过；
  选关脚注「5 重看序章」，按 `5` 重播；`-skipintro` / `-autoshot` / `-selftest-back` 不自动播。
- **修复（本轮）**：转视角后推进到下一站，默认画面空白、要滚轮后才显示。
  真因：`GoToStage` 归零 `_yaw/_pitch/_zoom` 但没复位 `Camera.transform.rotation`，reveal 只插值机位。
  修：dive 用 `SlerpUnclamped` 朝目标转头；reveal 起止都把 rotation 复位 identity；新增
  `ScaleJourney.SetOrbit(yaw,pitch,zoom)` 供测试。
- **`ScaleJourneyTest` 重写**（388 条 PASS + 新增 5b），`ShotScale` 新增 dive/reveal 中段截图。
- 文档升 v0.3：README / PRD §3.4 / 使用说明 / TESTING / GOVERNANCE / CHANGELOG / HANDOFF。

## 回退

```bash
# 源码：切到本版本（只读查看用 worktree 更稳）
git worktree add ../handdock-v0.3.0 v0.3.0
# 二进制：直接用本目录的包（mac 解压后是 HandDock-v0.3.0.app）
```

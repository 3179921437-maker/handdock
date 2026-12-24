# HandDock v0.3.0 — 2026-12-24

- **tag**：`v0.3.0`（commit `ec26f94`；代码提交 `d982091`）
- **主题**：**尺度之旅** —— 从器官到分子（人体 → 肺 → 细胞 → 膜上 EGFR → ATP 口袋 → 1M17）
- **版本号来源**：`UnityMolVR/ProjectSettings/ProjectSettings.asset` 的 `bundleVersion: 0.3.0`

## 产物（本目录）

| 文件 | 平台 | 字节 |
|---|---|---|
| `HandDock-v0.3.0-macOS.zip` | macOS（Apple Silicon） | 46,881,401 |
| `HandDock-v0.3.0-Windows.zip` | Windows x64（解压跑 `HandDock.exe`） | 37,604,531 |
| `HandDock-v0.3.0.apk` | Android / PICO | 31,315,563 |

校验：`shasum -a 256 -c SHA256SUMS`（本目录）。

## 验证

- 核心回归 **20/20 PASS**：`UnityMolVR/Logs/regress/regress-20261224-195752.txt`
  （19 项 + `ScaleJourneyTest`）。
- 三平台构建 `errors=0`：Desktop 112,127,066 B；Windows 89,659,338 B；
  APK BuildReport `bytes=427276307`（不是文件大小，文件 31,315,563 B）。
- 视觉复核：`screenshots/scale_journey_*.png`（六站截图，modlens 读图无 WARN）。
- **未验**：PICO 真机（头显未到）；按 `docs/头显验收清单.md` 补。

## 主要变更

- 选关页按 `5` 进入 **尺度之旅**：`人体 ~1.7 m → 肺 ~10 cm → 细胞 ~10 μm →
  膜上 EGFR ~100 nm → ATP 口袋 ~2 nm → 对接 Å`。每站一题，答对才放大；
  最后一站交棒现有 EGFR 关（1M17 + AQ4）。`Assets/Scripts/ScaleJourney.cs`。
- 解剖资产（Z-Anatomy，CC BY-SA 4.0）：`Resources/Scale/body.fbx`（27,630 tris）
  + `lung.fbx`（27,498 tris，五叶，L/R 两色，减面改色）；管线 `tools/scale-assets/`。
- 科学文案 `docs/scale-journey-science.md`；资产说明 `results/scale-assets.md`；
  截图脚本 `Assets/Editor/ShotScale.cs`；回归 `Assets/Editor/ScaleJourneyTest.cs`。
- 文档升 v0.3：README / PRD / 使用说明 / TESTING / GOVERNANCE / CHANGELOG / HANDOFF。
  详见仓库 `CHANGELOG.md` 的 v0.3.0 段。

## 回退

```bash
# 源码：切到本版本（只读查看用 worktree 更稳）
git worktree add ../handdock-v0.3.0 v0.3.0
# 二进制：直接用本目录的包（mac 解压后是 HandDock-v0.3.0.app）
```

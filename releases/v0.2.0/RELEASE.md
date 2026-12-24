# HandDock v0.2.0 — 2026-12-24

- **tag**：`v0.2.0`（commit `15073e9`；随后仅文档提交）
- **主题**：看得见的证据 + 看得见的学习过程（选关任务板 / 关键接触 / 学习档案·监管台）
- **版本号来源**：`UnityMolVR/ProjectSettings/ProjectSettings.asset` 的 `bundleVersion: 0.2.0`

## 产物（本目录）

| 文件 | 平台 | 字节 |
|---|---|---|
| `HandDock-v0.2.0-macOS.zip` | macOS（Apple Silicon） | 46,104,687 |
| `HandDock-v0.2.0-Windows.zip` | Windows x64（解压跑 `HandDock.exe`） | 36,871,900 |
| `HandDock-v0.2.0.apk` | Android / PICO | 30,448,237 |

校验：`shasum -a 256 -c SHA256SUMS`（本目录）。

## 验证

- 核心回归 **19/19 PASS**：`UnityMolVR/Logs/regress/regress-20261224-122347.txt`
  （原 16 项 + `SelectScreenTest` + `InteractionTest` + `LearningReportTest`）。
- 三平台构建 `errors=0`：Desktop 110,788,910 B；Windows 88,324,576 B；APK `bytes=424207685`（BuildReport，不是文件大小）。
- 视觉复核：`screenshots/select_board_v0.2.0.png`、`screenshots/learning_report_v0.2.0.png`（modlens 读图无重叠/溢出）。
- **未验**：PICO 真机（头显未到）；按 `docs/头显验收清单.md` 补。

## 主要变更

新增：选关「任务板」（`SelectBoard.cs`）、关键接触可视化（`InteractionView.cs`，氢键虚线 + `H` 开关）、
学习档案·监管台（`LearningReport.cs`，`T` 打开、`X` 两次清空）、`GOVERNANCE.md`、`CHANGELOG.md`、
三条新回归。详见仓库 `CHANGELOG.md` 的 v0.2.0 段。

## 回退

```bash
# 源码：切到本版本（只读查看用 worktree 更稳）
git worktree add ../handdock-v0.2.0 v0.2.0
# 二进制：直接用本目录的包（mac 解压后是 HandDock-v0.2.0.app）
```

# 版本存档（Release archive）

每一次对外交付的版本，都在这里留一份**可回退**的快照：二进制 + 版本号 + git tag/commit + 校验和。

**约定（2026-12-24 用户要求：「版本迭代记得存档，以便后续回顾以及万一需要回退也方便」）**

- 一个版本一个目录 `releases/vX.Y.Z/`，**不要复用**（同名覆盖 = 存档作废）。
- 二进制（zip / apk / app）不进 git（根 `.gitignore` 已忽略 `*.zip *.apk *.app/`）；
  说明 `RELEASE.md` 与 `SHA256SUMS` 进 git。
- 发完版立刻归档：复制（或硬链接）三平台产物 → `SHA256SUMS` → `RELEASE.md` → 在下表加一行。
- 校验：`cd releases/vX.Y.Z && shasum -a 256 -c SHA256SUMS`。
- 归档脚本：`tools/archive_release.sh vX.Y.Z`（从 `UnityMolVR/Builds/` 硬链接产物并算校验和，
  再提醒你写 `RELEASE.md`）。

## 版本一览

| 版本 | 日期 | tag / commit | 核心回归 | 归档目录 | 一句话 |
|---|---|---|---|---|---|
| **v0.3.0** | 2026-12-24 | `v0.3.0` / __HASH__ | 20/20 PASS | `releases/v0.3.0/` | 开场 · 序章「尺度之旅」：启动即入、点击 3D 目标 → dive → reveal（含视角复位修补） |
| **v0.2.0** | 2026-12-24 | `v0.2.0` / `15073e9` | 19/19 PASS | `releases/v0.2.0/` | 选关任务板 / 关键接触 / 学习档案·监管台 |
| v0.1.0 | 2026-12-17 | `v0.1.0` / `b436cfd` | 16/16 PASS | `releases/v0.1.0/` | 第一份可交付三平台版（版本号落地 + 反馈修复 + 数据审计） |
| v0.1 | 2026-12-15 | `v0.1` / `b075437` | — | 无二进制快照 | 首个打通的版本（源码 tag 可回退；包已被后续覆盖） |

> **废案（2026-12-24）**：旧「答题版尺度之旅」及其 v0.4.0 中间编号已作废，旧 v0.3.0 归档在 `releases/_scrapped/v0.3.0-答题版/`；当前 v0.3.0 = 重做的「开场 · 序章」版。

> 更早的未编号构建快照（`HandDock 2..5.apk` 等）在 `UnityMolVR/Builds/_archive/`，不属于正式版本。

## 怎么回退

```bash
# 1) 源码：留一个该版本的 worktree（不打断当前工作区）
git worktree add ../handdock-v0.1.0 v0.1.0
#   或只看：git switch --detach v0.1.0

# 2) 二进制：用 releases/vX.Y.Z/ 里的 zip / apk
cd releases/v0.1.0 && shasum -a 256 -c SHA256SUMS

# 3) 学情数据（PlayerPrefs: handdock.best/att/last.<id>）版本间格式相同，
#    回退不用清；真要重来就在选关页 T → X 两次清空。
```

## 发版/存档 SOP

1. 改 `UnityMolVR/ProjectSettings/ProjectSettings.asset` 的 `bundleVersion`。
2. `UnityMolVR/run_tests.sh`（至少 `UiCheck` + `FlowTest`）→ 三平台 `Build*.Run` → 三平台实跑/截图核验。
3. `git add -A && git commit && git tag vX.Y.Z && git push origin main vX.Y.Z`。
4. 复制产物到 `releases/vX.Y.Z/`，跑 `tools/archive_release.sh vX.Y.Z`，写 `RELEASE.md` 并补上表。
5. 同步 `~/Desktop/`：快捷方式**带版本号**（`HandDock-vX.Y.Z.app`）；旧版保留可回退，但名字必须标版本。

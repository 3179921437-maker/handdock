# HandDock v0.1.0 — 2026-12-17

- **tag**：`v0.1.0`（commit `b436cfd`）
- **主题**：第一份可交付的三平台版本（版本号落地 + 界面反馈修复 + 数据审计 + 科研接口定位）
- **版本号来源**：`UnityMolVR/ProjectSettings/ProjectSettings.asset` 的 `bundleVersion: 0.1.0`

## 产物（本目录）

| 文件 | 平台 | 字节 |
|---|---|---|
| `HandDock-v0.1.0-macOS.zip` | macOS（Apple Silicon） | 46,132,402 |
| `HandDock-v0.1.0-Windows.zip` | Windows x64 | 36,855,523 |
| `HandDock-v0.1.0.apk` | Android / PICO | 67,554,819 |

校验：`shasum -a 256 -c SHA256SUMS`（本目录）。

> 注：v0.1.0 的 APK 偏大（67.6 MB），是旧构建的 Gradle 暂存目录里 1.6 GB 重复文件（`xxx 2.so`）
> 被打进包导致的；v0.2.0 已清理（30.4 MB，42 条目）。功能正常，只是包体大。

## 验证

- 核心回归 **16/16 PASS**。
- 三平台构建 `errors=0`（Desktop 110,770,222 B；Windows 88,305,688 B；APK 46,919,515 字节的构建报告 → 实际包 67,554,819 B）。
- 数据审计：四份 PDB 与 RCSB 现场下载 sha256 一致（`results/data-audit-egfr-2026-12-23.md`）。

## 回退

```bash
git worktree add ../handdock-v0.1.0 v0.1.0
# 二进制：用本目录的包
```

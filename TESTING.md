# HandDock 测试与回归文档

> 更新：2026-12-15 · 对应 v0.1
> 课程要求：「AI 生成的代码会有很多坑，需要构建测试案例进行保护，要进行回归测试（改一点代码就需要把原来的测试案例跑一遍），尽量选用一些自动测试框架进行自动测试，实践一下 devops 流程」

---

## 一、为什么我们的测试长这样

### 1.1 试过 Unity Test Framework，不够用

课程建议用标准测试框架。我们先评估了 Unity Test Framework（NUnit），发现一个硬性障碍：

**本工程大量的验证目标是"渲染出来的像素"，不是函数返回值。**

举三个真实例子：
- 能量云点阵该占屏幕多少比例？——要读帧缓冲数亮点（1.46%）
- 晶体幽灵淡入淡出到第 0.3 秒时透明度是多少？——要读 alpha（0 ↔ 1 ↔ 0）
- 进关时蛋白"长出来"的进度到 36.63% 时像素差异对不对？——要比对两帧

NUnit 的 editmode 测试跑在 `-nographics` 下，**没有帧缓冲可读**。playmode 测试又需要真实播放器，
而本机桌面播放器起不来第一帧（见 `HANDOFF.md` 的坑）。

### 1.2 所以用 `-executeMethod` 自建测试入口

每个测试是一个 `Assets/Editor/XxxTest.cs`，含一个 `public static void Run()`，
用 `Unity -batchmode -projectPath <proj> -executeMethod XxxTest.Run -quit` 调用，
把结果打印成**人能读、脚本能判**的格式：

```
  PASS  选关页出现
  PASS  进关后蛋白 1500 原子
  PASS  拖动后分数变化 -23.2855 → -19.4120
RESULT flow=PASS
```

这不是"绕过框架"，是**在框架做不到的地方补上可自动化的验证**。代价与收益：
- 代价：不能 `dotnet test`，要起 Unity（每个测试 5–15 秒）
- 收益：能验证真实渲染结果，而这正是 AI 生成代码最容易悄悄搞坏的地方

### 1.3 这个选择带来的纪律

- **必须 `-batchmode` 但不能加 `-nographics`**（需要读像素的测试）。加了 `-nographics` 会读到黑帧，
  测试"通过"但什么都没验证——**比失败更危险**。
- **editmode 下 `AddComponent` 不触发 `Awake`**、`LateUpdate` 不跑、`Graphics.DrawMeshInstanced` 不执行。
  所以每个组件都有显式 `EnsureInit()`，测试里手动调 `RefreshHud()`。
- 动画在 editmode 下默认 `AnimEnv.On=false`（直接落最终态），否则测试要等动画跑完。

---

## 二、怎么跑

### 2.1 一条命令跑核心回归（日常用这个）

```bash
cd UnityMolVR
./run_tests.sh
```

输出：

```
HandDock 回归测试  20261215-141736
工程: /Users/redz/.../UnityMolVR
测试数: 16
----------------------------------------
  FlowTest         PASS  (9s)
  UiCheck          PASS  (5s)
  ...
----------------------------------------
PASS=16  FAIL=0  未判定=0
```

退出码 `0` = 全过，`1` = 有失败（可直接接 CI）。

### 2.2 其他用法

```bash
./run_tests.sh --list        # 列出所有测试及说明
./run_tests.sh fast          # 只跑纯逻辑测试（最快，无渲染）
./run_tests.sh all           # 全部（含出包，很慢）
./run_tests.sh FlowTest      # 只跑一个
./run_tests.sh FlowTest UiCheck AnimTest   # 跑指定的几个
```

### 2.3 日志在哪

`UnityMolVR/Logs/regress/`：
- `regress-<时间戳>.txt` — 汇总（每个测试的判定、耗时、说明）
- `<时间戳>-<测试名>.log` — 单个测试的完整 Unity 日志（失败时看这个）

---

## 三、测试清单

### 3.1 核心回归（`core`，默认跑这 20 个，约 2–3 分钟）

> v0.2.0 起新增 `SelectScreenTest` / `InteractionTest` / `LearningReportTest`；v0.3.0 新增 `ScaleJourneyTest`（v0.4.0 重写为开场交互自检）。下表的断言只列到 v0.1；完整清单以 `./run_tests.sh --list` 为准。

| 测试 | 守什么 | 关键断言 |
|---|---|---|
| `FlowTest` | 关卡链路不坏 | 选关→进关→移动→判分→换关→回选关，每步中间量 |
| `UiCheck` | 版面不溢出 | 所有文本 `prefW/H ≤ rectW/H`、不重叠、不出屏 |
| `PixelCheck` | 渲染分层正确 | 能量云 1.46% / 发光 1.82% / 幽灵 0.72% / 撞入口袋 3.19% |
| `TermsTest` | 分解与总分一致 | 五项之和 == 总分（差 0.00000） |
| `TutorialTest` | 三步引导 | 0→1→2→3 状态推进 |
| `OrbitTest` | 视角能转 | 转 40° 画面变化 18.7%，转回 0% |
| `EnergyColorTest` | 染色与还原 | 44/46 原子被染色、关掉 46/46 还原、**上色不改分数** |
| `ClickCheck` | 按钮射线命中 | 两个按钮命中；偏 0.9 m 看别处不命中（排除假阳性） |
| `UiClickTest` | 按钮真能点 | 派发 pointerClick → `CurrentIndex` 0→1 |
| `ResultCheck` | 结果面板 | 尺寸居中、四个文本 fit、重开自动收起 |
| `HintTest` | 进关提示 | 文案正确、`fit=True` |
| `AnimTest` | 动画 45 项 | reveal 0%→36.63%、镜头 65.49→49.61、缩放 1.000↔1.050、幽灵 0↔1↔0 |
| `StatsCheck` | 自检面板 | `dist=0.617m`、四角在屏内、文本不溢出、像素差 7.94% |
| `FeedbackTest` | 判分反馈 | 达标弹 +11% / 未达标抖 |
| `XrLayoutTest` | XR 画布 | 世界空间画布几何、相对视线放置 |
| `AutoDockTest` | 算法试摆 | 搜索结果与 `SetPose` 后重新打分一致 |

### 3.2 快速（`fast`，纯逻辑，约 30 秒）

| 测试 | 守什么 |
|---|---|
| `Verify` | 基础构建校验 |
| `ScoreCheck` | 打分函数与 Python 参考实现一致（误差 <1e-4） |

### 3.3 慢速（`slow`，实验性质，每个 1–5 分钟）

| 测试 | 产出 |
|---|---|
| `BasinTest` | 口袋附近 400 位姿分布（PPT 数据源） |
| `LandscapeTest` | 能量景观 + 权重敏感性（`results/energy_landscape.md`） |
| `ReDockTest` | 自对接评估，3 种子 × 6 重启（`results/vina_compare.md`） |
| `PerfCheck` | 22812 原子性能实测（24 批 / 1.01 ms / 1.34 ms） |
| `ClipSweep` / `ScaleTest` / `LoopTest` / `OrientTest` / `MoveTest` | 各项敏感性实验 |

> 慢速测试**不放进日常回归**——它们是实验，不是守门。改动了打分函数或渲染路径时才跑。

### 3.4 出包（不在回归里，单独跑）

```bash
Unity -batchmode -projectPath . -executeMethod BuildDesktop.Run -quit
Unity -batchmode -projectPath . -executeMethod BuildWindows.Run -quit
Unity -batchmode -projectPath . -executeMethod BuildApk.Run -quit
```

---

## 四、判读规则（脚本怎么判 PASS/FAIL）

`run_tests.sh` 按优先级判断：

1. 日志里出现 `RESULT xxx=PASS` 或 `判定 ... PASS` → **PASS**
2. 日志里出现 `RESULT xxx=FAIL` / `判定 ... FAIL` / `  FAIL  ` → **FAIL**
3. 日志里出现 `error CS\d+` / `NullReferenceException` / `Unhandled Exception` / `Aborting batchmode`
   → **FAIL**（编译错或崩溃优先于任何 PASS 标记）
4. 退出码非 0 且不是 PASS → **FAIL**
5. 都没有且退出码 0 → **PASS**

**第 3 条是有意的**：一个测试可能先打 `RESULT flow=PASS` 然后崩溃，不能被前半句骗过去。

---

## 五、回归纪律（改代码时怎么做）

### 5.1 最小要求

| 改了什么 | 至少跑 |
|---|---|
| 任何 `Assets/Scripts/*.cs` | `./run_tests.sh`（核心 16 个） |
| 只改 UI 文案/版面 | `UiCheck ResultCheck HintTest` |
| 只改渲染/shader | `PixelCheck EnergyColorTest AnimTest` |
| 只改打分函数 | `TermsTest ScoreCheck FlowTest` |
| 改 XR / 相机 | `XrLayoutTest StatsCheck ClickCheck` |
| 提交前（打 tag 前） | `./run_tests.sh all` + 三平台出包 |

### 5.2 提交前检查清单

- [ ] `./run_tests.sh` 全绿（`PASS=16 FAIL=0`）
- [ ] 没有新增 `error CS` / `NullReferenceException`
- [ ] 如果改了打分/渲染的**数字**，同步更新 `results/` 下的实测记录
- [ ] 如果改了对外材料引用的数字，同步更新 PPT 与讲稿
- [ ] `HANDOFF.md` 记下这次改了什么、踩了什么坑

### 5.3 什么时候必须加测试

**AI 生成的代码改了什么，就给什么加一道断言。** 具体：

- 新增一个交互（按键、拖拽、按钮）→ 加一个"这个交互真的生效"的测试
- 修一个 bug → 加一个"这个 bug 不会回来"的测试
- 改一个数字（阈值、尺寸、权重）→ 看现有测试是否覆盖，没覆盖就补

本工程的教训：`GameApp` 被连带 `Destroy` 导致所有热键失效那个 bug，
如果当时有"进关后 ESC 必须能回选关"的断言，就不会等到用户发现。

---

## 六、DevOps 实践

### 6.1 版本管理

- git 仓库，`.gitignore` 排除 `Library/`（3.6 GB）、`Builds/`、`Temp/`
- 提交粒度：一个功能/一个修复一个 commit
- 标签：`v0.1` = 第一个可交付迭代

```bash
git log --oneline          # 看历史
git tag -n1                # 看版本标签
```

### 6.2 当前是"手动 CI"

`./run_tests.sh` 的退出码就是 CI 的判据，可以直接接：

```bash
./run_tests.sh && echo "可以提交" || echo "有回归，别提交"
```

**没有做的**：GitHub Actions / 自动构建。原因是 Unity 的 CI 需要 license 与数 GB 的编辑器镜像，
本地跑 2–3 分钟的回归对这个规模的课程项目已经够用。这是**有意识的取舍**，不是遗漏。

### 6.3 产物分发

构建产物不进 git（`.gitignore` 排除），通过 zip 分发：
- `UnityMolVR/HandDock-Windows-动画版.zip`（36.9 MB）
- `UnityMolVR/Builds/HandDock.apk`（43.5 MB）
- `~/Desktop/HandDock 版本/HandDock-v0.4.0.app`（macOS 快捷方式，符号链接指向 `Builds/Desktop/HandDock-v0.4.0.app`）

---

## 七、测试记录

### 7.1 v0.1 基线（2026-12-15）

见 `Logs/regress/regress-<时间戳>.txt`。核心回归结果记录在这里：

| 日期 | 范围 | 结果 | 备注 |
|---|---|---|---|
| **2026-12-15 14:18** | **核心 16 项** | **PASS=16 FAIL=0（约 75 秒）** | **v0.1 基线**，日志 `Logs/regress/regress-20261215-141756.txt` |
| 2026-12-24 12:23 | 核心 19 项 | PASS=19 FAIL=0 | v0.2.0（任务板/关键接触/学习档案），`regress-20261224-122347.txt` |
| **2026-12-24 19:57** | **核心 20 项** | **PASS=20 FAIL=0** | **v0.3.0 尺度之旅**，`regress-20261224-195752.txt` |
| **2026-12-24 21:31** | **核心 20 项** | **PASS=20 FAIL=0** | **v0.4.0 开场·尺度之旅（交互重做）**，`regress-20261224-213158.txt` |
| 2026-12-14 | AnimTest 45 项 + 回归 | 全 PASS | 动画层引入后 |
| 2026-12-14 | FlowTest / UiCheck / HintTest | 全 PASS | ESC 修复后 |
| 2026-12-13 | FlowTest / TermsTest / PixelCheck / EnergyColorTest / TutorialTest / OrbitTest / UiCheck / MoveTest / AutoDockTest | 全 PASS | 视角/分解/引导/染色/共价配体 |

### 7.2 已知的测试盲区（诚实记录）

| 盲区 | 为什么 | 影响 |
|---|---|---|
| **VR 实机** | 组内无头显 | XR 代码路径只验证了几何与点击逻辑，没验证"戴上去真的能看见/能抓" |
| **桌面播放器首帧** | 本机 player 起不来第一帧（未定位） | 只能用 Editor 内 `-executeMethod` 验证，不能自动化"双击 app 能用" |
| **任意 PDB 鲁棒性** | 只测了四关预置结构 | 导入异常 PDB 的行为未覆盖 |
| **Windows 真机** | 只在 Win11 ARM 虚拟机（Prism 模拟 x64）跑过 | 性能不代表真机，渲染兼容性有残余风险 |
| **长时间稳定性** | 没有跑过 >10 分钟的会话 | 内存泄漏/句柄泄漏未测 |

这些盲区在 PRD 的「风险」节也写了，对外材料里必须如实说明。

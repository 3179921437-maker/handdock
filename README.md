# HandDock — VR 分子对接工作台

> 元宇宙技术与应用 · 课程大作业 · v0.1
> 把药物分子放进靶点口袋，看它到底合不合适。

**仓库**：https://github.com/3179921437-maker/handdock ｜ **版本**：`v0.1`

**一句话**：全自动对接算法在"不知道往哪放"时成功率是 0/20，但人给一个大概正确的初值后，
机器就能把它修到 2 埃以内（20/20）。HandDock 就是那个"让人给初值"的 VR 工作台。

---

## 快速开始

### macOS（最快，双击即可）

桌面上有快捷方式 `~/Desktop/HandDock.app`，双击进入选关界面。
如果提示"无法验证开发者"：右键 → **打开** → 再点一次「打开」（只问一次）。

或命令行：
```bash
open UnityMolVR/Builds/Desktop/HandDock-v0.1.0.app
```

### Windows

解压 `UnityMolVR/HandDock-Windows-动画版.zip`，**整个文件夹解压**（不是单独拿 exe），
运行 `HandDock.exe`。`HandDock_Data/`、`UnityPlayer.dll`、`MonoBleedingEdge/` 必须和 exe 在一起。

### 头显（PICO Neo 3 / Quest）

```bash
adb install -r UnityMolVR/Builds/HandDock-v0.1.0.apk
```

> ⚠️ **VR 模式未在真实头显上验证过**（组内暂无设备）。代码路径已实现并通过几何/点击自检，
> 但"戴上去真的能看见、能抓"没有实测。详见 `PRD.md` 的风险节。

---

## 怎么玩

| 操作 | 键 / 动作 |
|---|---|
| **平移配体**（贴着口袋挪） | 鼠标左键拖动 |
| **转动配体**（调朝向） | `Shift` + 左键拖动 |
| 推近/推远配体 | 滚轮 |
| 旋转视角 | 鼠标右键拖动 |
| 缩放视角 | `Ctrl` + 滚轮 |
| 本地精修 30 步 | `空格` |
| 回到起始位姿 | `R` |
| 显示/隐藏晶体构象（答案） | `G` |
| 让算法自己试一次 | `K` |
| 提交并判分 | `Enter` |
| 运行时自检面板（FPS/批次/追踪） | `F1`（头显里是右手 `B`） |
| 回选关 | `ESC` 或 `B` |
| 选关 | `1`–`4` |
| 下一关（结果面板上） | `N` |
| 截图 | `P` |

**四关**：HIV-1 蛋白酶（教学，1500 原子）→ EGFR 酪氨酸激酶（进阶，2900）→
SARS-CoV-2 主蛋白酶（挑战，2400）→ 新冠病毒刺突蛋白（压力测试，22812）。

---

## 从源码跑起来

### 环境要求

| 组件 | 版本 | 说明 |
|---|---|---|
| Unity | **2022.3.62f3c1** | 必须这个版本，见 `ProjectSettings/ProjectVersion.txt` |
| Unity 模块 | Windows Build Support (Mono)、Android Build Support | 出包用 |
| Python | 3.x（打分参考实现、PPT 生成） | 可选，只在跑参考实现/生成 PPT 时需要 |
| Docker（可选） | — | 分子预处理（Meeko/openbabel），见 `tools/dock/` |

> **XR 包已离线嵌入** `UnityMolVR/Packages/`（inputsystem / xr.core-utils / xr.management /
> xr.openxr / xri / legacyinputhelpers）。**不要删各包的 `Tests/` `Samples~` `Documentation~` 之外
> 的东西**——当初为了消 NUnit 报错删过这三个目录，别删错了。
> Windows Build Support 的安装方式见 `HANDOFF.md`（Hub 的 headless 参数已失效，要直接下 pkg）。

### 打开工程

```bash
# Unity Hub 打开 UnityMolVR/，或者：
/Applications/Unity/Unity.app/Contents/MacOS/Unity -projectPath UnityMolVR
```

### 跑测试

```bash
cd UnityMolVR
./run_tests.sh          # 核心回归，16 项，约 2-3 分钟
./run_tests.sh --list   # 看所有测试
```

详细说明见 `TESTING.md`。

### 出包

```bash
cd UnityMolVR
U=/Applications/Unity/Unity.app/Contents/MacOS/Unity

$U -batchmode -projectPath . -executeMethod BuildDesktop.Run -quit   # macOS → Builds/Desktop/HandDock-v0.1.0.app
$U -batchmode -projectPath . -executeMethod BuildWindows.Run -quit   # Windows → Builds/Windows-v0.1.0/HandDock.exe
$U -batchmode -projectPath . -executeMethod BuildApk.Run -quit       # Android → Builds/HandDock-v0.1.0.apk
```

---

## 项目结构

```
molecular-docking-vr/
├── PRD.md                    ← 产品需求文档（课程要求）
├── TESTING.md                ← 测试策略与回归流程（课程要求）
├── README.md                 ← 本文件
├── HANDOFF.md                ← 开发进度与踩坑记录（给接手的人）
├── UnityMolVR/               ← Unity 工程
│   ├── Assets/Scripts/       ← 运行时（60 个 .cs，7600 行）
│   ├── Assets/Editor/        ← 38 个自检入口 + 3 个出包入口
│   ├── Assets/Resources/     ← 材质、字体（Noto Sans SC）
│   ├── Packages/             ← 离线嵌入的 6 个 XR 包
│   └── run_tests.sh          ← 统一回归入口
├── pipeline/                 ← 分子预处理（Python + micromamba 环境）
├── bench/                    ← Vina 打分参考实现（C# / Python 互校）
├── results/                  ← 实测数据（PPT 与文档的数据源）
├── build/                    ← PPT 生成链与讲稿
├── docs/使用说明.md           ← 给最终用户的操作说明
└── template.pptx             ← 老师的开题模板
```

### 关键文件

| 文件 | 是什么 |
|---|---|
| `Assets/Scripts/VinaScoring.cs` | **打分函数唯一真源**，与官方 Vina 误差 <1e-4 |
| `Assets/Scripts/GameApp.cs` | 选关、关卡管理、结果面板、全局键位 |
| `Assets/Scripts/DockingDemo.cs` | 一关的运行时（渲染/交互/判分/动画） |
| `Assets/Scripts/MoleculeRenderer.cs` | Instanced 渲染（22812 原子 25 draw call） |
| `Assets/Scripts/VrRig.cs` | XR 相机、双手、世界空间画布 |
| `results/unity-loop-experiments.md` | 六组闭环实验的原始数据（PPT 的数据源） |

---

## 设计要点（为什么这么做）

### 1. 分数只是排序器，不是答案

1 埃以上分得清，0.5 kcal/mol 量级分不清。所以 HUD 除了总分还给**几何证据**：
位置偏差多少埃、朝向偏差多少度、主要绕哪个轴。只给一个数字会让人误以为"分数高就是对的"。

### 2. 机器两端都强，中间是真空

- 已知位点附近刚体精修：位置 6/6 救回（0.5–6 Å）
- 全盲搜索：0/20
- **中间**：口袋中心 + 随机朝向 40%；再叠 ±3 Å 平移 35%

这三条数字就是整个项目的立项依据。见 `results/unity-loop-experiments.md`。

### 3. 算法试摆（K 键）不是答案生成器

它的文案明说"算法也会错"。这是有意的：自对接实验显示，在当前的分子准备下
（受体无极性氢、配体键级靠几何推断），搜索到的"最优"位姿本身就不是天然构象——
我们和官方 Vina 在 1HVR 上以同样方式失败（10.03 Å vs 10.08 Å）。
**两个独立实现以同样方式失败，说明瓶颈在准备流程不在搜索器。** 这个失败本身支撑了
"把判断权交给人"的主张。

---

## 已知限制（诚实清单）

| 限制 | 影响 |
|---|---|
| **VR 未实机验证** | 组内无头显。XR 代码只验证了几何与点击逻辑 |
| **桌面播放器首帧起不来** | 本机 macOS player 启动后卡在图形初始化（未定位），只能用 Editor 内验证 |
| **任意 PDB 鲁棒性未做** | 只支持四关预置结构，异常 PDB 行为未覆盖 |
| **不是完整对接引擎** | 不实现构象搜索/柔性配体/溶剂化，是"人给初值 + 机器精修" |
| **Windows 只在虚拟机验证** | Win11 ARM + Prism 模拟 x64，性能不代表真机 |
| **不是科研模式** | 四关都是「有标准答案」的教学题（RMSD/BEST 直接可见），当前没有盲测/自定义体系入口 |

---

## 可拓展前景：科研接口（v0.1 不做）

现在四关都是**有标准答案**的教学题。同一套打分 / 能量分解 / 精修，从架构上可以这样长出
「科研」分支（只是留了口子，**本版不实现**）：

1. **盲测模式**——选 4 关之外的 held-out 共晶、初始 pose 随机、隐藏 RMSD 与提示，只给分数和
   能量分解；记录并导出位姿、轨迹、用时。用来回答一个真问题：*人 + 打分函数能不能补上
   纯机器盲搜 0/20 的区间？*（证据见 `results/unity-loop-experiments.md`）
2. **研究台**——任意 PDB + 候选配体，没有标准答案（无 RMSD），只做「位姿假设」并导出给离线
   Vina / 湿实验复核。

诚实边界：本项目的打分是**刚体、无溶剂、无质子化**的经验函数，因此这条前景只能叫
「位姿假设生成器」；**不能说 v0.1 已经能研发新药**。

---

## 合规与致谢

| 资源 | 许可 | 出处 |
|---|---|---|
| AutoDock Vina 打分函数 | Apache-2.0 | 源码级复现，未调用官方二进制 |
| 蛋白结构 1HVR / 1M17 / 6LU7 / 6VXX | 公开可用 | RCSB PDB |
| Noto Sans SC 字体 | SIL OFL 1.1 | Google Fonts（附 `OFL.txt`） |
| Unity / OpenXR / XRI | 各自许可 | Unity Technologies / Khronos |

---

## 文档索引

| 想知道什么 | 看哪个 |
|---|---|
| 这个产品做什么、给谁用、范围到哪 | `PRD.md` |
| 怎么跑测试、改了代码要跑哪些 | `TESTING.md` |
| 开发到哪了、踩过什么坑 | `HANDOFF.md` |
| 怎么玩 | `docs/使用说明.md` |
| 实测数据 | `results/` |
| 开题汇报材料 | `build/开题汇报-HandDock.pptx` + `build/开题汇报讲稿.md` |

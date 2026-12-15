# AI 生成代码的审视与校验

> 课程要求：「AI 生成的代码会有很多坑，我们需要构建测试案例进行保护，要进行回归测试，尽量选用一些自动测试框架进行自动测试，实践一下 devops 流程」
>
> 这份文档记录的是**我们实际踩过的坑**，以及每个坑是怎么被发现、怎么被永久防住的。
> 不是"我们很小心"的表态，是可复现的记录。

---

## 一、基本立场

本项目大量代码由 AI 协作生成。我们不认为"AI 写的代码更差"——**它更危险的地方是"看起来对"**：

- 它会写出语法正确、逻辑自洽、甚至带着详细注释的代码，但**假设是错的**
- 它会在编辑器里跑通，但**打包后静默失效**（shader 被 strip、字体回退、UI 洋红）
- 它会修一个 bug 引入另一个，且**新 bug 的表现离原因很远**

所以我们的原则不是"多检查"，而是**把每个已知的坑变成一个会自动失败的断言**。
断言跑得比人快，也比人诚实。

---

## 二、坑的分类与实例

### A 类：编辑器能跑，打包后静默失效（最危险）

这类坑最贵，因为开发全程都是"好的"，直到交付那一刻才发现。

#### A1. 自定义 shader 被构建剔除 → player 里原子一个都不画

| | |
|---|---|
| **现象** | 编辑器里分子正常渲染，打包后 player 里**只有 UI，没有分子** |
| **根因** | `MolViz/AtomInstanced`、`MolViz/Glow` 只通过 `Shader.Find()` 引用，**没有任何材质资产引用它们** → 构建时被 strip 掉 |
| **AI 犯的错** | `Shader.Find()` 在编辑器里总能找到，所以本地测试永远通过 |
| **修法** | `Assets/Editor/MakeMaterials.cs` 生成 `Assets/Resources/MolVizAtom.mat` / `MolVizGlow.mat`（`enableInstancing = true`），运行时优先 `Resources.Load<Material>(...)` |
| **怎么验** | `strings Builds/Desktop/HandDock.app/Contents/Resources/Data/globalgamemanagers \| grep MolViz` 必须有命中 |
| **永久防线** | 材质走 `Resources/`，不再依赖 `Shader.Find()` |

**这里还有一次"修错了"**：我们最初用 `Assets/Editor/ShaderEnsure.cs` 往 `ProjectSettings/GraphicsSettings.asset`
的 `m_AlwaysIncludedShaders` 里塞 shader。结果 **macOS 打包直接失败**：

```
Assertion failed: 'm_LockCount == 0'
Failed to write file: Library/PlayerDataCache/.../unity_builtin_extra
```

→ 教训：**Unity 的 ProjectSettings 有锁，程序化改它要极其小心**。这个方案已废弃（脚本还在，但别用）。

#### A2. `m_AlwaysIncludedShaders` 裁得太狠 → 所有 UI 画成洋红

| | |
|---|---|
| **现象** | 进关卡后"什么都不显示"，截图一片洋红 `(251,0,249)` |
| **根因** | 上一条的副作用：我们为了"确保 shader 不被裁"，反过来把 `m_AlwaysIncludedShaders` **裁到只剩自定义 shader**，把 `{fileID: 10770}`（UI/Default）删了 → 所有 UI 文字与面板背景失去 shader |
| **AI 犯的错** | "减少依赖"这个直觉在 Unity 里是反的：内置 shader 是**基础设施**，不是冗余 |
| **修法** | 必须保持 Unity 默认六条：`7, 15104, 15105, 15106, 10753, 10770`（guid 全 0） |
| **怎么验** | 统计洋红像素（`r>200 and b>200 and g<70`）：修复前 102,832 px → 修复后 **0**，unique colors 1.7 万 |

**诊断手法值得记**：视觉模型看截图不一定可靠，所以改用**像素统计 + 80×36 的 ASCII 亮度图**，
一眼能区分"UI 面板整块洋红"还是"分子没画"。

#### A3. 中文字体在 Windows 上截断

| | |
|---|---|
| **现象** | macOS 正常，Windows 上文字被截断/换行错乱 |
| **根因** | 用 `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`（Arial），中文靠**系统字体回退** → mac 苹方 / Win 雅黑**度量不同** |
| **AI 犯的错** | "能显示中文"就以为对了，没考虑不同平台的字宽差异 |
| **修法** | 内置 `Assets/Resources/Fonts/NotoSansSC-Regular.otf`（Noto Sans SC SubsetOTF，7.9 MB，OFL），`UiFont.Get()` 统一取，取不到才回退 |
| **副作用** | 换字体后度量变了，`ResultCheck` 立刻抓到进关提示溢出（`tipPref=384x127 rect=880x104 fit=False`）→ 改 rect 到 `84/140` |
| **教训** | **换字体 = 改版面**，必须重跑所有版面自检 |

### B 类：生命周期/引用错误，表现与原因离得很远

#### B1. `GameApp` 被连带 `Destroy` → 进关后所有热键失效

| | |
|---|---|
| **现象** | 进关后 ESC 没反应，`1-4` 也失效；但进关前一切正常 |
| **误判过程** | 先怀疑"Unity player 收不到 ESC"（`Input.anyKeyDown` 插桩显示确实没收到），换了 `osascript key code 53` 也一样，差点下结论"播放器问题" |
| **真因** | `GameApp` 组件挂在 **Boot Camera 的子物体**上；`StartLevel()` 结尾 `Destroy(BootCam.gameObject)` 本意是关开场相机，结果**把挂 GameApp 的子物体一起删了** |
| **AI 犯的错** | `Destroy(parent.gameObject)` 销毁整棵子树这个语义被忽略了；而且"关掉相机"用 `Destroy` 本身就是过重的操作 |
| **修法** | `BootCam.enabled = false;`（只关组件不删物体）；`ShowSelect()` 里 `if (BootCam != null) BootCam.enabled = true;` |
| **怎么找到的** | 加一行 `OnDestroy` 打印 `name + parent` → `GAMEAPP OnDestroy name=HandDock parent=Boot Camera` 立刻暴露 |

**排查经验（可复用）**：
- "某个键没反应"先分清是 **输入没到** 还是 **没人处理**
- `Input.anyKeyDown` 插桩只能证明前者；如果 `OnDestroy` 有日志但没有 `SELECT cards`，就是监听者没了
- **别用 `FindObjectOfType<T>()` 掩盖**：对象已销毁时它返回 null，而静态字段 `I` 指向 Unity 的"假 null"，
  `I != null` 也是 false，肉眼很难分辨 —— 看 `OnDestroy` 日志最直接

#### B2. `VrRig` 握着已销毁的旧相机 → 第二关起头显跟随失效

| | |
|---|---|
| **现象** | 第一关正常，第二关起头显不跟随 |
| **根因** | `VrRig.Attach` 原本 `if (Current != null) return Current;` —— 换关重建相机后，rig 仍握着**已销毁的旧相机** |
| **修法** | 加 `Rebind(Camera)`，把新相机接回同一个 rig（手/面板不动） |
| **AI 犯的错** | 单例的"已初始化就返回"模式，在对象会被销毁重建的场景里是错的 |

#### B3. XR 里 UI 根本不渲染 → 戴上就是黑屏

| | |
|---|---|
| **现象** | 桌面正常，头显里黑屏 |
| **根因** | `GameApp.BuildUi` 调 `VrRig.AttachCanvas` 时 `VrRig.Current` 还是 null（rig 是进关时 `DockingDemo` 才建的）→ 画布留在 `ScreenSpaceOverlay`，**XR 里不渲染** |
| **修法** | `Boot` 时若有 XR 先建一台 `Boot Camera` 撑起 rig，让选关界面立即可用；进第一关时 `VrRig.Attach(Demo.Cam)` 交棒，再 `RerigCanvas()` 把 AppUI 重新挂到世界空间 |
| **AI 犯的错** | 初始化顺序在桌面模式下无关紧要，在 XR 里是致命的 |

**这一条特别值得说**：它是**只在头显里才会炸、桌面完全看不出来**的 bug。
我们靠"读代码 + 想象 XR 渲染路径"发现了两条同类问题。这正是 PRD 里"VR 未实机验证"是真实风险的原因。

### C 类：数值/物理语义错误

#### C1. 共价配体被自己的共价键罚分

| | |
|---|---|
| **现象** | 6LU7 的 PJE（N3 类）在**晶体位姿**（标准答案）上得分 **+7.10**（应该是负的、好的） |
| **根因** | PJE 与 Cys145 的 S 成键（1.79 Å）、6VXX 的 NAG 与 Asn 的 ND2 糖苷成键（1.51 Å）。按**非共价**打分时，这个"键"被当成**严重空间碰撞** |
| **AI 犯的错** | 把"所有原子对都按非共价相互作用打分"当成理所当然，没考虑共价配体这个类别 |
| **修法** | `AtomGrid.SetCovalentPairs` 在晶体位姿上标定"哪一对是键"，**只跳过这一对**；其余接触照常打分 |
| **验证** | 晶体位姿得分变成 −1.02 / +0.15；**玩家把配体压进蛋白仍然爆红**（撞进口袋 +33.04、sparks 15、clash 15）→ 说明修复没有放过真正的碰撞 |
| **教训** | 修 bug 时要**同时验证"该好的好了"和"该坏的还坏"**，否则可能把判据改松了 |

#### C2. 精修只做平移 → 得出"机器修不动朝向"的错误结论

| | |
|---|---|
| **现象** | 早期实验结论是"机器只能修位置，修不了朝向" |
| **根因** | `DockingController.Refine` 当时只做平移 |
| **修法** | 改成完整刚体优化（6 平移 + 6 旋转方向）→ **结论随之推翻** |
| **教训** | **凡涉及"能力边界"的结论，必须确认代码是最新版**。这条已经写进 HANDOFF 的坑清单 |

#### C3. 打分数字全线错误 → 六组实验重跑

| | |
|---|---|
| **现象** | 对外材料里出现 `−95.269` 这个数，与后来实测对不上 |
| **根因** | 硬编码的旧数值，代码改了没同步 |
| **修法** | `LoopTest/BasinTest/OrientTest` 里的硬编码改成**现算** `crystalScore`；A–F 六组实验全部重跑 |
| **教训** | **测试里不许硬编码期望值**，要么现算，要么从单一真源读 |

### D 类：环境/工具链的坑（不写下来就要重踩）

| 坑 | 症状 | 解法 |
|---|---|---|
| 桌面播放器起不来第一帧 | `HandDock.app` 启动后停在 `memorysetup-*`，不打 `GAMEAPP Boot()` | **未定位**。改用 Editor 内 `-executeMethod` 验证，别用 player 做自动化 |
| `-nographics` 读到黑帧 | 像素测试"通过"但什么都没验证 | 需要读像素的测试**不能加** `-nographics` |
| batchmode 下 `AddComponent` 不调 `Awake` | 组件状态没初始化，测试假失败 | 每个组件加 `EnsureInit()`，测试里显式调 |
| batchmode 下 `LateUpdate` 不跑 | HUD 不刷新 | 手动 `RefreshHud()` |
| batchmode 下 `Graphics.DrawMeshInstanced` 不执行 | 分子不画 | 走 `CommandBuffer` |
| APK 越打越胖（23→34→45 MB） | 包内三份 `libil2cpp.so` | 增量打包把旧产物塞进去了；`BuildApk.Run` 每次先清 `Temp/il2cppOutput` 等 |
| APK 清缓存后打包失败 `duplicate symbol` | `ld.lld: error: duplicate symbol: Atom__ctor_...`（40 个） | 再删 `Library/Bee` 全量重建 |
| Unity Hub headless 装模块失效 | `bad option: --headless` | 直接下官方 pkg 解包拷进 `PlaybackEngines/` |
| Windows 虚拟机键盘注入被输入法改写 | `echo HELLO` → `"EO` | **放弃键盘注入**，改走 SSH |
| `.sdf` 后缀被安全网关拦 | 下载配体文件被拒 | 换格式或让用户手动下载 |

---

## 三、这些坑教会我们什么（方法论）

### 3.1 三道防线

| 防线 | 防什么 | 具体做法 |
|---|---|---|
| **第一道：单一真源** | 数字对不上 | `VinaScoring.PairParts` 是总分的唯一来源；五项分解、逐原子染色都从同一趟循环聚合（`TermsTest` 守这条） |
| **第二道：自动化断言** | 改坏了自己不知道 | 38 个自检入口 + `run_tests.sh` 一条命令跑完 |
| **第三道：独立实现互校** | 自己写错自己验 | 打分函数有 C# 和 Python 两套独立实现，误差 <1e-4；自对接结果与官方 Vina 对拍 |

**第二道防线的关键设计**：断言要**验证"该好的好了"和"该坏的还坏"**。
例：`ClickCheck` 不只验证"射线能命中按钮"，还验证"偏 0.9 m 看别处**不**命中"——
否则一个"永远返回 true"的假实现也能通过。

### 3.2 什么样的断言是好的

| 差的断言 | 好的断言 |
|---|---|
| `Assert(score < 0)` | `Assert(Math.Abs(五项之和 - 总分) < 1e-5)` |
| `Assert(按钮存在)` | `Assert(派发 pointerClick 后 CurrentIndex 从 0 变 1)` |
| `Assert(渲染成功)` | `Assert(能量云占屏 1.46% ± 0.3%)` |
| `Assert(字体加载了)` | `Assert(所有文本 prefW ≤ rectW)` |

**共同点**：好的断言有一个**具体的、可证伪的数字或状态转移**。

### 3.3 遇到"看起来对"的代码，先问三个问题

1. **这个假设在另一个平台/另一个构建配置下还成立吗？**（A 类坑全部来自这里）
2. **这个对象的生命周期是我以为的那样吗？**（B 类坑全部来自这里）
3. **这个数值的物理/化学语义对吗？**（C 类坑全部来自这里）

---

## 四、回归纪律（课程要求的核心）

> 「改一点代码就需要把原来的测试案例跑一遍」

### 4.1 怎么做（不靠自觉，靠工具）

```bash
cd UnityMolVR
./run_tests.sh          # 16 项核心回归，约 75 秒
```

**75 秒**这个数字是设计出来的：如果回归要 10 分钟，人就会跳过它；75 秒的话，
"改完顺手跑一下"是可接受的。

### 4.2 分级

| 场景 | 命令 | 时间 |
|---|---|---|
| 改完一行，想快速确认没炸 | `./run_tests.sh fast` | ~30 s |
| 日常改代码（默认） | `./run_tests.sh` | ~75 s |
| 改打分/渲染核心 | `./run_tests.sh` + 相关 slow 测试 | 几分钟 |
| 打 tag / 交付前 | `./run_tests.sh all` + 三平台出包 | 较久 |

### 4.3 退出码即 CI 判据

```bash
./run_tests.sh && git commit -m "..." || echo "有回归，别提交"
```

`run_tests.sh` 的判读规则里有一条是刻意的：**编译错/异常优先于任何 PASS 标记**。
一个测试可能先打 `RESULT flow=PASS` 然后崩溃，不能被前半句骗过去。

### 4.4 当前没做的（诚实说明）

**没有接 GitHub Actions / 自动构建**。原因是 Unity CI 需要 license 与数 GB 编辑器镜像，
本地 75 秒的回归对这个规模的课程项目已经够用。这是**有意识的取舍**，不是遗漏。
如果要接，`run_tests.sh` 的退出码已经是现成的判据。

---

## 五、结论

AI 协作让我们的开发速度提高了，但**它没有降低对验证的要求，反而提高了**：
因为 AI 写出的代码"看起来更对"——注释齐全、结构清晰、逻辑自洽——所以人更容易跳过检查。

本项目真正的经验是这一条：

> **把每个踩过的坑变成一个会自动失败的断言，然后让断言跑得比人快。**

具体成果：
- 38 个自检入口，覆盖流程/版面/像素/打分/动画/性能/XR
- 一条命令 75 秒跑完核心 16 项
- 打分函数有第二套独立实现互校
- 每个"只在打包后失效"的坑都有对应的产物校验命令

**没解决的**（见 `TESTING.md` 的盲区表）：VR 实机、桌面播放器首帧、任意 PDB 鲁棒性、
Windows 真机性能、长时间稳定性。这些在对外材料里必须如实说明。

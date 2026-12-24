# 尺度之旅 · 3D 资产报告（人体 / 肺）

2026-12-24 · DSH subagent `scale-asset` · Blender 5.2.3 LTS · 单位：米

## 交付物

| 资产 | 文件 | 三角面 | 顶点 | 包围盒尺寸 (x × y × z) | 截图 |
|---|---|---:|---:|---|---|
| 双肺（5 叶） | `UnityMolVR/Assets/Resources/Scale/lung.fbx` | 27,498 | 13,817 | 0.26098 × 0.18576 × 0.26404 m | `results/scale-preview/lung.png` |
| 完整人体（肌肉系统） | `UnityMolVR/Assets/Resources/Scale/body.fbx` | 27,630（重导入） | 14,803 | 0.66328 × 0.27088 × 1.70262 m | `results/scale-preview/body.png` |

- **都 < 30,000 tris**（lung 27,498；body 重导入 27,630，导出前 27,999）。
- 两个 FBX 都只有**一个 mesh object**、**无骨骼 / 无蒙皮 / 无动画**，名称就是 `lung` / `body`，可直接
  `Resources.Load<GameObject>("Scale/lung")`、`Resources.Load<GameObject>("Scale/body")`。
- 800×800 预览：lung 用正交相机从**前上方略偏观察者左侧**（相机方向 ≈ (−0.32, −1, 0.16)），
  body 用同一机位（`tools/scale-assets/build_body.py`）。
- 视角说明（Blender 世界）：`+X = 解剖左（患者左）`，`−Y = 前（anterior）`，`+Z = 上`。
  lung 预览里：**图右侧 = +X = 解剖左肺（珊瑚色 #E07A7A）**，图左侧 = −X = 解剖右肺（蓝 #6FA8DC）。

![lung 预览](scale-preview/lung.png)
![body 预览](scale-preview/body.png)

---

## 1. 肺 · `lung.fbx`

**来源**：Z-Anatomy `Visceral100.fbx` 的五个肺叶 mesh —— 直接用已有文件 `/tmp/Visceral100.fbx`
（18,401,708 B，sha256 `22b301c9…c6bb83d0e`）。

| 源 mesh | 顶点 | 三角 | 源 bbox（世界，m） |
|---|---:|---:|---|
| Superior lobe of left lung | 4,662 | 9,290 | [0.00886, −0.10149, 1.21952] – [0.12298, 0.06928, 1.43102] |
| Inferior lobe of left lung | 4,637 | 9,258 | [0.01839, −0.09915, 1.16698] – [0.12985, 0.08277, 1.36047] |
| Superior lobe of right lung | 3,902 | 7,748 | [−0.11817, −0.08428, 1.29209] – [−0.00796, 0.07138, 1.42948] |
| Middle lobe of right lung | 3,708 | 7,396 | [−0.12358, −0.10247, 1.21556] – [−0.00574, 0.04751, 1.31918] |
| Inferior lobe of right lung | 4,231 | 8,452 | [−0.13113, −0.09258, 1.1699] – [−0.00274, 0.08324, 1.35038] |
| **合计** | **21,140** | **42,144** | 并集 x −0.13113..0.12985，y −0.10247..0.08324，z 1.16698..1.43102 |

- **结构**：5 个肺叶 join 成单一对象 `lung`（mesh `lung`），Decimate「Collapse」ratio **0.65252**
  → **27,498 tris / 13,817 verts**（**5 个连通岛**，顶点数 3312 / 3274 / 2918 / 2420 / 1893），
  所以五叶都还在、没有丢叶。
- **材质**：2 个材质槽，按原左右肺组分配：
  - `LungLeft` = `#E07A7A`（珊瑚色，13,122 faces，+X = 解剖左）
  - `LungRight` = `#6FA8DC`（蓝，14,376 faces，−X = 解剖右）
  - 材质名 / 颜色是 Blender 里新做的，**不随源资产**；原 Visceral 材质只有默认灰。
- **原点（origin）**：x=0 中矢面，y/z 取五叶并集 bbox 的几何中心。重定心前的世界位置
  = (0, −0.00962, 1.299)。最终本地 bbox：min [−0.13113, −0.09289, −0.13202]，
  max [0.12985, 0.09288, 0.13202]，size **0.26098 × 0.18576 × 0.26404 m**（真实成人肺大小）。
- **朝向（Blender / FBX 重导入验证）**：+X 左，−Y 前，+Z 上；前缘在 −Y 侧。
- **FBX 复核**：FBX 重新导入后 1 个 object（MESH），13,817 verts / 27,498 tris，材质名
  `LungLeft` / `LungRight`，location=0、rotation=0、scale=1。文件 766,748 B，
  sha256 `e317c7783b023509966c3b168ead808fb15730d32ce701ec811f8866dcfd2f5e`。
- **视觉复核**：modlens 识别出两个肺形（紫/豆形），左右分色清楚，无破洞、碎片、明显错位。
- 构建脚本：`tools/scale-assets/build_lung.py`；核验日志 `lung_build_report.json`、`lung_verify.json`。

## 2. 人体 · `body.fbx`

**来源**：Z-Anatomy `MuscularSystem100.fbx`（`PC-Version` 分支，37,343,180 B），下载保存在
`tools/scale-assets/_src/MuscularSystem100.fbx`，sha256 `4c19df53…e1dfea2279`。
（直连 raw.githubusercontent.com 仅 ~22 KB/s，改用 `https://ghfast.top/` 前缀下载到 858 KB/s。）

- 源：686 个 mesh / 2,323,575 tris / 1,166,469 verts；其中 3 个 0-tri 的辅助截面
  `Cross Section X.001` / `Y.001` / `Z.001` 已剔除，剩 **683 mesh、2,323,575 tris** 全部 join。
- **处理**：先记下所有对象世界矩阵 → 解除 parent 并恢复矩阵 → 对共享 mesh datablock
  的对象做 mesh copy → `mesh.transform(世界矩阵)` → join → Decimate「Collapse」ratio
  **0.01205** → **27,999 tris / 14,803 verts**，单一材质 `BodyMuscle` `#D8C7B5`。
- **原点**：双脚之间的地面 —— x=0 中矢面、y=bbox 深度中心、z=脚底（bbox min）；重定心前
  的源世界最低 z=0.00645、前后中心 y=−0.00316。
- **最终 bbox（本地）**：min [−0.33164, −0.1333, −0.00084]，max [0.33164, 0.13758, 1.70178]
  → **0.66328 × 0.27088 × 1.70262 m**，即 1.70 m 高的 1:1 人体。
- **朝向**：+X 解剖左，−Y 前（面朝 −Y），+Z 上；是「去皮肤肌肉解剖模型（écorché）」，
  站立、双臂自然下垂略外展、头到脚完整。
- **FBX 复核**：重新导入 → 1 个 object（MESH）`body`，14,803 verts / **27,630 tris**，
  唯一材质 `BodyMuscle`。导出前 27,999 → 重导入 27,630，是 FBX 导出时丢弃了少量退化三角
  并合并了孤立顶点；**以 27,630 为准，仍 < 30k**。文件 812,508 B，sha256
  `279ab2486ad28ae5f5da9cbfdb99cf0cabeba338a043f787c8dd35043d5bf0f6`。
- **视觉复核**：modlens 判为「完整站立男性人体、头到脚、双臂双手双腿，无缺肢 / 漂浮碎片」，
  表面是粗糙雕刻感（1.2% 的 decimation 必然如此）。**尝试 voxel remesh 4 mm（28k tris）
  以改善表面，结果出现 holes / 凹陷，已放弃**（测试文件 `body_remesh_test.*` 留档说明，未使用）。
- 构建脚本 `tools/scale-assets/build_body.py`；日志 `body_build_report.json`、`body_verify.json`。

## 3. Unity 接入 / 朝向建议

**两个 FBX 的 GlobalSettings 一致**（Blender FBX 默认导出）：`UpAxis=Y, FrontAxis=Z(+), CoordAxis=X(+)`，
mesh 节点 Lcl Rotation = −90°X，UnitScaleFactor=100（cm → 米）。因此两资产在 Unity 里应使用
**同一套导入设置**，相对位置才可靠。

1. 用默认 FBX 导入设置，**不要手动改 imported root 的轴 / 旋转 / scale**（Unity 可能用 root
   Transform 做右手→左手轴补偿；只缩放 / 旋转你的父级空物体来摆设）。
2. 实测（重导入确认）只有 1 个 MESH，没有骨骼、没有 Avatar；把它当静态 mesh 用。
3. **摆放到胸前**（假设 Unity 里 body 是习惯的 +Y 上、+Z 前、−X 解剖左，高 1.70 m，脚在 y≈0）：
   ```csharp
   var body = Object.Instantiate(Resources.Load<GameObject>("Scale/body"));
   var lung = Object.Instantiate(Resources.Load<GameObject>("Scale/lung"), body.transform);
   lung.transform.localPosition = new Vector3(0f, 1.299f, 0.0096f); // ≈ 胸高，左右居中，略偏前
   lung.transform.localRotation = Quaternion.identity;
   lung.transform.localScale = Vector3.one;
   ```
   肺的包围盒竖跨 y≈1.167–1.431 m，正好是胸腔位置；两肺横向 x ≈ ±0.131 m，与 0.663 m 肩宽
   的 1.70 m 人体比例吻合。**若实测 root 有非单位 rotation**，用包围盒对齐更稳：
   `lung.position = new Vector3(b.center.x, b.min.y + 1.299f, b.center.z)`（`b` 为 body 的
   `Renderer.bounds`，目标高度 1.299 = 五叶 bbox 中心；0.0096 m 的深度偏差可忽略）。
4. **朝向必须用颜色自查**：`LungLeft` 珊瑚 `#E07A7A` 应是患者自己的左肺 —— 即模型面朝你时
   位于**图上你的右手边**；`LungRight` 蓝 `#6FA8DC` 在图左。若 Unity 里看到珊瑚色在图的左边，
   说明导入产生了镜像（不是我做的 FBX 内数据问题），把父级 `localRotation` 用 Y 轴 180°
   并核对左右颜色，或把导入的 `Bake Axis Conversion` / 轴设置改一致。**我在本任务中不能跑
   Unity（另一个 agent 在跑），这一步留给 Unity 侧确认。**
5. 颜色不一定能从 FBX 材质带到 Unity（导入器常新建灰材质）—— 如果两肺都是灰的，把
   `LungLeft = #E07A7A`、`LungRight = #6FA8DC`、`BodyMuscle = #D8C7B5` 手动设到 Unity 材质上。
   这三组值也在 `lung_build_report.json` / `body_build_report.json` 里。
6. 肺与人体是同一 Z-Anatomy 坐标世界、1:1 米制；上面数值均以**米为标准**（不用 ×0.01 或 ×100）。

## 4. 来源与许可（必须保留署名）

- 来源仓库：<https://github.com/LluisV/Z-Anatomy>，`PC-Version` 分支：
  `Resources/Models/FBX/Visceral100.fbx`（肺）、`Resources/Models/FBX/MuscularSystem100.fbx`（人体）。
- **许可：CC BY-SA 4.0**（仓库 README 与 LICENSE 明确；GitHub API 的 license 字段显示
  Other/NOASSERTION 是检测器问题，不是许可）。完整文本存
  `tools/scale-assets/_src/Z-Anatomy-LICENSE`（通过 GitHub contents API 取得）。
- 许可证文件顶部署名原文（建议跟着资产写进 README / 关于页）：
  > Lluís Vinent Juanico developed this app, incorporating models from the Z-Anatomy project [CC-BY-SA].
  > Other contributors: Gauthier Kervyn.
- 本次改动：**肺** = 取 Visceral100 的 5 个肺叶 join + Decimate 65.25% + 重设原点 + 新加两个颜色材质；
  **人体** = 取 MuscularSystem100 的 683 个肌肉 mesh（剔除 3 个截面 helper）join + Decimate 1.2%
  + 重设原点 + 单色材质。**衍生作品仍为 CC BY-SA 4.0**，请保留来源链接与署名，
  并在分发/展示处注明「已裁剪 / 减面」。

## 5. 复核清单 / 可重复性

- `tools/scale-assets/build_lung.py`、`build_body.py` 在 Blender（`Blender -b -P`）里构建后重导入
  `verify_fbx.py` 核对：对象数、verts/tris、bbox、材质、5 个肺岛。
- 关键报告：`lung_build_report.json`（含五叶原表、decimate 比例、bbox、materials、islands）、
  `lung_verify.json`、`body_build_report.json`、`body_verify.json`、`*_probe.json`。
- 预览与 modlens 结果：`results/scale-preview/*.png`、`tools/scale-assets/body_vision.json`、
  `lung` 的视觉结论（无独立 json，见本报告）。
- sha256：lung.fbx `e317c778…dcfd2f5e`；body.fbx `279ab248…5bf0f6`；lung.png `015067c7…0aded10`；
  body.png `6b278873…4cbba4`；源 Visceral `22b301c9…6bb83d0e`；源 Muscular `4c19df53…e1dfea2279`。
- 未做 / 留给后续：**Unity 侧视觉确认朝向与材质颜色**；没有 LOD、碰撞体、骨骼（纯静态展示 mesh）。
- 未跟踪 / 额外留档：`tools/scale-assets/_src/MuscularSystem100.fbx`（37 MB 源缓存，验收后可删）、
  `.blend` 构建存档、remesh 失败测试。Unity 自己生成的 `.meta` 未改。

## 6. 过程中踩过的坑（别再走）

1. **共享 mesh + 负 scale 的镜像对象**：MuscularSystem 有 544 个对象共享 mesh datablock
   （`.l/.r` 成对，很多负 scale / 非零 rotation，还挂在有非单位 scale 的 parent 空物体下）。
   直接 join 会把 transform 应用多次，bbox 变 0.93×1.98×3.37。先 `o.data = o.data.copy()`
   （users>1 时）再 `mesh.transform(matrix_world)`，最后 join。
2. **从 parent 空物体上删对象前先记 `matrix_world`**：删 parent 会让 bbox 归零/错位；
   记录 world→删 parent→ `o.matrix_world = saved` →再变换。第一次实测 bbox 也到过
   0.93×1.98×3.37 的假值，就是这一步做早了。
3. **0-tri 的 `Cross Section *` 三个辅助平面** 会污染包围盒和对象数，直接丢。
4. **voxel remesh 4 mm 看似优雅但会破洞**：实测有洞/凹坑，放弃；Decimate Collapse 是可用解。
5. **modlens 工具在本会话报 127.0.0.1:65532 ECONNREFUSED**（环境代理已死）：
   `env -u http_proxy -u https_proxy -u HTTP_PROXY -u HTTPS_PROXY -u ALL_PROXY -u all_proxy`
   后直连 `https://ghfast.top/…` 可下载；modlens 用 CLI
   `node ~/.dsh/profiles/desktop/node_modules/@liustack/modlens/dist/main.js analyze -i <png> -o <json>`。
6. 本机没有可用的“看图片”通道给 `deepseek-v4.1-flash`，preview 的视觉检查由 modlens 完成。

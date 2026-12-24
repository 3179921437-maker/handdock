using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// ============================================================================
//  自包含演示装配：运行时把整个"VR 分子对接"场景搭出来
//  —— 没有 prefab、没有场景资源依赖，从 PDB 文件直接长出一个可玩原型。
//
//  桌面验证：建一个空 GameObject 挂上本脚本，Play 即可。
//  离屏出图：Editor 里的 ShotDemo 调 Build() + 渲染一帧。
// ============================================================================

public class DockingDemo : MonoBehaviour
{
    [Header("数据")]
    public string ProteinFile = "1HVR.pdb";
    public string LigandResName = "XK2";
    /// <summary>配体只取这一条链/这一号残基（6VXX 这类对称多聚体必须指定，否则会抓出几十份）</summary>
    public int LigandResSeq = -1;
    public char LigandChain = '\0';

    [Header("外观")]
    public float ProteinAtomScale = 0.26f;
    public float LigandAtomScale = 0.34f;
    public bool ShowHydrogens = false;
    public Color Background = new Color(0.043f, 0.051f, 0.078f, 1f);

    [Header("相机")]
    public float FieldOfView = 38f;
    public float FramingDistance = 2.45f;

    public MoleculeRenderer Protein { get; private set; }
    public MoleculeRenderer Ligand { get; private set; }

    /// <summary>蛋白分子数据（测试脚本要包围盒/原子数）</summary>
    public Molecule ProteinMol { get; private set; }
    public DockingController Controller { get; private set; }
    public Camera Cam { get; private set; }
    public OrbitCamera Orbit { get; private set; }
    Vector3 _framedCenter;
    public EnergyView Energy { get; private set; }
    public PocketField Field { get; private set; }
    public GlowPoints Sparks { get; private set; }
    public GlowPoints FieldPoints { get; private set; }
    public string FieldLog { get; private set; }
    public GlowPoints Ghost { get; private set; }
    public bool GhostOn { get; private set; }
    // ---- v0.2.0 关键接触（氢键虚线 + 数字面板，H 开关）----
    public GlowPoints InteractionDots { get; private set; }
    public InteractionView Interactions { get; private set; }
    public bool InteractionsOn { get; private set; }
    Text _verdictText;
    UnityEngine.Rendering.CommandBuffer _cb;
    public Canvas Ui { get; private set; }

    // Build() 造出来的东西必须自己记住：它们大多是场景根物体（相机/灯/分子/画布），
    // 不挂在 Level_XXX 下面，所以 GameApp 只 Kill(_demoRoot) 是清不掉的——
    // 换关后旧相机不断累积，Camera.main 永远返回第 1 关那台，新分子被画进旧视锥，
    // 表现就是"结束关卡按下一关，只剩 UI 没有 3D"。
    readonly List<GameObject> _owned = new List<GameObject>();

    GameObject Own(GameObject go)
    {
        if (go != null) _owned.Add(go);
        return go;
    }

    /// <summary>销毁本次 Build 造出的全部对象。GameApp 换关前必须调它。</summary>
    public void Teardown()
    {
        // 必须先 SetActive(false) 再 Destroy：Destroy 要到帧末才真正生效，而 StartLevel
        // 会在同一帧里立刻 Build 下一关。旧相机只要还 active，Camera.main / 拾取就会
        // 拿到它，新分子被画进旧视锥——这就是"按下一关只剩 UI"的现场。
        for (int i = 0; i < _owned.Count; i++)
        {
            var go = _owned[i];
            if (go == null) continue;
            go.SetActive(false);
        }
        for (int i = 0; i < _owned.Count; i++)
        {
            var go = _owned[i];
            if (go == null) continue;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }
        _owned.Clear();
    }

    void OnDestroy() { Teardown(); }

    Text _scoreText, _bestText, _rmsdText, _hintText;
    Text _titleText, _briefText;
    Text[] _termTexts;
    Text _interactCountText, _interactSubText;
    Text[] _interactResTexts;
    /// <summary>右上角关键接触面板的数字 + 残基因（测试 / 截图文字用）</summary>
    public string InteractionSummary { get; private set; }
    public string InteractionResidues { get; private set; }

    // ---- 教学关的分步提示（只对第 1 关开启）----
    public bool Tutorial;
    int _tutStep;
    float _tutYaw0;
    Text[] _tutTexts;

    /// <summary>当前关卡（由 GameApp 在 Build 之后调用 ApplyLevel 设置）</summary>
    public DockingLevel Level;
    /// <summary>判分完成时回调，GameApp 用它记成绩、给下一关提示</summary>
    public event Action<DockingDemo> Judged;

    // ---- 动画状态 ----
    UiReveal _hudReveal;
    float _animT;
    bool _revealActive;
    float _revealT;
    float _holdPulse;
    float _lastLigScale = 1f;
    const float JudgeKickDur = 0.45f;
    float _kickT;
    bool _kickGood;
    float _ghostAlpha;
    RectTransform _verdictRoot;
    Vector2 _verdictBasePos;
    public float GhostAlpha { get { return _ghostAlpha; } }
    public bool RevealActive { get { return _revealActive; } }
    public float HoldPulse { get { return _holdPulse; } }
    public bool JudgedOnce { get; private set; }

    /// <summary>判分那行字（测试脚本断言用）</summary>
    public string VerdictText { get { return _verdictText != null ? _verdictText.text : ""; } }
    public string HudTitle { get { return _titleText != null ? _titleText.text : ""; } }
    public string HudLine { get { return HudDump; } }
    float _framedRadius = 12f;

    [Header("剖面")]
    [Tooltip("切掉相机与结合口袋之间的蛋白壁，否则配体被埋在里面看不见")]
    public bool ClipEnabled = true;
    [Tooltip("切面沿视线方向相对口袋中心的偏移（Å）。正=切得更靠里，留更多前壁")]
    public float ClipOffset = 3f;

    [Header("口袋聚焦")]
    [Tooltip("只渲染口袋周围这个半径内的蛋白原子；0 = 关闭，显示完整蛋白")]
    public float FocusRadius = 15f;

    /// <summary>搭好整个场景，返回蛋白分子（供外部取统计信息）</summary>
    public Molecule Build(string dataDir)
    {
        var prot = PdbLoader.Parse(System.IO.Path.Combine(dataDir, ProteinFile), null, ShowHydrogens);
        Molecule lig = null;
        try
        {
            lig = PdbLoader.Parse(System.IO.Path.Combine(dataDir, ProteinFile), LigandResName,
                                  ShowHydrogens, LigandResSeq, LigandChain);
        }
        catch { lig = null; }
        if (lig == null || lig.Atoms.Count == 0)
            throw new Exception("配体 " + LigandResName + " 未在 " + ProteinFile + " 中找到");

        // 晶体参考构象（与配体同一残基，用于 RMSD；当前即静止构象）
        var crystal = lig;

        // ---------- 相机 ----------
        var camGo = Own(new GameObject("Main Camera"));
        camGo.tag = "MainCamera";
        Cam = camGo.AddComponent<Camera>();
        Cam.clearFlags = CameraClearFlags.SolidColor;
        Cam.backgroundColor = Background;
        Cam.fieldOfView = FieldOfView;
        Cam.nearClipPlane = 0.5f;
        Cam.farClipPlane = 4000f;
        Cam.allowHDR = false;
        Cam.allowMSAA = true;
        CamGoSetup(camGo, prot, lig);

        // 轨道相机：右键转视角、中键平移、Ctrl+滚轮缩放；VR 里交给头显，不抢相机
        Orbit = camGo.AddComponent<OrbitCamera>();
        Orbit.AllowInput = !VrRig.XrPresent;
        Orbit.Init(_framedCenter, Vector3.Distance(camGo.transform.position, _framedCenter));
        if (Tutorial) { _tutStep = 0; _tutYaw0 = Orbit.AccumulatedYaw; }

        // ---------- 灯光 ----------
        var sunGo = Own(new GameObject("Sun"));
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(40f, 34f, 0f);
        sun.intensity = 1.25f;
        sun.color = new Color(1f, 0.97f, 0.92f);

        var fillGo = Own(new GameObject("Fill"));
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.transform.rotation = Quaternion.Euler(12f, -145f, 0f);
        fill.intensity = 0.42f;
        fill.color = new Color(0.62f, 0.74f, 1f);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.30f, 0.33f, 0.40f);

        BuildBackdrop(camGo);

        // ---------- 分子 ----------
        var pGo = Own(new GameObject("Protein"));
        ProteinMol = prot;
        Protein = pGo.AddComponent<MoleculeRenderer>();
        Protein.EnsureInit();
        Protein.AtomScale = ProteinAtomScale;
        Protein.ShowHydrogens = ShowHydrogens;
        Protein.Cam = Cam;
        Protein.SetMolecule(prot);

        var lGo = Own(new GameObject("Ligand"));
        Ligand = lGo.AddComponent<MoleculeRenderer>();
        Ligand.EnsureInit();
        Ligand.AtomScale = LigandAtomScale;
        Ligand.ShowHydrogens = ShowHydrogens;
        Ligand.Cam = Cam;
        Ligand.SetMolecule(lig);
        // 配体永远不参与剖面/口袋聚焦：这两个是蛋白专用的"看进洞里"的手段。
        // 材质资产里序列化着 _ClipOn=1/_FocusOn=1，不显式关掉的话配体会被切掉正面，
        // 只剩球内壁的暗面，在画面上就是几颗大黑球。
        Ligand.SetClip(false, Vector4.zero);
        Ligand.SetFocus(false, Vector3.zero, 9999f);

        // 入场波纹的延迟：按"离口袋中心的距离"分配，靠近口袋的原子先出现
        Vector3 revealOrigin = lig.Centroid();
        float maxR = 0f;
        for (int i = 0; i < prot.Atoms.Count; i++)
        {
            float d = Vector3.Distance(prot.Atoms[i].Pos, revealOrigin);
            if (d > maxR) maxR = d;
        }
        Protein.SetRevealDelays(revealOrigin, Mathf.Max(maxR, 1f), 0f, 0.55f);
        Ligand.SetRevealDelays(revealOrigin, 30f, 0.10f, 0.20f);

        // ---------- 交互 ----------
        var cGo = Own(new GameObject("DockingController"));
        Controller = cGo.AddComponent<DockingController>();
        Controller.ProteinRenderer = Protein;
        Controller.LigandRenderer = Ligand;
        Controller.Cam = Cam;
        Controller.Setup(prot, lig, crystal);
        if (VrRig.XrPresent) cGo.AddComponent<DockingVrInput>();   // 必须和 Controller 同物体

        // ---------- 效果层 ----------
        var fxGo = Own(new GameObject("EnergyView"));
        Energy = fxGo.AddComponent<EnergyView>();
        Sparks = Own(new GameObject("Sparks")).AddComponent<GlowPoints>();
        Energy.Controller = Controller;
        Energy.Ligand = Ligand;
        Energy.Sparks = Sparks;
        Energy.Audio = fxGo.AddComponent<EnergyAudio>();
        Energy.Audio.EnsureInit();

        // ---------- 口袋能量云 ----------
        FieldPoints = Own(new GameObject("FieldPoints")).AddComponent<GlowPoints>();
        Field = FieldPoints.gameObject.AddComponent<PocketField>();
        Field.Points = FieldPoints;
        Field.Build(Controller.Grid, Controller.LigandCenter);
        FieldLog = PocketField.Log;

        // ---------- 晶体构象幽灵（对齐参考，按 G 开关）----------
        Ghost = Own(new GameObject("GhostPose")).AddComponent<GlowPoints>();
        Ghost.Clear();   // 位置在 ToggleGhost() 里按需填

        // ---------- 关键接触（氢键光点；H 开关）----------
        InteractionDots = Own(new GameObject("InteractionDots")).AddComponent<GlowPoints>();
        InteractionDots.Clear();
        Interactions = new InteractionView { Enabled = true };
        InteractionsOn = true;

        // ---------- 渲染回路 ----------
        // 分子不是真正的 Renderer，必须挂一条常驻 CommandBuffer；
        // 上一版只有编辑器截图脚本会挂，所以 Play 模式下其实什么都没画。
        _cb = new UnityEngine.Rendering.CommandBuffer { name = "HandDock" };
        Cam.AddCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardOpaque, _cb);

        if (VrRig.XrPresent) VrRig.Attach(Cam);

        BuildUi();
        CaptureDefaultHint();
        UpdateClip();
        EncodeFrame();
        RestoreHintIfDue();
        RefreshHud();      // 首帧就要有分数，别等 Update
        StartIntro();      // 入场动画（editmode 时直接落到最终态）

        return prot;
    }

    void CamGoSetup(GameObject camGo, Molecule prot, Molecule lig)
    {
        var b = prot.Bounds();
        float fullRadius = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * 0.5f;

        // 取景必须跟"实际画出来的东西"一致：开了口袋聚焦还按整蛋白取景，
        // 主体就缩成画面中间一小坨。
        Vector3 center;
        float radius;
        if (FocusRadius > 0.1f)
        {
            center = lig.Centroid();
            radius = FocusRadius * 1.35f;
        }
        else
        {
            center = prot.Centroid();
            radius = fullRadius;
        }

        _framedRadius = radius;
        _framedCenter = center;
        var dir = new Vector3(0.52f, 0.34f, -1f).normalized;
        camGo.transform.position = center + dir * (radius * FramingDistance);
        camGo.transform.LookAt(center, Vector3.up);

        // 雾的远近按取景半径缩放：写死数值的话，小关（半径十几埃）整片不起雾、
        // 大关（两万原子）又会糊成一团。
        // 起雾点必须落在**分子前半表面之后**，否则正面原子也被压暗，整片发灰、
        // 颜色读不出来（踩过：按相机距离的倍数设，近处就已经开始起雾）。
        // 相机到中心 = radius * FramingDistance，分子前表面在 camDist - radius，
        // 所以从 camDist - 0.2r 起雾、到 camDist + 1.8r 结束，只压后半。
        ApplyFogScale(radius * FramingDistance, radius);
    }

    /// <summary>把距离雾调到「分子前半表面之后 → 后表面再往后」这一段</summary>
    void ApplyFogScale(float camDist, float radius)
    {
        float near = Mathf.Max(camDist - radius * 0.20f, camDist * 0.55f);
        float far = camDist + radius * 1.80f;
        if (Protein != null) Protein.SetFog(near, far, Background);
        if (Ligand != null) Ligand.SetFog(near, far, Background);
    }

    /// <summary>
    /// 背景幕布：相机前方一块全屏面片，画竖直渐变 + 中心柔光。
    /// 挂在相机下、每帧贴到近裁面稍前的位置，所以永远铺满画面且不参与深度。
    /// 不用 Camera.backgroundColor 是因为纯色没有空气感，是"截图味"的主要来源之一。
    /// </summary>
    void BuildBackdrop(GameObject camGo)
    {
        // 必须从 Resources 取材质：只用 Shader.Find 的话，这个 shader 在构建时
        // 因为没有任何资产引用而被剥离，运行时 Find 返回 null，背景幕布直接消失
        // （AtomInstanced 上面那段注释说的就是同一个坑）。
        var mat = Resources.Load<Material>("MolVizBackdrop");
        if (mat == null || mat.shader == null || !mat.shader.isSupported) return;

        var go = new GameObject("Backdrop");
        go.transform.SetParent(camGo.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Cam.nearClipPlane + 0.05f);
        go.transform.localRotation = Quaternion.identity;

        var mf = go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        mr.sharedMaterial = mat;
        _backdrop = mr;

        // 面片尺寸按视场算：近裁面处能覆盖整个视锥即可
        float h = 2f * Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * (Cam.nearClipPlane + 0.05f) * 1.15f;
        float w = h * 1.9f;
        mf.sharedMesh = QuadMesh(w, h);
    }

    MeshRenderer _backdrop;

    /// <summary>一张单位四边形（-0.5~0.5），UV 0~1</summary>
    static Mesh QuadMesh(float w, float h)
    {
        var m = new Mesh { name = "BackdropQuad" };
        float x = w * 0.5f, y = h * 0.5f;
        m.vertices = new[] {
            new Vector3(-x, -y, 0f), new Vector3(x, -y, 0f),
            new Vector3(x, y, 0f), new Vector3(-x, y, 0f)
        };
        m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateBounds();
        return m;
    }

    // ------------------------------------------------------------------
    //  HUD —— 用 ScreenSpaceCamera，这样离屏 cam.Render() 也能拍到
    // ------------------------------------------------------------------
    void BuildUi()
    {
        var canvasGo = Own(new GameObject("HUD"));
        Ui = canvasGo.AddComponent<Canvas>();
        Ui.renderMode = RenderMode.ScreenSpaceCamera;
        Ui.worldCamera = Cam;
        VrRig.AttachCanvas(Ui, 1100f, 640f, 0.0012f, new Vector3(0f, 0.04f, 0f));
        Ui.planeDistance = 1.2f;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        Font font = UiFont.Get();

        // 暗角：压暗四角，把视线收到分子上。必须在所有面板之前建（SetAsFirstSibling），
        // 否则会盖住 HUD 文字。
        UiSkin.Vignette(canvasGo.transform, 0.52f);

        // 左上：分数面板
        var panel = NewRect("ScorePanel", canvasGo.transform, new Vector2(0, 1), new Vector2(0, 1),
                            new Vector2(28, -28), new Vector2(430, 186), new Vector2(0, 1));
        var bg = panel.gameObject.AddComponent<Image>();
        bg.color = new Color(0.055f, 0.065f, 0.095f, 0.82f);
        AddCorner(panel.gameObject);

        _scoreText = NewText("Score", panel, new Vector2(22, -16), new Vector2(390, 66), 46, new Color(0.96f, 0.98f, 1f), font);
        _scoreText.text = "—";

        _bestText = NewText("Best", panel, new Vector2(22, -84), new Vector2(390, 30), 20, new Color(0.58f, 0.72f, 0.94f), font);
        _bestText.text = "BEST —";


        _rmsdText = NewText("Rmsd", panel, new Vector2(22, -118), new Vector2(390, 30), 20, new Color(0.58f, 0.72f, 0.94f), font);
        _rmsdText.text = "RMSD —";

        _hintText = NewText("Hint", panel, new Vector2(22, -152), new Vector2(400, 26), 15, new Color(0.42f, 0.48f, 0.58f), font);
        _hintText.text = "LMB move   Shift+LMB rotate ligand   RMB orbit   wheel depth";

        // 分数卡下方：五项分解（高斯/排斥/色散/氢键/疏水）
        var termPanel = NewRect("TermPanel", canvasGo.transform, new Vector2(0, 1), new Vector2(0, 1),
                                new Vector2(28, -226), new Vector2(430, 196), new Vector2(0, 1));
        var tbg = termPanel.gameObject.AddComponent<Image>();
        tbg.color = new Color(0.055f, 0.065f, 0.095f, 0.78f);
        AddCorner(termPanel.gameObject);

        var thead = NewText("TermHead", termPanel, new Vector2(18, -10), new Vector2(394, 24), 16,
                            new Color(0.50f, 0.58f, 0.72f), font);
        thead.text = "能量分解 (kcal/mol)";

        _termTexts = new Text[5];
        string[] termNames = { "高斯接触", "远距高斯", "空间排斥", "疏水", "氢键" };
        for (int i = 0; i < 5; i++)
        {
            _termTexts[i] = NewText("Term" + i, termPanel, new Vector2(18, -38 - i * 27),
                                    new Vector2(394, 26), 17, new Color(0.80f, 0.86f, 0.95f), font);
            _termTexts[i].text = termNames[i] + "   —";
        }

        // 底部：操作提示。套一层卡片承托——直接贴在背景上的小字看起来像"没做完"，
        // 有面板托着才像 HUD 的一部分。尺寸比文字块四周各大 14/8，圆角不压字。
        var barPanel = NewRect("BarPanel", canvasGo.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                               new Vector2(0, 8), new Vector2(1048, 62), new Vector2(0.5f, 0));
        // Skin() 要求面板自己已有 Image（它只换 sprite/type，不创建组件）
        var barBg = barPanel.gameObject.AddComponent<Image>();
        barBg.color = new Color(0.07f, 0.10f, 0.16f, 0.72f);
        barBg.raycastTarget = false;
        UiSkin.Skin(barPanel.gameObject, new Color(0.34f, 0.50f, 0.78f, 0.30f), 1.3f, true, 0.42f, 2f);
        var bar = NewRect("Bar", barPanel.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                          new Vector2(0, 8), new Vector2(1020, 46), new Vector2(0.5f, 0));
        var bt = NewText("BarText", bar, new Vector2(0, -3), new Vector2(1008, 42), 15,
                         new Color(0.55f, 0.62f, 0.74f), font);
        bt.alignment = TextAnchor.MiddleCenter;   // 两行都要居中，否则第二行会贴左
        bt.horizontalOverflow = HorizontalWrapMode.Wrap;
        bt.verticalOverflow = VerticalWrapMode.Overflow;
        bt.lineSpacing = 1.1f;
        bt.text = "左键平移 · Shift 转配体 · 右键转视角 · 滚轮推拉 · Ctrl 缩放\n"
                + "SPACE 精修 · K 试摆 · G 答案 · ENTER 判分 · R 重置 · C 视角 · N 下关 · ESC 选关 · H 接触";
        _barText = bt;
        _hintDefault = bt.text;   // 常驻提示：临时提示过期后还原成它

        // 底部栏右上角版本号：贴在 BarPanel 内部右上，不进换行文本，免得挤乱两行操作提示。
        var verRt = NewRect("VerText", barPanel, new Vector2(1, 1), new Vector2(1, 1),
                            new Vector2(-12, -6), new Vector2(120, 22), new Vector2(1, 1));
        _verText = verRt.gameObject.AddComponent<Text>();
        _verText.font = font; _verText.fontSize = 13;
        _verText.color = new Color(0.40f, 0.48f, 0.60f);
        _verText.alignment = TextAnchor.UpperRight;
        _verText.horizontalOverflow = HorizontalWrapMode.Overflow;
        _verText.verticalOverflow = VerticalWrapMode.Overflow;
        _verText.raycastTarget = false;
        _verText.text = AppVersion.Tag;

        // 左下角：教学关三步引导（其他关隐藏）
        var tut = NewRect("Tutorial", canvasGo.transform, new Vector2(0, 0), new Vector2(0, 0),
                          new Vector2(28, 78), new Vector2(452, 116), new Vector2(0, 0));
        var tbg2 = tut.gameObject.AddComponent<Image>();
        tbg2.color = new Color(0.05f, 0.07f, 0.11f, 0.80f);
        AddCorner(tut.gameObject);
        tut.gameObject.SetActive(Tutorial);

        _tutTexts = new Text[3];
        string[] tutLines = { "① 右键拖动 —— 绕口袋转一圈", "② 左键拖动 —— 把配体挪进门口", "③ 按 ENTER —— 提交看看对不对" };
        for (int i = 0; i < 3; i++)
        {
            _tutTexts[i] = NewText("Tut" + i, tut, new Vector2(16, -10 - i * 33),
                                   new Vector2(424, 30), 19, new Color(0.62f, 0.68f, 0.78f), font);
            _tutTexts[i].text = tutLines[i];
        }

        // 右上：关键接触（氢键虚线的数字 + 最强残基）——落在标题/简报下方、右侧空白区
        var intPanel = NewRect("ContactPanel", canvasGo.transform, new Vector2(1, 1), new Vector2(1, 1),
                               new Vector2(-24, -132), new Vector2(320, 168), new Vector2(1, 1));
        var ibg = intPanel.gameObject.AddComponent<Image>();
        ibg.color = new Color(0.055f, 0.075f, 0.105f, 0.80f);
        AddCorner(intPanel.gameObject);

        var ihead = NewText("ContactHead", intPanel, new Vector2(18, -12), new Vector2(284, 24), 16,
                            new Color(0.50f, 0.66f, 0.80f), font);
        ihead.text = "关键接触 · H 开关";

        _interactCountText = NewText("ContactCount", intPanel, new Vector2(18, -40),
                                     new Vector2(284, 30), 19, new Color(0.82f, 0.92f, 1f), font);
        _interactCountText.text = "氢键 — · 疏水 — · 冲突 —";

        _interactSubText = NewText("ContactSub", intPanel, new Vector2(18, -72), new Vector2(284, 22), 14,
                                   new Color(0.42f, 0.52f, 0.66f), font);
        _interactSubText.text = "氢键贡献（kcal/mol）";

        _interactResTexts = new Text[3];
        for (int i = 0; i < 3; i++)
            _interactResTexts[i] = NewText("ContactRes" + i, intPanel, new Vector2(18, -96 - i * 24),
                                           new Vector2(284, 22), 16, new Color(0.55f, 0.90f, 0.95f), font);

        // 顶部：关卡标题 / 任务说明
        // 横向拉伸：左右各留 100，任意宽高比都不会被裁
        _titleText = NewStretchText("LevelTitle", canvasGo.transform, -26, 38, 26,
                                    new Color(0.82f, 0.90f, 1f), font);
        _titleText.text = "";

        _briefText = NewStretchText("LevelBrief", canvasGo.transform, -70, 28, 18,
                                    new Color(0.60f, 0.68f, 0.80f), font);
        _briefText.text = "";

        // 中下：判分结果
        _verdictText = NewStretchText("Verdict", canvasGo.transform, -74, 44, 24,
                                      new Color(0.45f, 0.95f, 0.62f), font, true, 74);
        _verdictText.text = "";

        // 入场：HUD 各面板错峰滑入 + 淡入（AnimEnv.On 时才播放）
        _hudReveal = UiReveal.Attach(canvasGo);
        _hudReveal.Add(panel, new Vector2(-36f, 0f), 0.02f, 0.34f);
        _hudReveal.Add(termPanel, new Vector2(-36f, 0f), 0.12f, 0.36f);
        _hudReveal.Add(intPanel, new Vector2(36f, 0f), 0.10f, 0.36f);
        _hudReveal.Add((RectTransform)_titleText.transform.parent, new Vector2(0f, -18f), 0.00f, 0.34f);
        _hudReveal.Add((RectTransform)_briefText.transform.parent, new Vector2(0f, -18f), 0.06f, 0.34f);
        _hudReveal.Add(bar, new Vector2(0f, 24f), 0.18f, 0.36f);
        _hudReveal.Add(tut, new Vector2(-28f, 0f), 0.22f, 0.36f);
        _verdictRoot = _verdictText.transform.parent as RectTransform;
        if (_verdictRoot != null) _verdictBasePos = _verdictRoot.anchoredPosition;
    }

    /// <summary>通栏文本：左右各留 100，y 用"距顶部多少"表示（bottom=true 时改为距底部多少）</summary>
    static Text NewStretchText(string name, Transform parent, float y, float height, int fontSize,
                               Color color, Font font, bool bottom = false, float yAbs = 0)
    {
        var go = new GameObject(name);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0, bottom ? 0 : 1);
        rt.anchorMax = new Vector2(1, bottom ? 0 : 1);
        rt.pivot = new Vector2(0.5f, bottom ? 0 : 1);
        rt.anchoredPosition = new Vector2(0, bottom ? Mathf.Abs(yAbs) : y);
        rt.sizeDelta = new Vector2(-200, height);

        var tgo = new GameObject(name + "Text");
        var trt = tgo.AddComponent<RectTransform>();
        trt.SetParent(rt, false);
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        var t = tgo.AddComponent<Text>();
        t.font = font; t.fontSize = fontSize; t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static RectTransform NewRect(string name, Transform parent, Vector2 aMin, Vector2 aMax,
                                 Vector2 pos, Vector2 size, Vector2 pivot)
    {
        var go = new GameObject(name);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    static Text NewText(string name, RectTransform parent, Vector2 pos, Vector2 size, int fontSize,
                        Color color, Font font)
    {
        var go = new GameObject(name);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        var t = go.AddComponent<Text>();
        t.font = font; t.fontSize = fontSize; t.color = color;
        t.alignment = TextAnchor.UpperLeft;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static Text NewTextBottom(string name, RectTransform parent, Vector2 pos, Vector2 size, int fontSize,
                              Color color, Font font)
    {
        var go = new GameObject(name);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0.5f, 0); rt.anchorMax = new Vector2(0.5f, 0);
        rt.pivot = new Vector2(0.5f, 0);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        var t = go.AddComponent<Text>();
        t.font = font; t.fontSize = fontSize; t.color = color;
        t.alignment = TextAnchor.LowerCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static void AddCorner(GameObject go)
    {
        // 圆角 + 细描边 + 柔和投影，替掉原来的直角 Outline（见 UiSkin 注释）
        UiSkin.Skin(go, new Color(0.34f, 0.52f, 0.80f, 0.42f), 1.4f, true, 0.50f, 3f);
    }

    /// <summary>把剖面平面更新为「垂直于视线、过口袋中心」</summary>
    public void UpdateClip()
    {
        if (Protein == null || Cam == null || Controller == null) return;
        if (!ClipEnabled) { Protein.SetClip(false, Vector4.zero); return; }

        Vector3 pocket = Controller.LigandCenter;

        if (FocusRadius > 0.1f) Protein.SetFocus(true, pocket, FocusRadius);
        else Protein.SetFocus(false, pocket, 9999f);

        Vector3 n = (Cam.transform.position - pocket).normalized;   // 指向相机
        float d = -Vector3.Dot(n, pocket + n * ClipOffset);
        Protein.SetClip(true, new Vector4(n.x, n.y, n.z, d));
    }

    public static string HudDump = "";

    // ---- 自动对接（后台线程跑搜索，主线程做动画）----
    System.Threading.Thread _autoThread;
    volatile bool _autoDone;
    AutoDocker.Result _autoRes;
    bool _autoBusy;
    Text _barText, _verText;
    public GameApp App;


    // ------------------------------------------------------------------
    //  动画：入场波纹 + 镜头推进 + HUD 错峰滑入 + 抓取脉冲 + 判分弹跳/抖动
    //  全部走固定时长曲线，不依赖帧率；AnimTest 可以手动 Step 验证。
    // ------------------------------------------------------------------
    void StartIntro()
    {
        if (!AnimEnv.On)
        {
            Shader.SetGlobalFloat("_RevealOn", 0f);
            Shader.SetGlobalFloat("_RevealTime", 99f);
            if (_hudReveal != null) _hudReveal.SnapDone();
            return;
        }
        _animT = 0f;
        _revealT = 0f;
        _revealActive = true;
        Shader.SetGlobalFloat("_RevealOn", 1f);
        Shader.SetGlobalFloat("_RevealTime", 0f);
        if (Orbit != null) Orbit.PlayIntro(-42f, 16f, 1.32f, 1.3f);
        if (_hudReveal != null) _hudReveal.Play();
    }

    void Update()
    {
        StepAnimation(Time.deltaTime);
    }

    public void StepAnimation(float dt)
    {
        if (dt <= 0f) return;
        if (_hudReveal != null) _hudReveal.Step(dt);
        _animT += dt;

        if (_revealActive)
        {
            _revealT += dt;
            Shader.SetGlobalFloat("_RevealTime", _revealT);
            if (_revealT > 1.5f)
            {
                _revealActive = false;
                Shader.SetGlobalFloat("_RevealOn", 0f);
            }
        }
        if (Orbit != null) Orbit.StepIntro(dt);

        // 能量可视化（逐原子上色 / 火花 / 音效）必须每帧驱动。
        // EnergyView 自己不带 Update——它只是纯函数式的"读控制器、写渲染器"，
        // 由这里统一推进，避免和本类的动画步进各走一遍导致双倍速。
        if (Energy != null) Energy.Refresh(dt);

        // 抓取脉冲：按住配体时原子略微放大
        float holdTarget = (Controller != null && Controller.IsHolding) ? 1f : 0f;
        _holdPulse = Mathf.MoveTowards(_holdPulse, holdTarget, dt * 6f);

        // 判分反馈：达标弹一下，未达标抖一下
        float kick = 0f;
        if (_kickT > 0f)
        {
            _kickT = Mathf.Max(0f, _kickT - dt);
            float u = 1f - _kickT / JudgeKickDur;
            if (_kickGood) kick = Mathf.Sin(u * Mathf.PI) * 0.11f;
            else kick = Mathf.Sin(u * Mathf.PI * 5f) * 0.035f * (1f - u);
            if (_verdictRoot != null)
            {
                if (_kickGood) _verdictRoot.localScale = Vector3.one * (1f + Mathf.Sin(u * Mathf.PI) * 0.10f);
                else _verdictRoot.anchoredPosition = _verdictBasePos + new Vector2(Mathf.Sin(u * Mathf.PI * 12f) * 7f * (1f - u), 0f);
            }
            if (_kickT <= 0f && _verdictRoot != null)
            {
                _verdictRoot.localScale = Vector3.one;
                _verdictRoot.anchoredPosition = _verdictBasePos;
            }
        }

        if (Ligand != null)
        {
            float scale = 1f + 0.05f * _holdPulse + kick;
            if (!Mathf.Approximately(scale, _lastLigScale))
            {
                _lastLigScale = scale;
                Ligand.SetVisualScale(scale);
            }
        }

        // 幽灵构象淡入淡出
        if (Ghost != null)
        {
            float target = GhostOn ? 1f : 0f;
            if (!Mathf.Approximately(_ghostAlpha, target))
            {
                _ghostAlpha = Mathf.MoveTowards(_ghostAlpha, target, dt * 4.5f);
                Ghost.Fade = _ghostAlpha;
                if (_ghostAlpha <= 0.001f && !GhostOn) Ghost.Clear();
            }
        }

        // 口袋能量云轻微呼吸（只改点的视觉大小，不动位置和数据）
        if (FieldPoints != null) FieldPoints.SizeScale = 1f + 0.055f * Mathf.Sin(_animT * 1.7f);
    }

    void LateUpdate()
    {
        HandleKeys();
        if (_autoBusy && _autoDone)
        {
            _autoBusy = false;
            if (_autoRes != null) StartCoroutine(AnimateTo(_autoRes));
        }
        EncodeFrame();
        RestoreHintIfDue();
        RefreshHud();
        RefreshTutorial();
    }

    void HandleKeys()
    {
        if (Input.GetKeyDown(KeyCode.G)) ToggleGhost();
        if (Input.GetKeyDown(KeyCode.K)) StartAutoDock();
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Submit();
        if (Input.GetKeyDown(KeyCode.B)) { var gb = App != null ? App : GameApp.Get(); if (gb != null) gb.ShowSelect(); }
        if (Input.GetKeyDown(KeyCode.H)) ToggleInteractions();
    }

    /// <summary>H：开关关键接触（氢键光点 + 右上角数字）。不改变打分。</summary>
    public void ToggleInteractions() { SetInteractions(!InteractionsOn); }

    public void SetInteractions(bool on)
    {
        InteractionsOn = on;
        if (Interactions != null) Interactions.Enabled = on;
        RefreshInteractions();
        RefreshHud();
    }

    /// <summary>
    /// 按当前位姿重算氢键 / 疏水 / 冲突，并把最强氢键写进 InteractionDots。
    /// 每帧 EncodeFrame 与 RefreshHud 都会调（测试里手动 RefreshHud 也能直接看到新数字）。
    /// </summary>
    public void RefreshInteractions()
    {
        if (Interactions == null || Controller == null || ProteinMol == null) return;
        Interactions.Enabled = InteractionsOn;
        Interactions.Refresh(Controller.CurrentPositions, Controller.LigandTypes3, ProteinMol.Atoms,
                             Controller.AtomContrib,
                             Energy != null ? Energy.ClashThreshold : 1f,
                             LigandAtomScale * 1.15f, ProteinAtomScale);
        if (InteractionDots == null) return;
        if (Interactions.Dots.Count > 0)
            InteractionDots.SetData(Interactions.Dots, Interactions.DotSizes, Interactions.DotColors);
        else
            InteractionDots.Clear();
    }


    /// <summary>按 A：把配体交给蒙特卡洛搜索。搜索在后台线程跑，不卡帧。</summary>
    public void StartAutoDock()
    {
        if (_autoBusy || Controller == null) return;
        _autoBusy = true;
        _autoDone = false;
        _autoRes = null;

        // 先把要读的数组在主线程上取好（线程里只做纯数学）
        var grid = Controller.Grid;
        var rest = Controller.CrystalPositions;
        var typ = Controller.LigandTypes3;
        SetHint("算法试摆中 —— 蒙特卡洛搜索口袋（它不保证找到正确答案）…", 120f);

        _autoThread = new System.Threading.Thread(() =>
        {
            _autoRes = AutoDocker.Dock(grid, rest, typ, seed: 202, restarts: 4, steps: 3000, halfBox: 6f, startBox: 5f);
            _autoDone = true;
        });
        _autoThread.IsBackground = true;
        _autoThread.Start();
    }

    IEnumerator AnimateTo(AutoDocker.Result r)
    {
        Vector3 o0 = Controller.TranslationOffset;
        Quaternion q0 = Controller.LigandRotation;
        float t = 0f, dur = 0.7f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
            Controller.SetPose(Vector3.Lerp(o0, r.Offset, k), Quaternion.Slerp(q0, r.Rot, k));
            yield return null;
        }
        Controller.SetPose(r.Offset, r.Rot);
        SetHint(string.Format("算法给出：得分 {0:F1}，与晶体位姿偏差 {1:F1} Å（{2} 次评估 / {3:F1} 秒）——算法也会错，这正是要人来判断的地方",
                              r.Score, r.Rmsd, r.Evals, r.Seconds), 8f);
    }

    string _hintDefault = "";
    float _hintUntil = 0f;

    /// <summary>临时提示：hold 秒后自动还原成常驻的按键提示（0 = 一直保留）</summary>
    public void SetHint(string s, float hold = 0f)
    {
        if (_barText == null) _barText = FindBarText();
        if (_barText != null) _barText.text = s;
        _hintUntil = hold > 0f ? Time.time + hold : 0f;
    }

    /// <summary>常驻按键提示（进关时记下来，临时提示过期后还原）</summary>
    /// <summary>测试用：强制立刻做一次"提示过期还原"</summary>
    public string DefaultHint { get { return _hintDefault; } }

    public void CaptureDefaultHint()
    {
        if (_barText == null) _barText = FindBarText();
        if (_barText != null) _hintDefault = _barText.text;
    }

    void RestoreHintIfDue()
    {
        if (_hintUntil <= 0f) return;             // 0 = 没有临时提示（或永久提示）
        if (Time.time < _hintUntil) return;
        RestoreDefaultHint();
        _hintUntil = 0f;
    }

    void RestoreDefaultHint()
    {
        if (_barText == null) _barText = FindBarText();
        if (_barText != null && _hintDefault.Length > 0) _barText.text = _hintDefault;
    }

    /// <summary>测试用：把临时提示按"已到期"处理</summary>
    public void ExpireHintNow()
    {
        if (_hintUntil <= 0f) return;
        RestoreDefaultHint();
        _hintUntil = 0f;
    }

    /// <summary>当前底部提示（测试/自检用）</summary>
    public string HintText()
    {
        if (_barText == null) _barText = FindBarText();
        return _barText != null ? _barText.text : "";
    }

    Text FindBarText()
    {
        var texts = GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
            if (texts[i].name == "BarText") return texts[i];
        return null;
    }

    public void ApplyLevel(DockingLevel lv)
    {
        Level = lv;
        if (lv == null) return;
        if (_titleText != null)
        {
            _titleText.text = lv.Title + "    ·    " + lv.Difficulty;
            _titleText.color = Color.Lerp(lv.Accent, Color.white, 0.25f);
        }
        if (_briefText != null) _briefText.text = lv.Briefing;
    }

    /// <summary>三步引导：完成一步亮一步，三关之外不显示</summary>
    public void RefreshTutorial()
    {
        if (!Tutorial || _tutTexts == null || Controller == null) return;
        bool[] done = {
            Orbit != null && Mathf.Abs(Orbit.AccumulatedYaw - _tutYaw0) > 25f,
            Controller.Rmsd > 2.0f,
            JudgedOnce
        };
        while (_tutStep < 3 && done[_tutStep]) _tutStep++;

        for (int i = 0; i < 3; i++)
        {
            if (_tutTexts[i] == null) continue;
            bool ok = done[i] || i < _tutStep;
            _tutTexts[i].color = ok ? new Color(0.50f, 0.95f, 0.65f)
                              : i == _tutStep ? new Color(0.95f, 0.97f, 1f)
                                              : new Color(0.42f, 0.47f, 0.56f);
            string mark = ok ? "  ✓" : (i == _tutStep ? "  ▸" : "");
            int cut = _tutTexts[i].text.IndexOf("  ✓");
            string baseText = cut >= 0 ? _tutTexts[i].text.Substring(0, cut) : _tutTexts[i].text;
            int cut2 = baseText.IndexOf("  ▸");
            if (cut2 >= 0) baseText = baseText.Substring(0, cut2);
            _tutTexts[i].text = baseText + mark;
        }
    }

    public void SetFieldVisible(bool on) { if (Field != null) Field.SetVisible(on); }

    public void ToggleGhost()
    {
        GhostOn = !GhostOn;
        if (Ghost == null) return;
        if (GhostOn)
        {
            var pos = Controller.CrystalPositions;
            var col = new System.Collections.Generic.List<Color>(pos.Length);
            var size = new System.Collections.Generic.List<float>(pos.Length);
            for (int i = 0; i < pos.Length; i++)
            {
                col.Add(new Color(0.35f, 0.78f, 1.00f));
                size.Add(0.30f);
            }
            Ghost.SetData(new System.Collections.Generic.List<Vector3>(pos), size, col);
            if (AnimEnv.On) { _ghostAlpha = 0f; Ghost.Fade = 0f; }
            else { _ghostAlpha = 1f; Ghost.Fade = 1f; }
        }
        else
        {
            if (AnimEnv.On) { /* 淡出由 StepAnimation 处理，结束后再 Clear */ }
            else { _ghostAlpha = 0f; Ghost.Fade = 0f; Ghost.Clear(); }
        }

        if (_verdictText != null)
            _verdictText.text = GhostOn ? "晶体构象对比：蓝 = 实验测得的正确位置" : "";
    }

    /// <summary>
    /// 方向性反馈：把"差多少、往哪挪"翻译成人话。
    /// 教学用途——只给总分的话，玩家知道错了却不知道错在哪。
    /// </summary>
    public string FeedbackLine()
    {
        if (Controller == null || !Controller.HasCrystal) return "";

        Vector3 d = Controller.TranslationOffset;
        float shift = d.magnitude;

        var s = new System.Text.StringBuilder();
        if (shift > 0.6f)
        {
            Transform view = Cam != null ? Cam.transform : transform;
            float r = Vector3.Dot(d, view.right);
            float u = Vector3.Dot(d, view.up);
            float f = Vector3.Dot(d, view.forward);
            if (Mathf.Abs(r) > 0.6f) s.Append(r > 0 ? "偏右 " : "偏左 ").Append(Mathf.Abs(r).ToString("F1")).Append(" Å  ");
            if (Mathf.Abs(u) > 0.6f) s.Append(u > 0 ? "偏上 " : "偏下 ").Append(Mathf.Abs(u).ToString("F1")).Append(" Å  ");
            if (Mathf.Abs(f) > 0.6f) s.Append(f > 0 ? "偏深（离你远）" : "偏浅（离你近）").Append(Mathf.Abs(f).ToString("F1")).Append(" Å  ");
        }
        else s.Append("位置基本对齐  ");

        float rot = Quaternion.Angle(Controller.LigandRotation, Quaternion.identity);
        s.Append("朝向差 ").Append(rot.ToString("F0")).Append("°");

        // 最大拖累项：谁把分数拉上去了就说谁
        if (Controller.Terms != null)
        {
            string[] names = { "高斯接触", "远距高斯", "空间排斥", "疏水", "氢键" };
            int worst = 2;   // 排斥默认
            for (int i = 0; i < 5; i++) if (Controller.Terms[i] > Controller.Terms[worst]) worst = i;
            if (Controller.Terms[worst] > 5.0f)
                s.Append("；当前最大拖累是").Append(names[worst]).Append(" +").Append(Controller.Terms[worst].ToString("F1"));
        }
        return s.ToString();
    }

    /// <summary>提交当前构象，给出人话评价（RMSD 是硬指标，分数只作参考）</summary>
    public void Submit()
    {
        if (_verdictText == null) return;
        float rmsd = Controller.Rmsd;
        float s = Controller.CurrentScore;

        string grade, tail;
        if (rmsd < 1.0f)      { grade = "优秀"; tail = "和晶体结构几乎重合"; }
        else if (rmsd < 2.0f) { grade = "成功"; tail = "2 Å 以内，就是合格的对接结果"; }
        else if (rmsd < 3.5f) { grade = "接近"; tail = "大方向对了，局部还差一点"; }
        else if (rmsd < 6.0f) { grade = "偏了"; tail = "还在口袋里，但朝向不对"; }
        else                  { grade = "没进"; tail = "配体整个跑到口袋外面去了"; }

        float par = Level != null ? Level.Par : 2.0f;
        string mark = rmsd <= par ? "达标" : "未达标（优秀线 " + par.ToString("F1") + " Å）";
        _verdictText.text = "RMSD " + rmsd.ToString("F2") + " Å   ·   " + s.ToString("F1")
                          + " 分   ·   " + grade + " / " + mark + " —— " + tail;
        _verdictText.color = rmsd < 2.0f ? new Color(0.45f, 0.95f, 0.62f)
                           : rmsd < 3.5f ? new Color(1f, 0.82f, 0.42f)
                           : new Color(1f, 0.55f, 0.45f);
        if (Energy != null && Energy.Audio != null) Energy.Audio.Ding(rmsd < 2f ? 6f : 1f);

        if (AnimEnv.On && _verdictRoot != null)
        {
            _kickT = JudgeKickDur;
            _kickGood = rmsd <= par;
            _verdictRoot.localScale = Vector3.one;
            _verdictRoot.anchoredPosition = _verdictBasePos;
        }

        if (rmsd > par) SetHint("提示：" + FeedbackLine(), 8f);

        JudgedOnce = true;
        if (Judged != null) Judged(this);
    }

    /// <summary>
    /// 每帧重编渲染命令：所有实例化批次都从这里进相机。
    /// batchmode 下没有玩家循环，测试脚本要手动调一次再 Cam.Render()。
    /// </summary>
    public void EncodeFrame()
    {
        if (_cb == null || Protein == null || Ligand == null) return;
        RefreshInteractions();
        _cb.Clear();
        Protein.AppendTo(_cb);
        Ligand.AppendTo(_cb);
        if (Sparks != null) Sparks.AppendTo(_cb);
        if (FieldPoints != null) FieldPoints.AppendTo(_cb);
        if ((GhostOn || _ghostAlpha > 0.001f) && Ghost != null) Ghost.AppendTo(_cb);
        if (InteractionDots != null) InteractionDots.AppendTo(_cb);
    }

    /// <summary>
    /// 立即模式出图：batchmode 里 CommandBuffer 挂相机上常常一个像素都不画
    /// （实测连 Unlit/Color 的对照球都是 0 像素），所以截图走 Graphics.DrawMeshInstanced。
    /// </summary>
    public void DrawNow()
    {
        if (Protein == null || Ligand == null) return;
        RefreshInteractions();
        Protein.DrawNow(Cam);
        Ligand.DrawNow(Cam);
        if (Sparks != null) Sparks.DrawNow(Cam);
        if (FieldPoints != null) FieldPoints.DrawNow(Cam);
        if ((GhostOn || _ghostAlpha > 0.001f) && Ghost != null) Ghost.DrawNow(Cam);
        if (InteractionDots != null) InteractionDots.DrawNow(Cam);
    }

    /// <summary>batchmode 下没有玩家循环，必须外部手动调一次</summary>
    public void RefreshHud()
    {
        if (Controller == null || _scoreText == null) return;
        UpdateClip();
        RefreshInteractions();
        _scoreText.text = Controller.CurrentScore.ToString("F2") + "  kcal/mol";
        _scoreText.color = ScoreColor(Controller.CurrentScore);
        string best = Controller.BestScore > 1e20f ? "—" : Controller.BestScore.ToString("F2");
        string clash = Energy != null && Energy.ClashCount > 0
            ? "   CLASH " + Energy.ClashCount
            : "";
        _bestText.text = "BEST  " + best + clash;
        _bestText.color = Energy != null && Energy.ClashCount > 0
            ? new Color(1f, 0.55f, 0.35f)
            : new Color(0.72f, 0.80f, 0.92f);
        _rmsdText.text = Controller.HasCrystal
            ? "RMSD  " + Controller.Rmsd.ToString("F2") + " Å"
            : "RMSD  n/a";
        _rmsdText.color = Controller.HasCrystal && Controller.Rmsd < 2f
            ? new Color(0.42f, 0.90f, 0.55f)
            : new Color(0.58f, 0.72f, 0.94f);

        if (_termTexts != null)
        {
            string[] names = { "高斯接触", "远距高斯", "空间排斥", "疏水", "氢键" };
            for (int i = 0; i < 5; i++)
            {
                float v = Controller.Terms[i];
                _termTexts[i].text = names[i] + "   " + v.ToString("F2");
                _termTexts[i].color = v < -0.005f ? new Color(0.55f, 0.90f, 0.70f)
                                   : v > 0.005f ? new Color(1f, 0.62f, 0.45f)
                                                : new Color(0.62f, 0.68f, 0.78f);
            }
        }

        if (_interactCountText != null && Interactions != null)
        {
            if (!InteractionsOn)
            {
                _interactCountText.text = "已关闭 · 按 H 显示";
                _interactCountText.color = new Color(0.50f, 0.56f, 0.66f);
                InteractionSummary = _interactCountText.text;
                InteractionResidues = "";
                if (_interactResTexts != null)
                    for (int i = 0; i < _interactResTexts.Length; i++) _interactResTexts[i].text = "";
            }
            else
            {
                _interactCountText.text = "氢键 " + Interactions.Hbonds.Count
                                        + " · 疏水 " + Interactions.HydrophobicCount
                                        + " · 冲突 " + Interactions.ClashCount;
                _interactCountText.color = Interactions.ClashCount > 0
                    ? new Color(1f, 0.65f, 0.45f) : new Color(0.82f, 0.92f, 1f);
                InteractionSummary = _interactCountText.text;
                string res = "";
                if (_interactResTexts != null)
                {
                    for (int i = 0; i < _interactResTexts.Length; i++)
                    {
                        if (i < Interactions.TopResidues.Count)
                        {
                            var rc = Interactions.TopResidues[i];
                            _interactResTexts[i].text = rc.Residue + "   " + rc.Energy.ToString("F2");
                        }
                        else if (i == 0 && Interactions.TopResidues.Count == 0)
                            _interactResTexts[i].text = "无氢键";
                        else
                            _interactResTexts[i].text = "";
                        res += (i == 0 ? "" : " | ") + _interactResTexts[i].text;
                    }
                }
                InteractionResidues = res;
            }
        }

        HudDump = _scoreText.text + " | " + _bestText.text + " | " + _rmsdText.text
                  + " | terms " + Controller.Terms[0].ToString("F2") + " " + Controller.Terms[1].ToString("F2")
                  + " " + Controller.Terms[2].ToString("F2") + " " + Controller.Terms[3].ToString("F2")
                  + " " + Controller.Terms[4].ToString("F2")
                  + " | " + (InteractionSummary ?? "");
    }

    /// <summary>分数越低越好：好=绿，一般=蓝，差=橙红</summary>
    public static Color ScoreColor(float s)
    {
        if (s <= -9f) return new Color(0.40f, 0.92f, 0.56f);
        if (s <= -6f) return new Color(0.62f, 0.85f, 0.98f);
        if (s <= -3f) return new Color(0.96f, 0.80f, 0.38f);
        return new Color(0.97f, 0.45f, 0.40f);
    }
}

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// ============================================================================
//  尺度之旅：从 1.7 m 的人体，一路放大到 ATP 口袋里的 2 nm，最后交给 EGFR 关。
//
//  这是一个"自己的场景"：自己的相机 / 灯 / Canvas，全部由本组件拥有并在
//  Teardown 里销毁。GameApp 只负责入口与把热键让出来。
//  状态机型：_stage 0..4 → 答题（错→重试，对→等继续）→ 5 对接引导 → StartLevel(1)。
// ============================================================================
public class ScaleJourney : MonoBehaviour
{
    public static ScaleJourney I { get; private set; }
    public static bool Active { get { return I != null; } }
    /// <summary>测试用：强制跳过 Resources/Scale 的真模型，走 primitive 兜底。</summary>
    public static bool DisableModelResources;

    public GameApp App { get; set; }

    public const int StageCount = 6;
    /// <summary>0..4 是答题站；第 5 站（对接）只给引导语和按钮。</summary>
    public const int QuestionStageCount = 5;

    // ---------------- 文案（来源：docs/scale-journey-science.md，2026-12-24 定稿） ----------------
    static readonly string[] Titles =
    {
        "人体 · 找肺", "肺 · 癌变起点", "细胞 · 生长信号", "膜上 EGFR", "ATP 口袋", "对接 · 1M17"
    };

    static readonly string[] Scales =
    {
        "~1.7 m", "~10 cm", "~10 μm", "~100 nm", "~2 nm", "Å"
    };

    static readonly string[] Questions =
    {
        "这种药要治肺里的肿瘤——先找到器官？",
        "肺里发生癌变的主要是哪种细胞？",
        "细胞膜上哪个蛋白过度活跃，不断发出生长信号？",
        "EGFR 的哪一段负责把 ATP 的磷酸基团转给底物？",
        "erlotinib 结合在哪里？"
    };

    static readonly string[][] Options =
    {
        new[] { "心脏", "肺", "肝脏", "肾脏" },
        new[] { "上皮细胞", "红细胞", "神经元", "平滑肌细胞" },
        new[] { "EGFR", "血红蛋白", "胃蛋白酶" },
        new[] { "胞外配体结合区", "跨膜螺旋", "胞内酪氨酸激酶区" },
        new[] { "ATP 口袋·铰链区", "DNA 双螺旋", "脂双层表面" }
    };

    // 正确答案的零基下标（题面 1–4 选择）
    static readonly int[] Answers = { 1, 0, 0, 2, 0 };

    static readonly string[] WrongFeedback =
    {
        "错：目标在肺，不是心／肝／肾。",
        "错：肺腺癌起源于肺上皮细胞。",
        "错：是 EGFR——跨膜的酪氨酸激酶受体。",
        "错：胞内酪氨酸激酶区才负责磷酸化。",
        "错：它结合 ATP 口袋铰链区（Met769）。"
    };

    static readonly string[] GoodFeedback =
    {
        "对！肺在胸腔，是气体交换器官。",
        "对！肺腺癌起源于肺上皮细胞。",
        "对！EGFR 在膜上，把信号传进细胞。",
        "对！激酶区把 ATP 的磷酸基团转给底物。",
        "对！它占据 ATP 口袋铰链区（Met769）。"
    };

    const string DockGuide = "把 erlotinib 摆进 ATP 口袋。";
    const string DockButton = "进入 EGFR 关";
    const string ScopeLine = "器官：真实解剖数据 · 细胞/膜：示意 · 分子：PDB 1M17 + erlotinib";
    const string SchematicTag = "示意";
    const string MoleculeNote = "1M17 = 野生型 kinase domain（671–998），不是全长、不是突变体";

    // 相机每阶段的位置（沿 -z 看 +z）与模型根的偏移：让 3D 落在右面板左侧。
    static readonly Vector3[] CameraPos =
    {
        new Vector3(0f, 0f, -4.20f),
        new Vector3(0f, 0f, -3.30f),
        new Vector3(0f, 0f, -3.30f),
        new Vector3(0f, 0f, -3.40f),
        new Vector3(0f, 0f, -3.80f),
        new Vector3(0f, 0f, -3.80f)
    };

    static readonly Vector3[] RootPos =
    {
        new Vector3(-0.62f, -0.24f, 0f),
        new Vector3(-0.62f, -0.20f, 0f),
        new Vector3(-0.62f, -0.24f, 0f),
        new Vector3(-0.62f, -0.20f, 0f),
        new Vector3(-0.62f, -0.24f, 0f),
        new Vector3(-0.62f, -0.24f, 0f)
    };

    // ---------------- 公共只读状态（测试 / 截图用） ----------------
    public int StageIndex { get { return _stage; } }
    public bool AwaitingContinue { get { return _awaitingContinue; } }
    public bool Transitioning { get { return _transiting; } }
    public Camera Cam { get { return _cam; } }
    public Canvas Canvas { get { return _canvas; } }
    public string TitleText { get { return _titleText != null ? _titleText.text : ""; } }
    public string RulerText { get { return _rulerText != null ? _rulerText.text : ""; } }
    public string QuestionText { get { return _questionText != null ? _questionText.text : ""; } }
    public string FeedbackText { get { return _feedbackText != null ? _feedbackText.text : ""; } }
    public string TagText { get { return _tagText != null ? _tagText.text : ""; } }
    public string QuestionLabelText { get { return _questionLabelText != null ? _questionLabelText.text : ""; } }
    public string ScopeText { get { return _scopeText != null ? _scopeText.text : ""; } }
    public string SchematicText { get { return _schematicText != null ? _schematicText.text : ""; } }
    public bool SchematicVisible { get { return _schematicText != null && _schematicText.gameObject.activeSelf; } }
    public string MoleculeNoteText { get { return _moleculeNote != null && _moleculeNote.gameObject.activeSelf ? _moleculeNote.text : ""; } }
    public Button EnterButton { get { return _enterButton; } }
    public string EnterButtonText { get { return _enterButtonText != null ? _enterButtonText.text : ""; } }
    public int OptionCount { get { return _optionCount; } }
    public string OptionText(int i) { return (i >= 0 && i < _optionTexts.Length && _optionTexts[i] != null) ? _optionTexts[i].text : ""; }
    public Button OptionButton(int i) { return (i >= 0 && i < _optionButtons.Length) ? _optionButtons[i] : null; }
    public GameObject StageRoot(int i) { return (i >= 0 && i < StageCount) ? _stageRoots[i] : null; }

    // ---------------- 内部状态 ----------------
    int _stage = -1;
    bool _awaitingContinue;
    bool _transiting;
    float _transT, _transDur = 1.5f;
    Vector3 _transFrom, _transTo;
    float _transFromFov = 36f, _transToFov = 36f;
    float _fadeAlpha;

    readonly List<GameObject> _owned = new List<GameObject>();
    readonly List<Material> _mats = new List<Material>();
    readonly GameObject[] _stageRoots = new GameObject[StageCount];

    Camera _cam;
    Canvas _canvas;
    Text _tagText, _rulerText, _titleText, _questionText, _feedbackText, _hintText, _topRightText;
    Text _questionLabelText, _scopeText, _schematicText, _moleculeNote, _enterButtonText;
    Button _enterButton;
    readonly Text[] _optionTexts = new Text[4];
    readonly Button[] _optionButtons = new Button[4];
    Image _fadeImg;
    int _optionCount;
    bool _tornDown;

    Material _solidMat;     // 不透明亮色：占位 3D
    Material _alphaMat;     // 半透明（细胞膜外壳等）

    static readonly Color ColBright = new Color(0.84f, 0.92f, 1f);
    static readonly Color ColDim = new Color(0.44f, 0.55f, 0.70f);
    static readonly Color ColAccent = new Color(1f, 0.82f, 0.40f);
    static readonly Color ColFeedbackIdle = new Color(0.52f, 0.66f, 0.86f);
    static readonly Color ColFeedbackWrong = new Color(1f, 0.60f, 0.45f);
    static readonly Color ColFeedbackGood = new Color(0.55f, 1f, 0.72f);

    // ========================================================================
    //  生命周期
    // ========================================================================

    GameObject Own(GameObject go)
    {
        if (go != null) _owned.Add(go);
        return go;
    }

    public void Begin(GameApp app)
    {
        App = app;
        I = this;
        BuildCamera();
        BuildUi();
        BuildStages();
        GoToStage(0, true, true);

        if (VrRig.XrPresent && _cam != null) VrRig.Attach(_cam);
        if (VrRig.WorldUiEnabled && _canvas != null) VrRig.AttachCanvas(_canvas, 1200f, 675f, 0.0013f);
    }

    void OnDestroy()
    {
        if (I == this) I = null;
        TeardownOwned();
    }

    void TeardownOwned()
    {
        if (_tornDown) return;
        _tornDown = true;
        // 先关再拆：同帧还要接着 ShowSelect/StartLevel，旧相机多活一秒就会抢 Camera.main。
        for (int i = 0; i < _owned.Count; i++)
            if (_owned[i] != null) _owned[i].SetActive(false);
        for (int i = 0; i < _owned.Count; i++)
        {
            var go = _owned[i];
            if (go == null) continue;
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }
        _owned.Clear();
        for (int i = 0; i < _mats.Count; i++)
        {
            var m = _mats[i];
            if (m == null) continue;
            if (Application.isPlaying) Destroy(m); else DestroyImmediate(m);
        }
        _mats.Clear();
        for (int i = 0; i < _stageRoots.Length; i++) _stageRoots[i] = null;
        _cam = null;
        _canvas = null;
    }

    /// <summary>GameApp.ShowSelect / StartLevel 开头调用：无论怎么离开，先把这里清干净。</summary>
    public static void ForceClose()
    {
        var sj = I;
        if (sj == null) return;
        I = null;
        sj.TeardownOwned();
        if (sj != null)
        {
            if (Application.isPlaying) Destroy(sj.gameObject);
            else DestroyImmediate(sj.gameObject);
        }
    }

    void CloseInternal()
    {
        if (I == this) I = null;
        TeardownOwned();
        if (this != null)
        {
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }
    }

    /// <summary>ESC：回选关（GameApp 负责把选关 UI 重新打开）。</summary>
    public void BackToSelect()
    {
        var app = App;
        CloseInternal();
        if (app != null) app.ShowSelect();
    }

    void FinishToEgfr()
    {
        var app = App;
        CloseInternal();
        if (app != null) app.StartLevel(1);   // 现有 EGFR 关 = 1M17
    }

    // ========================================================================
    //  输入
    // ========================================================================

    void Update()
    {
        if (I != this) return;
        StepTransition(Time.deltaTime);
    }

    /// <summary>由 GameApp.Update 在 ScaleJourney.Active 时调用（它不能走自己的热键）。</summary>
    public void TickInput()
    {
        if (GameApp.KeyDown(KeyCode.Escape)) { BackToSelect(); return; }
        if (_transiting) return;                 // 转场中吃掉输入，避免连按跳过阶段

        // 第 5 站「对接」不是题：没有选项/对错，只有引导语和进入 EGFR 关的按钮。
        if (_stage >= QuestionStageCount)
        {
            if (GameApp.KeyDown(KeyCode.Return) || GameApp.KeyDown(KeyCode.KeypadEnter)
                || GameApp.KeyDown(KeyCode.Space)) EnterDocking();
            return;
        }

        if (_awaitingContinue)
        {
            if (GameApp.KeyDown(KeyCode.Return) || GameApp.KeyDown(KeyCode.KeypadEnter)
                || GameApp.KeyDown(KeyCode.Space)) Continue();
            return;
        }

        for (int i = 0; i < _optionCount && i < 4; i++)
        {
            KeyCode alpha = i == 0 ? KeyCode.Alpha1 : i == 1 ? KeyCode.Alpha2
                          : i == 2 ? KeyCode.Alpha3 : KeyCode.Alpha4;
            KeyCode pad = i == 0 ? KeyCode.Keypad1 : i == 1 ? KeyCode.Keypad2
                        : i == 2 ? KeyCode.Keypad3 : KeyCode.Keypad4;
            if (GameApp.KeyDown(alpha) || GameApp.KeyDown(pad)) { Answer(i); break; }
        }
    }

    /// <summary>答一题。错：不前进并给反馈；对：进入"等继续"。</summary>
    public bool Answer(int option)
    {
        if (_transiting || _awaitingContinue || option < 0 || option >= _optionCount) return false;
        if (_stage < 0 || _stage >= QuestionStageCount) return false;

        if (option != Answers[_stage])
        {
            if (_feedbackText != null)
            {
                _feedbackText.text = WrongFeedback[_stage];
                _feedbackText.color = ColFeedbackWrong;
            }
            if (_hintText != null) _hintText.text = "按数字键 1–4 换个选项再试";
            if (_optionTexts[option] != null) _optionTexts[option].color = new Color(1f, 0.62f, 0.5f);
            return false;
        }

        _awaitingContinue = true;
        if (_feedbackText != null)
        {
            _feedbackText.text = GoodFeedback[_stage];
            _feedbackText.color = ColFeedbackGood;
        }
        if (_hintText != null) _hintText.text = "按 Enter / 空格继续";
        if (_optionTexts[option] != null) _optionTexts[option].color = ColFeedbackGood;
        return true;
    }

    /// <summary>答对后的"继续"。第 4 站答对继续后会到第 5 站「对接」；再到按钮交棒。</summary>
    public bool Continue()
    {
        if (!_awaitingContinue || _transiting) return false;
        if (_stage < 0 || _stage >= QuestionStageCount) return false;
        _awaitingContinue = false;
        GoToStage(_stage + 1, false, false);
        return true;
    }

    /// <summary>第 5 站：交给现有 EGFR 关（1M17）。只在已经走到对接站且不在转场时生效。</summary>
    public bool EnterDocking()
    {
        if (_transiting || _stage != StageCount - 1) return false;
        FinishToEgfr();
        return true;
    }

    // ========================================================================
    //  阶段切换 / 转场
    // ========================================================================

    void GoToStage(int index, bool instant, bool initial)
    {
        if (index < 0 || index >= StageCount) return;
        if (_stage >= 0 && _stage < StageCount && _stage != index) _stageRoots[_stage].SetActive(false);

        _stage = index;
        _awaitingContinue = false;
        _transiting = false;
        _fadeAlpha = 0f;

        var root = _stageRoots[index];
        if (root != null)
        {
            root.transform.localPosition = RootPos[index];
            root.transform.localScale = Vector3.one;
            root.SetActive(true);
        }

        RefreshStageUi(index);

        if (instant || !AnimEnv.On)
        {
            // batchmode / AnimEnv.On=false：必须瞬时到位
            SnapToStage(index);
            ApplyFade();
            return;
        }

        _transFrom = initial ? new Vector3(0f, 0f, CameraPos[index].z * 1.35f) : _cam.transform.position;
        _transTo = CameraPos[index];
        _transFromFov = initial ? 30f : _cam.fieldOfView;
        _transToFov = 36f;
        _transT = 0f;
        _transDur = 1.5f;
        _transiting = true;
        _fadeAlpha = 0.90f;
        if (root != null) root.transform.localScale = Vector3.one * 0.92f;
        if (_fadeImg != null) _fadeImg.gameObject.SetActive(true);
        ApplyFade();
    }

    void SnapToStage(int index)
    {
        _transiting = false;
        if (_cam != null)
        {
            _cam.transform.position = CameraPos[index];
            _cam.fieldOfView = 36f;
        }
        if (_stageRoots[index] != null) _stageRoots[index].transform.localScale = Vector3.one;
        _fadeAlpha = 0f;
    }

    /// <summary>1.2–2s 的"相机推近 + 淡入"。batchmode 不会走这里（GoToStage 直接 SnapToStage）。</summary>
    public void StepTransition(float dt)
    {
        if (!_transiting) return;
        _transT += dt;
        float t = Mathf.Clamp01(_transT / _transDur);
        float e = AnimEase.OutCubic(t);
        float f = AnimEase.Smooth(t);

        if (_cam != null)
        {
            _cam.transform.position = Vector3.LerpUnclamped(_transFrom, _transTo, e);
            _cam.fieldOfView = Mathf.LerpUnclamped(_transFromFov, _transToFov, e);
        }
        var root = _stageRoots[_stage];
        if (root != null) root.transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.92f, 1f, e);

        _fadeAlpha = Mathf.LerpUnclamped(0.90f, 0f, f);
        ApplyFade();

        if (t >= 1f)
        {
            _transiting = false;
            if (_cam != null)
            {
                _cam.transform.position = _transTo;
                _cam.fieldOfView = _transToFov;
            }
            if (root != null) root.transform.localScale = Vector3.one;
            _fadeAlpha = 0f;
            ApplyFade();
        }
    }

    void ApplyFade()
    {
        if (_fadeImg == null) return;
        var c = _fadeImg.color;
        c.a = _fadeAlpha;
        _fadeImg.color = c;
        bool show = _fadeAlpha > 0.001f;
        if (_fadeImg.gameObject.activeSelf != show) _fadeImg.gameObject.SetActive(show);
    }

    // ========================================================================
    //  UI
    // ========================================================================

    static Vector2 TL = new Vector2(0f, 1f);
    static Vector2 TR = new Vector2(1f, 1f);

    Text MakeText(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size,
                  int fontSize, Color color, TextAnchor align = TextAnchor.UpperLeft)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var t = go.AddComponent<Text>();
        t.font = UiFont.Get();
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.text = "";
        return t;
    }

    Text MakeStretchText(string name, Transform parent, float left, float right, float top, float bottom,
                         int fontSize, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);

        var t = go.AddComponent<Text>();
        t.font = UiFont.Get();
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.text = "";
        return t;
    }

    void BuildUi()
    {
        var canvasGo = new GameObject("ScaleCanvas", typeof(RectTransform));
        Own(canvasGo);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 100;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        // 这套版式以 1280 宽为基准：按宽度适配。batchmode 屏幕只有 640×480，
        // 若用 0.5 的 match，画布会变成 1108×831，右缘的 1096 框会出界。
        scaler.matchWidthOrHeight = 0f;
        canvasGo.AddComponent<GraphicRaycaster>();
        var root = canvasGo.transform;

        UiSkin.Vignette(root, 0.42f);    // 第一层：四角压暗

        _tagText = MakeText("ScaleTag", root, TL, new Vector2(92f, -26f), new Vector2(620f, 24f),
                            15, ColDim, TextAnchor.MiddleLeft);

        _topRightText = MakeText("ScaleEscHint", root, TR, new Vector2(-92f, -26f), new Vector2(320f, 24f),
                                 15, ColDim, TextAnchor.MiddleRight);
        _topRightText.text = "ESC 返回选关";

        // 常驻口径：这一行必须在每一站都能看到。
        _scopeText = MakeText("ScaleScope", root, new Vector2(0.5f, 1f), new Vector2(0f, -26f),
                              new Vector2(620f, 24f), 13, ColDim, TextAnchor.MiddleCenter);
        _scopeText.text = ScopeLine;

        _rulerText = MakeText("ScaleRuler", root, TL, new Vector2(92f, -58f), new Vector2(1096f, 40f),
                              22, ColBright, TextAnchor.MiddleCenter);
        _rulerText.supportRichText = true;

        _titleText = MakeText("ScaleTitle", root, TL, new Vector2(92f, -110f), new Vector2(600f, 78f),
                              54, ColBright, TextAnchor.UpperLeft);
        _titleText.fontStyle = FontStyle.Bold;

        // 标题下的小横线（装饰，不可见就罢了）
        var line = new GameObject("ScaleTitleRule", typeof(RectTransform));
        Own(line);
        var lrt = (RectTransform)line.transform;
        lrt.SetParent(root, false);
        lrt.anchorMin = lrt.anchorMax = TL; lrt.pivot = TL;
        lrt.anchoredPosition = new Vector2(92f, -196f);
        lrt.sizeDelta = new Vector2(66f, 4f);
        var limg = line.AddComponent<Image>();
        limg.color = new Color(1f, 0.82f, 0.40f, 0.85f);
        limg.raycastTarget = false;

        // 示意角标：只在 2（细胞）/ 3（膜上 EGFR）显示。
        _schematicText = MakeText("ScaleSchematic", root, TL, new Vector2(92f, -214f),
                                  new Vector2(120f, 24f), 14, ColAccent, TextAnchor.UpperLeft);
        _schematicText.text = SchematicTag;
        _schematicText.gameObject.SetActive(false);

        // ---------- 右侧问题卡片 ----------
        var panelGo = new GameObject("ScalePanel", typeof(RectTransform));
        Own(panelGo);
        var prt = (RectTransform)panelGo.transform;
        prt.SetParent(root, false);
        prt.anchorMin = prt.anchorMax = TR;
        prt.pivot = TR;
        prt.anchoredPosition = new Vector2(-92f, -140f);
        prt.sizeDelta = new Vector2(470f, 500f);
        var pimg = panelGo.AddComponent<Image>();
        pimg.color = new Color(0.030f, 0.045f, 0.072f, 0.90f);
        UiSkin.Skin(panelGo, new Color(0.30f, 0.50f, 0.80f, 0.45f), 1.4f, true, 0.50f, 3f);

        var qLabel = MakeText("ScaleQuestionLabel", prt, TL, new Vector2(30f, -24f),
                              new Vector2(406f, 20f), 13, ColAccent, TextAnchor.UpperLeft);
        qLabel.text = "问题  ·  QUESTION";
        _questionLabelText = qLabel;

        _questionText = MakeText("ScaleQuestion", prt, TL, new Vector2(30f, -52f),
                                 new Vector2(406f, 100f), 24, ColBright, TextAnchor.UpperLeft);
        _questionText.lineSpacing = 1.12f;

        for (int i = 0; i < 4; i++)
        {
            var bgo = new GameObject("ScaleOption" + i, typeof(RectTransform));
            var brt = (RectTransform)bgo.transform;
            brt.SetParent(prt, false);
            brt.anchorMin = brt.anchorMax = TL; brt.pivot = TL;
            brt.anchoredPosition = new Vector2(30f, -(160f + i * 64f));
            brt.sizeDelta = new Vector2(406f, 54f);

            var bimg = bgo.AddComponent<Image>();
            bimg.sprite = UiSkin.Round;
            bimg.type = Image.Type.Sliced;
            bimg.color = new Color(0.085f, 0.13f, 0.20f, 0.96f);
            bimg.raycastTarget = true;

            var btn = bgo.AddComponent<Button>();
            btn.targetGraphic = bimg;
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.55f, 1.65f, 1.85f, 1f);
            cb.pressedColor = new Color(0.80f, 0.95f, 1.15f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;

            var label = MakeStretchText("Label", brt, 18f, 18f, 0f, 0f, 22,
                                        new Color(0.84f, 0.90f, 1f), TextAnchor.MiddleLeft);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            _optionTexts[i] = label;
            _optionButtons[i] = btn;
            int idx = i;
            btn.onClick.AddListener(() => Answer(idx));
        }

        // 第 5 站「对接」的交接按钮：复用选项的样式，位置放在第一行选项处。
        var ego = new GameObject("ScaleEnterEgfr", typeof(RectTransform));
        var ert = (RectTransform)ego.transform;
        ert.SetParent(prt, false);
        ert.anchorMin = ert.anchorMax = TL; ert.pivot = TL;
        ert.anchoredPosition = new Vector2(30f, -160f);
        ert.sizeDelta = new Vector2(406f, 54f);
        var eimg = ego.AddComponent<Image>();
        eimg.sprite = UiSkin.Round;
        eimg.type = Image.Type.Sliced;
        eimg.color = new Color(0.10f, 0.20f, 0.19f, 0.96f);
        eimg.raycastTarget = true;
        var ebtn = ego.AddComponent<Button>();
        ebtn.targetGraphic = eimg;
        var ecb = ebtn.colors;
        ecb.normalColor = Color.white;
        ecb.highlightedColor = new Color(1.45f, 1.70f, 1.60f, 1f);
        ecb.pressedColor = new Color(0.80f, 0.95f, 0.90f, 1f);
        ecb.selectedColor = Color.white;
        ecb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
        ecb.fadeDuration = 0.08f;
        ebtn.colors = ecb;
        var enav = ebtn.navigation; enav.mode = Navigation.Mode.None; ebtn.navigation = enav;
        _enterButtonText = MakeStretchText("Label", ert, 18f, 18f, 0f, 0f, 22,
                                           new Color(0.72f, 1f, 0.84f), TextAnchor.MiddleCenter);
        _enterButtonText.text = DockButton;
        _enterButtonText.fontStyle = FontStyle.Bold;
        _enterButton = ebtn;
        ebtn.onClick.AddListener(() => EnterDocking());
        ego.SetActive(false);

        _feedbackText = MakeText("ScaleFeedback", prt, TL, new Vector2(30f, -422f),
                                 new Vector2(406f, 30f), 18, ColFeedbackIdle, TextAnchor.MiddleLeft);

        _hintText = MakeText("ScaleInputHint", prt, TL, new Vector2(30f, -456f),
                             new Vector2(406f, 22f), 13, ColDim, TextAnchor.MiddleLeft);
        _hintText.text = "按数字键 1–4 或点击选项作答";

        // 仅 3/4/5 站显示：结构诚实说明。
        _moleculeNote = MakeText("ScaleMoleculeNote", root, new Vector2(0f, 0f), new Vector2(92f, 46f),
                                 new Vector2(760f, 22f), 14, ColDim, TextAnchor.MiddleLeft);
        _moleculeNote.text = MoleculeNote;
        _moleculeNote.gameObject.SetActive(false);

        // 整屏淡入幕：最后创建 → 盖在最上层
        var fgo = new GameObject("ScaleFade", typeof(RectTransform));
        Own(fgo);
        var frt = (RectTransform)fgo.transform;
        frt.SetParent(root, false);
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
        frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
        _fadeImg = fgo.AddComponent<Image>();
        _fadeImg.color = new Color(0.012f, 0.018f, 0.030f, 0f);
        _fadeImg.raycastTarget = false;
        fgo.SetActive(false);
    }

    static string RulerMarkup(int stage)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < StageCount; i++)
        {
            if (i > 0) sb.Append("  <color=#3C4E6A>→</color>  ");
            if (i == stage) sb.Append("<color=#FFD166><b>").Append(Scales[i]).Append("</b></color>");
            else sb.Append("<color=#6D86AC>").Append(Scales[i]).Append("</color>");
        }
        return sb.ToString();
    }

    void RefreshStageUi(int index)
    {
        if (_tagText != null) _tagText.text = "尺度之旅  ·  SCALE JOURNEY  ·  " + (index + 1).ToString("00") + " / 06";
        if (_rulerText != null) _rulerText.text = RulerMarkup(index);
        if (_titleText != null) _titleText.text = Titles[index];
        bool docking = index >= QuestionStageCount;
        if (_questionText != null) _questionText.text = docking ? DockGuide : Questions[index];
        if (_questionLabelText != null) _questionLabelText.text = docking ? "下一步  ·  NEXT" : "问题  ·  QUESTION";
        if (_feedbackText != null)
        {
            _feedbackText.text = "";
            _feedbackText.color = ColFeedbackIdle;
        }
        if (_hintText != null)
            _hintText.text = docking ? "按 Enter / 空格或点击按钮进入 EGFR 关" : "按数字键 1–4 或点击选项作答";
        if (_schematicText != null)
            _schematicText.gameObject.SetActive(index == 2 || index == 3);
        if (_moleculeNote != null)
            _moleculeNote.gameObject.SetActive(index >= 3);
        if (_enterButton != null)
            _enterButton.gameObject.SetActive(docking);

        _optionCount = docking ? 0 : Options[index].Length;
        for (int i = 0; i < 4; i++)
        {
            bool show = i < _optionCount;
            if (_optionButtons[i] != null) _optionButtons[i].gameObject.SetActive(show);
            if (!show) continue;
            if (_optionTexts[i] != null)
            {
                _optionTexts[i].text = (i + 1) + "     " + Options[index][i];
                _optionTexts[i].color = new Color(0.84f, 0.90f, 1f);
            }
        }
    }

    // ========================================================================
    //  3D 场景
    // ========================================================================

    void BuildCamera()
    {
        var camGo = new GameObject("ScaleCamera");
        Own(camGo);
        camGo.tag = "MainCamera";
        _cam = camGo.AddComponent<Camera>();
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _cam.backgroundColor = new Color(0.010f, 0.016f, 0.030f, 1f);
        _cam.fieldOfView = 36f;
        _cam.nearClipPlane = 0.05f;
        _cam.farClipPlane = 200f;
        _cam.allowHDR = false;
        _cam.transform.position = CameraPos[0];
        _cam.transform.rotation = Quaternion.identity;

        // 两盏方向光：资源模型用；占位球是 unlit，不受影响。
        var keyGo = new GameObject("ScaleKeyLight");
        Own(keyGo);
        var kl = keyGo.AddComponent<Light>();
        kl.type = LightType.Directional;
        kl.color = new Color(0.72f, 0.84f, 1f);
        kl.intensity = 1.1f;
        keyGo.transform.rotation = Quaternion.Euler(35f, -30f, 0f);

        var rimGo = new GameObject("ScaleRimLight");
        Own(rimGo);
        var rl = rimGo.AddComponent<Light>();
        rl.type = LightType.Directional;
        rl.color = new Color(1f, 0.55f, 0.35f);
        rl.intensity = 0.6f;
        rimGo.transform.rotation = Quaternion.Euler(-20f, 150f, 0f);
    }

    Material MakeMat(string shaderName, bool alpha)
    {
        var sh = Shader.Find(shaderName);
        if (sh == null && alpha) sh = Shader.Find("UI/Default");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        if (sh == null) return null;
        var m = new Material(sh);
        m.name = alpha ? "ScaleAlphaMat" : "ScaleSolidMat";
        _mats.Add(m);
        return m;
    }

    GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale,
                    Color color, bool alpha = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) DestroyImmediate(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;

        var mr = go.GetComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        if (alpha)
        {
            if (_alphaMat == null) _alphaMat = MakeMat("Sprites/Default", true);
            mr.sharedMaterial = _alphaMat != null ? _alphaMat : SolidMat();
        }
        else
        {
            mr.sharedMaterial = SolidMat();
        }
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_Color", color);
        mr.SetPropertyBlock(mpb);
        return go;
    }

    Material SolidMat()
    {
        if (_solidMat == null) _solidMat = MakeMat("Unlit/Color", false);
        return _solidMat;
    }

    GameObject Limb(Transform parent, string name, Vector3 a, Vector3 b, float radius, Color color)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        var go = Prim(PrimitiveType.Cylinder, parent, name, (a + b) * 0.5f,
                      new Vector3(radius * 2f, len * 0.5f, radius * 2f), color);
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
        return go;
    }

    void BuildStages()
    {
        for (int i = 0; i < StageCount; i++)
        {
            var root = Own(new GameObject("ScaleStage_" + i));
            root.transform.position = Vector3.zero;
            root.transform.localPosition = RootPos[i];
            root.transform.localRotation = Quaternion.identity;
            _stageRoots[i] = root;
            try
            {
                switch (i)
                {
                    case 0: BuildBody(root.transform); break;
                    case 1: BuildLung(root.transform); break;
                    case 2: BuildCell(root.transform); break;
                    case 3: BuildMembrane(root.transform); break;
                    case 4:
                    case 5: BuildPocket(root.transform); break;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("ScaleJourney: stage " + i + " 3D build failed: " + e.Message);
                // 兜底：至少放一个发光球，别让阶段空着
                Prim(PrimitiveType.Sphere, root.transform, "FallbackGlyph", Vector3.zero,
                     Vector3.one * 0.6f, new Color(0.4f, 0.7f, 1f));
            }
            root.SetActive(false);
        }
    }

    /// <summary>有 Resources/Scale/xxx 就用它（按包围盒统一到目标高度并居中）；否则返回 null 用占位。</summary>
    GameObject TryResource(string res, Transform parent, float targetHeight, float yOffset = 0f)
    {
        var pref = DisableModelResources ? null : Resources.Load<GameObject>(res);
        if (pref == null) return null;
        GameObject go = null;
        try
        {
            go = Instantiate(pref);
            go.name = "Model_" + res.Replace('/', '_');
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = pref.transform.localRotation;
            go.transform.localScale = Vector3.one;

            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) { DestroyImmediate(go); return null; }
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            if (b.size.y < 1e-4f) { DestroyImmediate(go); return null; }
            float s = targetHeight / b.size.y;
            go.transform.localScale = Vector3.one * s;
            // 缩放后的包围盒重新取一遍，再把中心对到 parent 原点（+yOffset）
            b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            Vector3 w = parent.position + new Vector3(0f, yOffset, 0f);
            go.transform.position += w - b.center;
            return go;
        }
        catch (Exception e)
        {
            Debug.LogWarning("ScaleJourney: resource " + res + " 加载失败，用占位: " + e.Message);
            if (go != null) DestroyImmediate(go);
            return null;
        }
    }

    // ---- 0 人体：1.7 m ----
    void BuildBody(Transform t)
    {
        var res = TryResource("Scale/body", t, 1.7f);
        if (res != null)
        {
            // 真人体模型：把真肺模型放进胸腔并高亮。
            // 不用字面 localPosition（FBX 轴变换可能不同），改用 Renderer.bounds 对齐：
            // lung.center ≈ (body.center.x, body.min.y + 1.299, body.center.z)。
            var lung = TryResource("Scale/lung", t, 0.264f);
            if (lung != null)
            {
                Bounds lb = BoundsOf(lung);
                lung.transform.SetParent(res.transform, true);
                Bounds bb = BoundsOf(res);
                Vector3 want = new Vector3(bb.center.x, bb.min.y + 1.299f, bb.center.z);
                lung.transform.position += want - lb.center;
                Highlight(lung, new Color(1f, 0.42f, 0.50f), new Color(1f, 0.30f, 0.36f) * 1.4f);
                Debug.Log("ScaleJourney: body+lung aligned; body=" + BoundsOf(res).ToString("F2")
                          + " lungCenter=" + BoundsOf(lung).center.ToString("F2"));
            }
            return;   // 有真人体模型就不造占位骨架
        }

        Color body = new Color(0.56f, 0.86f, 1f);
        Color limb = new Color(0.30f, 0.58f, 0.95f);
        Color warm = new Color(0.72f, 0.94f, 1f);

        Prim(PrimitiveType.Sphere, t, "Head", new Vector3(0f, 0.71f, 0f), new Vector3(0.26f, 0.30f, 0.26f), warm);
        Prim(PrimitiveType.Cylinder, t, "Neck", new Vector3(0f, 0.56f, 0f), new Vector3(0.12f, 0.09f, 0.12f), body);
        Prim(PrimitiveType.Capsule, t, "Torso", new Vector3(0f, 0.06f, 0f), new Vector3(0.44f, 0.39f, 0.28f), body);
        Prim(PrimitiveType.Sphere, t, "Hips", new Vector3(0f, -0.30f, 0f), new Vector3(0.42f, 0.26f, 0.28f), limb);

        Limb(t, "LegL", new Vector3(-0.12f, -0.33f, 0f), new Vector3(-0.12f, -0.80f, 0f), 0.075f, limb);
        Limb(t, "LegR", new Vector3(0.12f, -0.33f, 0f), new Vector3(0.12f, -0.80f, 0f), 0.075f, limb);
        Prim(PrimitiveType.Sphere, t, "FootL", new Vector3(-0.12f, -0.82f, -0.05f), new Vector3(0.18f, 0.12f, 0.32f), limb);
        Prim(PrimitiveType.Sphere, t, "FootR", new Vector3(0.12f, -0.82f, -0.05f), new Vector3(0.18f, 0.12f, 0.32f), limb);

        Limb(t, "ArmL", new Vector3(-0.24f, 0.40f, 0f), new Vector3(-0.30f, -0.04f, 0f), 0.055f, limb);
        Limb(t, "ArmR", new Vector3(0.24f, 0.40f, 0f), new Vector3(0.30f, -0.04f, 0f), 0.055f, limb);
        Prim(PrimitiveType.Sphere, t, "HandL", new Vector3(-0.305f, -0.07f, 0f), Vector3.one * 0.11f, body);
        Prim(PrimitiveType.Sphere, t, "HandR", new Vector3(0.305f, -0.07f, 0f), Vector3.one * 0.11f, body);

        // 脚下一圈微光（半透明扁球）
        Prim(PrimitiveType.Sphere, t, "BodyHalo", new Vector3(0f, -0.875f, 0f),
             new Vector3(1.30f, 0.025f, 1.30f), new Color(0.35f, 0.65f, 1f, 0.30f), true);
    }

    static Bounds BoundsOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    /// <summary>给模型实例的材质加高亮/自发光（并把这些材质实例记入 _mats，Teardown 时清理）。</summary>
    void Highlight(GameObject go, Color tint, Color emission)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length; i++)
        {
            var ms = rs[i].materials;
            for (int k = 0; k < ms.Length; k++)
            {
                var m = ms[k];
                if (m == null) continue;
                if (!_mats.Contains(m)) _mats.Add(m);
                if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emission);
                }
            }
        }
    }

    // ---- 1 肺 ----
    void BuildLung(Transform t)
    {
        var res = TryResource("Scale/lung", t, 1.25f);
        if (res != null) return;

        Color lobe = new Color(1f, 0.45f, 0.55f);
        Color lobe2 = new Color(1f, 0.55f, 0.64f);
        Color airway = new Color(0.55f, 0.85f, 0.95f);
        Color tumor = new Color(1f, 0.88f, 0.42f);

        Prim(PrimitiveType.Sphere, t, "LobeL", new Vector3(-0.28f, -0.05f, 0f), new Vector3(0.46f, 0.66f, 0.30f), lobe);
        Prim(PrimitiveType.Sphere, t, "LobeR", new Vector3(0.28f, -0.05f, 0f), new Vector3(0.46f, 0.66f, 0.30f), lobe2);
        Prim(PrimitiveType.Sphere, t, "LobeL_Up", new Vector3(-0.29f, 0.30f, 0f), new Vector3(0.36f, 0.36f, 0.28f), lobe2);
        Prim(PrimitiveType.Sphere, t, "LobeR_Up", new Vector3(0.29f, 0.30f, 0f), new Vector3(0.36f, 0.36f, 0.28f), lobe);

        Prim(PrimitiveType.Cylinder, t, "Trachea", new Vector3(0f, 0.435f, 0f), new Vector3(0.11f, 0.165f, 0.11f), airway);
        Limb(t, "BronchusL", new Vector3(0f, 0.27f, 0f), new Vector3(-0.22f, 0.10f, 0f), 0.038f, airway);
        Limb(t, "BronchusR", new Vector3(0f, 0.27f, 0f), new Vector3(0.22f, 0.10f, 0f), 0.038f, airway);

        Prim(PrimitiveType.Sphere, t, "Tumor", new Vector3(0.31f, -0.12f, 0.21f), Vector3.one * 0.15f, tumor);
        Prim(PrimitiveType.Sphere, t, "TumorHalo", new Vector3(0.31f, -0.12f, 0.21f),
             Vector3.one * 0.25f, new Color(1f, 0.80f, 0.3f, 0.20f), true);
    }

    // ---- 2 细胞 ----
    void BuildCell(Transform t)
    {
        // 半透明外球 = 细胞膜；里面一个核。
        Prim(PrimitiveType.Sphere, t, "CellShell", Vector3.zero, Vector3.one * 1.48f,
             new Color(0.30f, 0.68f, 1f, 0.20f), true);
        Prim(PrimitiveType.Sphere, t, "Nucleus", new Vector3(0.04f, 0.02f, 0f),
             new Vector3(0.62f, 0.62f, 0.62f), new Color(0.62f, 0.36f, 1f));
        Prim(PrimitiveType.Sphere, t, "Nucleolus", new Vector3(0.13f, 0.10f, 0.08f),
             Vector3.one * 0.20f, new Color(1f, 0.52f, 0.86f));

        Color[] cx = {
            new Color(0.35f, 0.9f, 0.8f), new Color(1f, 0.72f, 0.35f),
            new Color(0.45f, 0.65f, 1f), new Color(0.9f, 0.5f, 0.9f),
            new Color(0.45f, 1f, 0.62f), new Color(1f, 0.55f, 0.55f)
        };
        Vector3[] cp = {
            new Vector3(-0.34f, 0.30f, 0.10f), new Vector3(0.32f, -0.32f, 0.10f),
            new Vector3(-0.18f, -0.38f, 0.20f), new Vector3(0.38f, 0.24f, -0.10f),
            new Vector3(-0.48f, -0.05f, -0.25f), new Vector3(0.02f, 0.48f, -0.28f)
        };
        float[] cr = { 0.13f, 0.15f, 0.11f, 0.10f, 0.09f, 0.10f };
        for (int i = 0; i < cp.Length; i++)
            Prim(PrimitiveType.Sphere, t, "Organelle" + i, cp[i], Vector3.one * cr[i], cx[i]);
    }

    // ---- 3 膜上 EGFR ----
    void BuildMembrane(Transform t)
    {
        // 磷脂双层的两层小球
        for (int layer = 0; layer < 2; layer++)
        {
            float y = layer == 0 ? 0.10f : -0.10f;
            Color c = layer == 0 ? new Color(0.34f, 0.66f, 0.98f) : new Color(0.24f, 0.50f, 0.82f);
            for (int ix = 0; ix < 9; ix++)
                for (int iz = 0; iz < 5; iz++)
                {
                    float x = (ix - 4) * 0.20f;
                    float z = (iz - 2) * 0.25f;
                    Prim(PrimitiveType.Sphere, t, "Lipid_" + layer + "_" + ix + "_" + iz,
                         new Vector3(x, y, z), Vector3.one * 0.105f, c);
                }
        }

        Color extra = new Color(0.50f, 1f, 0.74f);
        Color trans = new Color(0.38f, 0.88f, 0.60f);
        Color kinase = new Color(1f, 0.73f, 0.28f);

        // 跨膜螺旋（3 根细柱）
        for (int i = -1; i <= 1; i++)
            Prim(PrimitiveType.Cylinder, t, "TM" + (i + 1),
                 new Vector3(i * 0.085f, 0.13f, 0f), new Vector3(0.065f, 0.24f, 0.065f), trans);

        Prim(PrimitiveType.Sphere, t, "Extracellular", new Vector3(0f, 0.50f, 0f), new Vector3(0.30f, 0.30f, 0.26f), extra);
        Prim(PrimitiveType.Sphere, t, "ExtracellularTip", new Vector3(0.11f, 0.68f, 0f), Vector3.one * 0.14f, extra);
        Prim(PrimitiveType.Sphere, t, "KinaseDomain", new Vector3(0f, -0.34f, 0f), new Vector3(0.38f, 0.26f, 0.28f), kinase);
        Prim(PrimitiveType.Sphere, t, "ATP_Site", new Vector3(0.09f, -0.33f, 0.14f), Vector3.one * 0.10f,
             new Color(1f, 0.95f, 0.68f));
    }

    // ---- 4 ATP 口袋（1M17）----
    void BuildPocket(Transform t)
    {
        Molecule prot = null, lig = null;
        try
        {
            string path = System.IO.Path.Combine(Application.streamingAssetsPath, "1M17.pdb");
            prot = PdbLoader.Parse(path, null, false);
            lig = PdbLoader.Parse(path, "AQ4", false);
        }
        catch (Exception e)
        {
            Debug.LogWarning("ScaleJourney: 1M17 读取失败，用占位口袋: " + e.Message);
        }

        if (lig == null || lig.Atoms.Count == 0 || prot == null || prot.Atoms.Count == 0)
        {
            BuildPocketFallback(t);
            return;
        }

        Vector3 c = lig.Centroid();
        const float S = 0.10f;           // 1 Å -> 0.10 unit
        int n = 0;

        for (int i = 0; i < prot.Atoms.Count; i++)
        {
            var a = prot.Atoms[i];
            if ((a.Pos - c).sqrMagnitude > 8.0f * 8.0f) continue;
            char el = char.ToUpperInvariant(a.Element);
            Color col;
            float dia;
            switch (el)
            {
                case 'C': col = new Color(0.30f, 0.63f, 1f); dia = 0.14f; break;
                case 'N': col = new Color(0.55f, 0.50f, 1f); dia = 0.15f; break;
                case 'O': col = new Color(1f, 0.36f, 0.38f); dia = 0.15f; break;
                case 'S': col = new Color(1f, 0.85f, 0.35f); dia = 0.19f; break;
                case 'P': col = new Color(1f, 0.58f, 0.25f); dia = 0.18f; break;
                default: col = new Color(0.62f, 0.72f, 0.85f); dia = 0.13f; break;
            }
            if (a.ResSeq == 769 && a.ResName != null && a.ResName.Trim() == "MET")
            {
                col = new Color(1f, 0.58f, 0.20f);   // 铰链 Met769 高亮
                dia = 0.20f;
            }
            Prim(PrimitiveType.Sphere, t, "PocketAtom_" + i, (a.Pos - c) * S, Vector3.one * dia, col);
            n++;
        }

        for (int i = 0; i < lig.Atoms.Count; i++)
        {
            var a = lig.Atoms[i];
            Prim(PrimitiveType.Sphere, t, "LigandAtom_" + i, (a.Pos - c) * S,
                 Vector3.one * 0.170f, new Color(1f, 0.78f, 0.30f));
        }

        Prim(PrimitiveType.Sphere, t, "PocketHaze", Vector3.zero, Vector3.one * 1.45f,
             new Color(0.25f, 0.55f, 1f, 0.07f), true);

        Debug.Log("ScaleJourney: pocket atoms=" + n + " ligand=" + lig.Atoms.Count);
    }

    void BuildPocketFallback(Transform t)
    {
        for (int i = 0; i < 26; i++)
        {
            float ang = i * Mathf.PI * 2f / 26f;
            float r = 0.55f + 0.16f * Mathf.Sin(i * 1.7f);
            Prim(PrimitiveType.Sphere, t, "PocketShell" + i,
                 new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r * 0.8f, Mathf.Sin(ang * 2f) * 0.25f),
                 Vector3.one * 0.16f, new Color(0.35f, 0.65f, 1f));
        }
        for (int i = 0; i < 8; i++)
        {
            float ang = i * Mathf.PI * 2f / 8f;
            Prim(PrimitiveType.Sphere, t, "PocketLig" + i,
                 new Vector3(Mathf.Cos(ang) * 0.24f, Mathf.Sin(ang) * 0.20f, 0.10f),
                 Vector3.one * 0.15f, new Color(1f, 0.78f, 0.30f));
        }
    }
}

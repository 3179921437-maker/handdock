using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// ============================================================================
//  序章 · 尺度之旅 —— 作品的开场（v0.4）
//
//  启动游戏后第一眼看到的就是它：1.7 m 的人体 → 10 cm 的肺 → 10 μm 的细胞 →
//  100 nm 的 EGFR → 2 nm 的 ATP 口袋 → 1M17 对接。
//  这不是答题：全程只有一个能转、能缩放的 3D 场景；画面里有发光的圈，
//  点它 = 镜头扎进下一个尺度。ESC 随时跳过进入选关。
// ============================================================================
public class ScaleJourney : MonoBehaviour
{
    public static ScaleJourney I { get; private set; }
    public static bool Active { get { return I != null; } }
    /// <summary>测试用：强制跳过 Resources/Scale 的真模型，走 primitive 兜底。</summary>
    public static bool DisableModelResources;

    public GameApp App { get; set; }

    public const int StageCount = 6;
    /// <summary>0..4 = 要点中 3D 目标的阶段；第 5 站是「对接」交接屏。</summary>
    public const int PickStageCount = 5;
    const float HitRadiusPx = 46f;

    // ---------------- 文案（来源：docs/scale-journey-science.md） ----------------
    static readonly string[] Titles =
    {
        "人体 · 找肺", "肺 · 癌变起点", "细胞 · 生长信号", "膜上 EGFR", "ATP 口袋", "对接 · 1M17"
    };

    static readonly string[] Scales =
    {
        "~1.7 m", "~10 cm", "~10 μm", "~100 nm", "~2 nm", "Å"
    };

    // 每站一句「为什么是这里」的短说明（不考人，只告诉你画面里是什么）
    static readonly string[] Captions =
    {
        "1.7 m · 人：肺在胸腔里，气体交换的器官",
        "10 cm · 真实解剖模型：左二叶、右三叶",
        "示意 · 10 μm：细胞膜、细胞核、细胞器",
        "示意 · 100 nm：EGFR 跨膜——膜外是配体结合区，胞内是激酶区",
        "2 nm · 1M17 真实坐标：ATP 口袋，铰链区 Met769",
        ""
    };

    // 点哪：一句祈使句，不是选择题
    static readonly string[] Prompts =
    {
        "点击 · 胸腔里的那对肺",
        "点击 · 肺里发光的结节",
        "点击 · 这个细胞，看看它的膜",
        "点击 · 胞内的 ATP 结合位点（金色）",
        "点击 · 这个 ATP 口袋",
    };

    static readonly string[] TargetNames = { "肺", "结节", "细胞", "ATP 结合位点", "口袋", "" };

    const string DockGuide = "把 erlotinib 摆进 ATP 口袋。";
    const string EnterLabel = "进入选关";
    const string ScopeLine = "器官：真实解剖数据 · 细胞/膜：示意 · 分子：PDB 1M17 + erlotinib";
    const string MoleculeNote = "1M17 = 野生型 kinase domain（671–998），不是全长、不是突变体";

    // 相机基准位（沿 -z 看 +z）。全屏舞台：3D 居中，不再给右侧题板让位。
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
        Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero
    };

    // 每站光环的世界半径（按画面里的物体大小选）
    static readonly float[] RingRadius = { 0.20f, 0.11f, 0.20f, 0.16f, 0.16f, 0.16f };

    // ---------------- 公共只读状态（测试 / 截图用） ----------------
    public int StageIndex { get { return _stage; } }
    public bool Transitioning { get { return _phase != 0; } }
    public Camera Cam { get { return _cam; } }
    public Canvas Canvas { get { return _canvas; } }
    public string TitleText { get { return _titleText != null ? _titleText.text : ""; } }
    public string RulerText { get { return _rulerText != null ? _rulerText.text : ""; } }
    public string CaptionText { get { return _captionText != null ? _captionText.text : ""; } }
    public string PromptText { get { return _promptText != null ? _promptText.text : ""; } }
    public string FeedbackText { get { return _feedbackText != null ? _feedbackText.text : ""; } }
    public string HintText { get { return _hintText != null ? _hintText.text : ""; } }
    public string TagText { get { return _tagText != null ? _tagText.text : ""; } }
    public string ScopeText { get { return _scopeText != null ? _scopeText.text : ""; } }
    public string SchematicText { get { return SchematicVisible ? "示意" : ""; } }
    public bool SchematicVisible { get { return _stage == 2 || _stage == 3; } }
    public string MoleculeNoteText
    {
        get { return _moleculeNote != null && _moleculeNote.gameObject.activeSelf ? _moleculeNote.text : ""; }
    }
    public Button EnterButton { get { return _enterButton; } }
    public string EnterButtonLabel { get { return _enterButtonText != null ? _enterButtonText.text : ""; } }
    public GameObject StageRoot(int i) { return (i >= 0 && i < StageCount) ? _stageRoots[i] : null; }
    public GameObject TargetRingObject { get { return _ring != null ? _ring.gameObject : null; } }
    public bool TargetRingVisible { get { return _ring != null && _ring.enabled; } }
    public int TargetRingSegments { get { return _ring != null ? _ring.positionCount : 0; } }
    public bool HoverTarget { get { return _hover; } }
    public float OrbitYaw { get { return _yaw; } }
    public float OrbitPitch { get { return _pitch; } }
    public float ZoomFactor { get { return _zoom; } }
    public string TargetName
    {
        get { return (_stage >= 0 && _stage < PickStageCount) ? TargetNames[_stage] : ""; }
    }

    public Vector3 TargetWorldPos
    {
        get
        {
            if (_stage < 0 || _stage >= StageCount) return Vector3.zero;
            var r = _stageRoots[_stage];
            return r != null ? r.transform.TransformPoint(_targetPos[_stage]) : _targetPos[_stage];
        }
    }

    public Vector3 TargetScreenPos
    {
        get { return _cam != null ? _cam.WorldToScreenPoint(TargetWorldPos) : Vector3.zero; }
    }

    // ---------------- 内部状态 ----------------
    int _stage = -1;
    // _phase: 0 idle, 1 dive（镜头扎进点击的目标）, 2 reveal（新尺度淡入、推近）
    int _phase;
    float _phaseT, _phaseDur;
    Vector3 _fromPos, _toPos;
    Quaternion _fromRot = Quaternion.identity, _toRot = Quaternion.identity;
    float _fromFov = 36f, _toFov = 36f;
    float _fadeAlpha;
    float _yaw, _pitch, _zoom = 1f;
    bool _hover;
    bool _drag;
    Vector3 _downPos, _lastMouse;
    float _feedbackUntil;

    readonly List<GameObject> _owned = new List<GameObject>();
    readonly List<Material> _mats = new List<Material>();
    readonly GameObject[] _stageRoots = new GameObject[StageCount];
    readonly Vector3[] _targetPos = new Vector3[StageCount];   // 相对 stage root 的本地坐标

    Camera _cam;
    Canvas _canvas;
    Text _tagText, _rulerText, _titleText, _captionText, _promptText, _feedbackText, _hintText, _topRightText;
    Text _scopeText, _moleculeNote, _enterButtonText;
    Button _enterButton;
    Image _fadeImg;
    LineRenderer _ring;
    bool _tornDown;

    Material _solidMat;
    Material _alphaMat;

    static readonly Color ColBright = new Color(0.84f, 0.92f, 1f);
    static readonly Color ColDim = new Color(0.44f, 0.55f, 0.70f);
    static readonly Color ColAccent = new Color(1f, 0.82f, 0.40f);
    static readonly Color ColFeedbackIdle = new Color(0.52f, 0.66f, 0.86f);
    static readonly Color ColFeedbackWrong = new Color(1f, 0.60f, 0.45f);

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
        GoToStage(0, true);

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
        _ring = null;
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

    /// <summary>ESC：跳过开场，回选关。</summary>
    public void BackToSelect()
    {
        var app = App;
        CloseInternal();
        if (app != null) app.ShowSelect();
    }

    /// <summary>第 5 站：交接给选关页（开场走完）。</summary>
    public bool FinishIntro()
    {
        if (_phase != 0 || _stage != StageCount - 1) return false;
        var app = App;
        CloseInternal();
        if (app != null) app.ShowSelect();
        return true;
    }

    // ========================================================================
    //  输入：拖拽转视角 / 滚轮缩放 / 点发光的目标
    // ========================================================================

    void Update()
    {
        if (I != this) return;
        StepTransition(Time.deltaTime);
        UpdatePointer();
        UpdateRing();
        UpdateFeedbackTimer();
    }

    /// <summary>由 GameApp.Update 在 ScaleJourney.Active 时调用（它不能走自己的热键）。</summary>
    public void TickInput()
    {
        if (GameApp.KeyDown(KeyCode.Escape)) { BackToSelect(); return; }
        if (_phase != 0) return;

        if (_stage >= PickStageCount)
        {
            if (GameApp.KeyDown(KeyCode.Return) || GameApp.KeyDown(KeyCode.KeypadEnter)
                || GameApp.KeyDown(KeyCode.Space)) FinishIntro();
            return;
        }
    }

    void UpdatePointer()
    {
        if (_phase != 0) { _hover = false; return; }
        bool hasTarget = _stage >= 0 && _stage < PickStageCount;
        Vector3 mp = Input.mousePosition;
        _hover = hasTarget && ScreenIsOnTarget(mp);

        if (Input.GetMouseButtonDown(0)) { _downPos = mp; _lastMouse = mp; _drag = false; }
        if (Input.GetMouseButton(0))
        {
            if (!_drag && ((Vector2)mp - (Vector2)_downPos).sqrMagnitude > 36f) _drag = true;
            if (_drag)
            {
                Vector2 d = (Vector2)mp - (Vector2)_lastMouse;
                _yaw += d.x * 0.25f;
                _pitch = Mathf.Clamp(_pitch - d.y * 0.18f, -55f, 55f);
                ApplyOrbit();
            }
            _lastMouse = mp;
        }
        if (Input.GetMouseButtonUp(0))
        {
            bool wasDrag = _drag;
            _drag = false;
            if (!wasDrag && hasTarget) TryPickScreenPoint(mp);
        }

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.0001f)
        {
            _zoom = Mathf.Clamp(_zoom * (1f - scroll * 0.08f), 0.58f, 1.15f);
            ApplyOrbit();
        }
    }

    void ApplyOrbit()
    {
        if (_cam == null || _stage < 0 || _stage >= StageCount) return;
        float baseDist = Mathf.Abs(CameraPos[_stage].z);
        Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
        _cam.transform.rotation = rot;
        _cam.transform.position = -(rot * Vector3.forward) * (baseDist * _zoom);
    }

    /// <summary>程序化设置视角（测试 / 脚本用）。yaw、pitch 为度，zoom 1 = 基准距离。</summary>
    public void SetOrbit(float yaw, float pitch, float zoom)
    {
        _yaw = yaw;
        _pitch = Mathf.Clamp(pitch, -55f, 55f);
        _zoom = Mathf.Clamp(zoom, 0.58f, 1.15f);
        ApplyOrbit();
    }

    /// <summary>测试/辅助：这个屏幕点是不是落在当前阶段的目标上。</summary>
    public bool ScreenIsOnTarget(Vector2 screenPoint)
    {
        if (_stage < 0 || _stage >= PickStageCount || _cam == null) return false;
        Vector3 t = _cam.WorldToScreenPoint(TargetWorldPos);
        if (t.z <= 0f) return false;
        float r = Mathf.Max(HitRadiusPx, TargetRingPixelRadius() * 1.2f);
        return ((Vector2)t - screenPoint).sqrMagnitude <= r * r;
    }

    float TargetRingPixelRadius()
    {
        if (_cam == null || _stage < 0 || _stage >= StageCount) return 0f;
        float dist = Vector3.Distance(_cam.transform.position, TargetWorldPos);
        return RingRadius[_stage] / Mathf.Max(0.01f, dist * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad))
               * (Screen.height * 0.5f);
    }

    /// <summary>在这块屏幕上点一下：命中目标就进下一个尺度；点偏了给一句提示，不前进。</summary>
    public bool TryPickScreenPoint(Vector2 screenPoint)
    {
        if (_phase != 0 || _stage < 0 || _stage >= PickStageCount) return false;
        if (!ScreenIsOnTarget(screenPoint))
        {
            ShowFeedback("没点中 —— 朝那个发光的圈点一下");
            return false;
        }
        return PickTarget();
    }

    /// <summary>直接"点中"当前目标（键盘 / 测试 / 截图用）。</summary>
    public bool PickTarget()
    {
        if (_phase != 0 || _stage < 0 || _stage >= PickStageCount) return false;
        if (_feedbackText != null) { _feedbackText.text = ""; _feedbackText.color = ColFeedbackIdle; }

        if (!AnimEnv.On)
        {
            GoToStage(_stage + 1, true);
            return true;
        }

        Vector3 wp = TargetWorldPos;
        Vector3 cp = _cam.transform.position;
        Vector3 dir = (wp - cp).normalized;
        _fromPos = cp;
        _fromRot = _cam.transform.rotation;
        _toRot = Quaternion.LookRotation(dir, Vector3.up);
        _fromFov = _cam.fieldOfView;
        _toPos = wp - dir * 0.55f;
        _toFov = 14f;
        _phase = 1;
        _phaseT = 0f;
        _phaseDur = 0.9f;
        _hover = false;
        return true;
    }

    void ShowFeedback(string s)
    {
        if (_feedbackText != null)
        {
            _feedbackText.text = s;
            _feedbackText.color = ColFeedbackWrong;
        }
        _feedbackUntil = Time.time + 1.6f;
    }

    void UpdateFeedbackTimer()
    {
        if (_feedbackText == null || _feedbackText.text.Length == 0) return;
        if (Time.time > _feedbackUntil)
        {
            _feedbackText.text = "";
            _feedbackText.color = ColFeedbackIdle;
        }
    }

    // ========================================================================
    //  阶段切换 / 镜头转场
    // ========================================================================

    void GoToStage(int index, bool instant)
    {
        if (index < 0 || index >= StageCount) return;
        if (_stage >= 0 && _stage < StageCount && _stage != index) _stageRoots[_stage].SetActive(false);

        _stage = index;
        _phase = 0;
        _phaseT = 0f;
        _hover = false;
        _yaw = 0f;
        _pitch = 0f;
        _zoom = 1f;

        var root = _stageRoots[index];
        if (root != null)
        {
            root.transform.localPosition = RootPos[index];
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            root.SetActive(true);
        }

        RefreshStageUi(index);

        if (instant || !AnimEnv.On)
        {
            SnapToStage(index);
            ApplyFade();
            UpdateRing();
            return;
        }

        _phase = 2;                    // reveal：从稍远处推近 + 淡入
        _phaseT = 0f;
        _phaseDur = 1.15f;
        _fromPos = CameraPos[index] + new Vector3(0f, 0f, -0.9f);
        _toPos = CameraPos[index];
        _fromFov = 28f;
        _toFov = 36f;
        _fadeAlpha = 0.92f;
        if (root != null) root.transform.localScale = Vector3.one * 0.94f;
        // 新尺度的 reveal 从基准机位开始，朝向必须回到正前方——否则会沿用上一站
        // 用户拖转过的视角，画面里什么都看不到，直到滚轮触发 ApplyOrbit 才复位。
        if (_cam != null) _cam.transform.rotation = Quaternion.identity;
        if (_fadeImg != null) _fadeImg.gameObject.SetActive(true);
        ApplyFade();
        UpdateRing();
    }

    void SnapToStage(int index)
    {
        _phase = 0;
        if (_cam != null)
        {
            _cam.transform.position = CameraPos[index];
            _cam.transform.rotation = Quaternion.identity;
            _cam.fieldOfView = 36f;
        }
        var root = _stageRoots[index];
        if (root != null) root.transform.localScale = Vector3.one;
        _fadeAlpha = 0f;
    }

    /// <summary>推进转场（Update 里每帧调用；测试可手动 StepTransition(dt)）。</summary>
    public void StepTransition(float dt)
    {
        if (_phase == 0) return;
        _phaseT += dt;
        float t = Mathf.Clamp01(_phaseT / _phaseDur);

        if (_phase == 1)
        {
            // dive：镜头扎进点击的目标，视野收窄，画面压暗
            float e = AnimEase.InCubic(t);
            if (_cam != null)
            {
                _cam.transform.position = Vector3.LerpUnclamped(_fromPos, _toPos, e);
                _cam.transform.rotation = Quaternion.SlerpUnclamped(_fromRot, _toRot, e);
                _cam.fieldOfView = Mathf.LerpUnclamped(_fromFov, _toFov, e);
            }
            _fadeAlpha = e * 0.92f;
            ApplyFade();
            if (t >= 1f)
            {
                _fadeAlpha = 0.92f;
                ApplyFade();
                GoToStage(_stage + 1, false);
            }
            return;
        }

        // reveal：新尺度从稍远处推近，幕布淡出
        float o = AnimEase.OutCubic(t);
        float f = AnimEase.Smooth(t);
        if (_cam != null)
        {
            _cam.transform.position = Vector3.LerpUnclamped(_fromPos, _toPos, o);
            _cam.fieldOfView = Mathf.LerpUnclamped(_fromFov, _toFov, o);
        }
        var root = _stageRoots[_stage];
        if (root != null) root.transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.94f, 1f, o);
        _fadeAlpha = Mathf.LerpUnclamped(0.92f, 0f, f);
        ApplyFade();

        if (t >= 1f)
        {
            _phase = 0;
            if (_cam != null)
            {
                _cam.transform.position = _toPos;
                _cam.transform.rotation = Quaternion.identity;
                _cam.fieldOfView = _toFov;
            }
            if (root != null) root.transform.localScale = Vector3.one;
            _fadeAlpha = 0f;
            ApplyFade();
            if (_fadeImg != null) _fadeImg.gameObject.SetActive(false);
            UpdateRing();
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
    //  UI：左下角标题 + 顶部尺度尺 + 底部一句「点哪」；没有选项按钮。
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
        scaler.matchWidthOrHeight = 0f;
        canvasGo.AddComponent<GraphicRaycaster>();
        var root = canvasGo.transform;

        UiSkin.Vignette(root, 0.42f);

        _tagText = MakeText("ScaleTag", root, TL, new Vector2(92f, -26f), new Vector2(620f, 24f),
                            15, ColDim, TextAnchor.MiddleLeft);

        _topRightText = MakeText("ScaleEscHint", root, TR, new Vector2(-92f, -26f), new Vector2(320f, 24f),
                                 15, ColDim, TextAnchor.MiddleRight);
        _topRightText.text = "ESC 跳过 · 进入选关";

        // 常驻口径：这一行必须在每一站都能看到。
        _scopeText = MakeText("ScaleScope", root, new Vector2(0.5f, 1f), new Vector2(0f, -26f),
                              new Vector2(620f, 24f), 13, ColDim, TextAnchor.MiddleCenter);
        _scopeText.text = ScopeLine;

        _rulerText = MakeText("ScaleRuler", root, TL, new Vector2(92f, -58f), new Vector2(1096f, 40f),
                              22, ColBright, TextAnchor.MiddleCenter);
        _rulerText.supportRichText = true;

        _titleText = MakeText("ScaleTitle", root, TL, new Vector2(92f, -110f), new Vector2(760f, 78f),
                              54, ColBright, TextAnchor.UpperLeft);
        _titleText.fontStyle = FontStyle.Bold;

        // 标题下的小横线
        var line = new GameObject("ScaleTitleRule", typeof(RectTransform));
        Own(line);
        var lrt = (RectTransform)line.transform;
        lrt.SetParent(root, false);
        lrt.anchorMin = lrt.anchorMax = TL; lrt.pivot = TL;
        lrt.anchoredPosition = new Vector2(92f, -186f);
        lrt.sizeDelta = new Vector2(66f, 4f);
        var limg = line.AddComponent<Image>();
        limg.color = new Color(1f, 0.82f, 0.40f, 0.85f);
        limg.raycastTarget = false;

        _captionText = MakeText("ScaleCaption", root, TL, new Vector2(92f, -198f),
                                new Vector2(980f, 26f), 17, ColDim, TextAnchor.UpperLeft);

        // ---- 底部：一句「点哪」+ 操作提示 ----
        _promptText = MakeText("ScalePrompt", root, new Vector2(0.5f, 0f), new Vector2(0f, 102f),
                               new Vector2(960f, 36f), 24, ColBright, TextAnchor.MiddleCenter);

        _feedbackText = MakeText("ScaleFeedback", root, new Vector2(0.5f, 0f), new Vector2(0f, 70f),
                                 new Vector2(960f, 26f), 17, ColFeedbackIdle, TextAnchor.MiddleCenter);

        _hintText = MakeText("ScaleInputHint", root, new Vector2(0.5f, 0f), new Vector2(0f, 40f),
                             new Vector2(1040f, 22f), 14, ColDim, TextAnchor.MiddleCenter);
        _hintText.text = "拖动旋转视角 · 滚轮缩放 · 点击发光的目标继续";

        _moleculeNote = MakeText("ScaleMoleculeNote", root, new Vector2(0f, 0f), new Vector2(92f, 12f),
                                 new Vector2(760f, 20f), 13, ColDim, TextAnchor.LowerLeft);
        _moleculeNote.text = MoleculeNote;
        _moleculeNote.gameObject.SetActive(false);

        // ---- 第 5 站「对接」的交接按钮 ----
        var ego = new GameObject("ScaleEnter", typeof(RectTransform));
        Own(ego);
        var ert = (RectTransform)ego.transform;
        ert.SetParent(root, false);
        ert.anchorMin = ert.anchorMax = new Vector2(0.5f, 0f);
        ert.pivot = new Vector2(0.5f, 0f);
        ert.anchoredPosition = new Vector2(0f, 44f);
        ert.sizeDelta = new Vector2(300f, 46f);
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
        _enterButtonText.text = EnterLabel;
        _enterButtonText.fontStyle = FontStyle.Bold;
        _enterButton = ebtn;
        ebtn.onClick.AddListener(() => FinishIntro());
        ego.SetActive(false);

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
        bool docking = index >= PickStageCount;
        if (_tagText != null) _tagText.text = "序章 · 尺度之旅  ·  " + (index + 1).ToString("00") + " / 06";
        if (_rulerText != null) _rulerText.text = RulerMarkup(index);
        if (_titleText != null) _titleText.text = Titles[index];
        if (_captionText != null)
        {
            _captionText.text = Captions[index];
            _captionText.gameObject.SetActive(Captions[index].Length > 0);
        }
        if (_promptText != null) _promptText.text = docking ? DockGuide : Prompts[index];
        if (_feedbackText != null)
        {
            _feedbackText.text = "";
            _feedbackText.color = ColFeedbackIdle;
            _feedbackText.gameObject.SetActive(!docking);   // 第 5 站让位给「进入选关」按钮
        }
        if (_hintText != null)
        {
            _hintText.gameObject.SetActive(!docking);
            _hintText.text = docking ? "" : "拖动旋转视角 · 滚轮缩放 · 点击发光的目标继续";
        }
        if (_moleculeNote != null) _moleculeNote.gameObject.SetActive(index >= 3);
        if (_enterButton != null) _enterButton.gameObject.SetActive(docking);
        if (_enterButtonText != null) _enterButtonText.text = EnterLabel;
        _hover = false;
    }

    // ---- 3D 目标光环：始终面向相机的圆环 + 悬停变亮 / 呼吸 ----

    void BuildRing()
    {
        var go = Own(new GameObject("ScaleTargetRing"));
        _ring = go.AddComponent<LineRenderer>();
        _ring.useWorldSpace = true;
        _ring.loop = true;
        _ring.positionCount = 64;
        _ring.widthMultiplier = 0.03f;
        _ring.numCapVertices = 2;
        _ring.numCornerVertices = 2;
        _ring.alignment = LineAlignment.View;
        _ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _ring.receiveShadows = false;
        _ring.textureMode = LineTextureMode.Stretch;
        var m = MakeMat("Sprites/Default", true);
        if (m != null) _ring.sharedMaterial = m;
        _ring.startColor = ColAccent;
        _ring.endColor = ColAccent;
        _ring.enabled = false;
    }

    void UpdateRing()
    {
        if (_ring == null) return;
        bool show = _stage >= 0 && _stage < PickStageCount && _phase != 1 && _cam != null;
        if (_ring.enabled != show) _ring.enabled = show;
        if (!show) return;

        float pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 2.6f);
        float rad = RingRadius[_stage] * pulse * (_hover ? 1.12f : 1f);
        Vector3 c = TargetWorldPos;
        Transform ct = _cam.transform;
        int n = _ring.positionCount;
        for (int i = 0; i < n; i++)
        {
            float a = (i / (float)n) * Mathf.PI * 2f;
            Vector3 p = c + (ct.right * Mathf.Cos(a) + ct.up * Mathf.Sin(a)) * rad;
            _ring.SetPosition(i, p);
        }
        Color col = _hover ? new Color(1f, 0.97f, 0.80f, 1f) : new Color(1f, 0.82f, 0.40f, 0.90f);
        _ring.startColor = col;
        _ring.endColor = col;
        _ring.widthMultiplier = _hover ? 0.045f : 0.03f;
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
            if (i == 4) _targetPos[4] = Vector3.zero;   // ATP 口袋已把配体质心归到原点
            root.SetActive(false);
        }
        BuildRing();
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
            _targetPos[0] = lung != null ? t.InverseTransformPoint(BoundsOf(lung).center)
                                         : new Vector3(0f, 0.30f, 0f);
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
        _targetPos[0] = new Vector3(0f, 0.12f, 0f);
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
        if (res != null)
        {
            // 真肺模型上没有"肿瘤"——补一个示意结节，作为要点的目标。
            Bounds b = BoundsOf(res);
            Vector3 tp = b.center + new Vector3(b.extents.x * 0.52f, b.extents.y * 0.22f, b.extents.z * 0.62f);
            Prim(PrimitiveType.Sphere, t, "Tumor", tp, Vector3.one * 0.11f, new Color(1f, 0.88f, 0.42f));
            Prim(PrimitiveType.Sphere, t, "TumorHalo", tp, Vector3.one * 0.26f,
                 new Color(1f, 0.80f, 0.30f, 0.22f), true);
            _targetPos[1] = t.InverseTransformPoint(tp);
            return;
        }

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
        _targetPos[1] = new Vector3(0.31f, -0.12f, 0.21f);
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
        _targetPos[2] = new Vector3(0.04f, 0.02f, 0f);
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
        _targetPos[3] = new Vector3(0.09f, -0.33f, 0.14f);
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

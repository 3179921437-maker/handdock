using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

// ============================================================================
//  运行时自检面板：头显一到手，戴上就能读数，不用连着电脑看 Profiler。
//  贴在相机上的小画布（WorldSpace，桌面和头显里都可见）：
//  FPS / 帧时间 / 绘制批次 / 追踪状态 / 头位置 / 当前关卡与分数。
//  切换：桌面 F1；头显右手的 B/Y 键（secondaryButton）。
// ============================================================================
public class RuntimeStats : MonoBehaviour
{
    public static RuntimeStats I { get; private set; }

    const int W = 460, H = 210;
    const float Scale = 0.00050f;          // 1 px = 0.5 mm → 画布 23 cm 宽（hFov 内留边）
    const float RefreshEvery = 0.2f;
    /// <summary>相对相机的摆放（米）：右 12°、下 8°、0.6 m。头显和桌面都落在视野内</summary>
    public static readonly Vector3 PanelLocal = new Vector3(0.12f, -0.08f, 0.6f);

    Canvas _canvas;
    Text _text;
    Camera _owner;
    // 默认关闭：这是给开发/演示自检用的面板，不该一进应用就压在画面上。
    // 桌面 F1、头显右手 B/Y 随时打开。
    bool _visible = false;

    float _ema = 60f;
    float _next;
    float _fpsAcc;
    int _fpsFrames;
    float _fpsWindow;

    public bool Visible => _visible;

    void Awake()
    {
        if (I != null && I != this) { Destroy(this); return; }
        Ensure();
    }

    /// <summary>editmode 下 AddComponent 不会调 Awake，入口显式调一次</summary>
    public void Ensure()
    {
        I = this;
        if (_canvas == null) BuildCanvas();
    }

    void BuildCanvas()
    {
        var go = new GameObject("RuntimeStatsCanvas");
        go.transform.SetParent(transform, false);
        _canvas = go.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.WorldSpace;
        var rt = _canvas.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(W, H);
        rt.localScale = Vector3.one * Scale;

        var bg = new GameObject("Bg").AddComponent<Image>();
        bg.transform.SetParent(go.transform, false);
        var brt = bg.rectTransform;
        brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
        brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
        bg.color = new Color(0.02f, 0.03f, 0.05f, 0.72f);
        bg.raycastTarget = false;

        var tgo = new GameObject("Text");
        tgo.transform.SetParent(go.transform, false);
        _text = tgo.AddComponent<Text>();
        var trt = _text.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(12, 8); trt.offsetMax = new Vector2(-12, -8);
        Font f = UiFont.Get();
        _text.font = f;
        _text.fontSize = 20;
        _text.alignment = TextAnchor.UpperLeft;
        _text.color = new Color(0.82f, 0.94f, 0.98f, 1f);
        _text.horizontalOverflow = HorizontalWrapMode.Overflow;
        _text.verticalOverflow = VerticalWrapMode.Overflow;
        _text.raycastTarget = false;

        _canvas.enabled = _visible;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt > 0f)
        {
            _ema = Mathf.Lerp(_ema, 1f / dt, 0.08f);
            _fpsAcc += dt; _fpsFrames++; _fpsWindow += dt;
        }

        ToggleCheck();

        // 相机每关会换（重建 DockingDemo），面板跟着走。
        // 只摆画布自己的世界位姿，绝不 SetParent 到相机上 —— 这个组件挂在 HandDock 根物体上，
        // 一旦 reparent，整个 AppUI 画布（选关界面）都会变成相机的子物体；
        // 换关时 DockingDemo.Teardown() 先 SetActive(false) 再 Destroy 旧相机，
        // 于是选关界面的父链被一起关掉，按 B/ESC 回来就是全黑。
        var cam = Camera.main;
        if (cam != null) PlaceInFront(cam);   // 每帧贴着相机走（原来靠 reparent，代价是整个 AppUI 被拖下水）

        if (_canvas != null) _canvas.enabled = _visible;
        if (_drRec.Valid && _drRec.Count > 0) _batch = (int)_drRec.LastValue;
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + RefreshEvery;
        Refresh();
    }

    void ToggleCheck()
    {
        if (Input.GetKeyDown(KeyCode.F1)) _visible = !_visible;

        var rh = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (rh.isValid && rh.TryGetFeatureValue(CommonUsages.secondaryButton, out bool sec) && sec)
            _visible = !_visible;
    }

    /// <summary>把画布摆到相机前（只改画布世界位姿，不 reparent）。</summary>
    public void PlaceInFront(Camera cam)
    {
        if (cam == null || _canvas == null) return;
        _owner = cam;
        _canvas.transform.SetPositionAndRotation(
            cam.transform.TransformPoint(PanelLocal), cam.transform.rotation);
    }

    /// <summary>editmode 截图脚本没有 Update，手动刷一次</summary>
    public void ForceRefresh()
    {
        if (_text == null) BuildCanvas();
        PlaceInFront(Camera.main);
        _visible = true;
        if (_canvas != null) _canvas.enabled = true;
        Refresh();
    }

    /// <summary>出图用：程序化开关，F1 仍可再切回来</summary>
    public void SetVisible(bool v) { _visible = v; if (_canvas != null) _canvas.enabled = v; }

    void Refresh()
    {
        if (_text == null) return;

        var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        bool tracking = head.isValid && head.TryGetFeatureValue(CommonUsages.isTracked, out bool t) && t;
        Vector3 hp = _owner != null ? _owner.transform.position : Vector3.zero;

        string xr = XRSettings.isDeviceActive ? XRSettings.loadedDeviceName : "关";
        string origin = "?";
        var subsys = new System.Collections.Generic.List<XRInputSubsystem>();
        SubsystemManager.GetSubsystems(subsys);
        if (subsys.Count > 0)
        {
            var m = subsys[0].GetTrackingOriginMode();
            origin = m == TrackingOriginModeFlags.Floor ? "Floor"
                   : m == TrackingOriginModeFlags.Device ? "Device" : "Unknown";
        }

        int level = GameApp.I != null ? GameApp.I.CurrentIndex : -1;
        float score = GameApp.I != null && GameApp.I.Demo != null && GameApp.I.Demo.Controller != null
            ? GameApp.I.Demo.Controller.CurrentScore : float.NaN;
        int batch = _batch;
        string batchTxt = batch >= 0 ? batch.ToString() : "—";
        string xrTxt = XRSettings.isDeviceActive ? (XRSettings.loadedDeviceName + " · " + origin) : "关 · 桌面";
        string trackTxt = XRSettings.isDeviceActive ? (tracking ? " ●" : " ○") : "";
        string scoreTxt = float.IsNaN(score) ? "—" : score.ToString("F2");

        _text.text =
            "HandDock 自检    F1 / B 隐藏\n" +
            $"FPS {_ema,5:F1}   帧 {1000f / Mathf.Max(_ema, 1f),5:F1} ms\n" +
            $"绘制 {batchTxt,3}   屏幕 {Screen.width}×{Screen.height}\n" +
            $"XR {xrTxt}{trackTxt}\n" +
            $"头 ({hp.x:F2}, {hp.y:F2}, {hp.z:F2})\n" +
            $"关 {level + 1}   分数 {scoreTxt}   预算 16.7 ms";
    }

    // 绘制批次：Player 里没有 UnityStats，用 ProfilerRecorder 读（取不到就显示 -1）
    Unity.Profiling.ProfilerRecorder _drRec;
    int _batch = -1;
    string _drMarker = "";

    void OnEnable()
    {
        foreach (var marker in new[] { "Draw Calls Count", "Batches Count", "SetPass Calls Count" })
        {
            try
            {
                _drRec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, marker);
                if (_drRec.Valid && _drRec.Count > 0) { _drMarker = marker; break; }
            }
            catch { }
        }
    }

    void OnDisable() { if (_drRec.Valid) _drRec.Dispose(); }
}

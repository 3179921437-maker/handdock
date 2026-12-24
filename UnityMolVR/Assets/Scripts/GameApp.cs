using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

// ============================================================================
//  程序入口：选关 → 进关 → 判分 → 下一关。
//  整个应用只有一个场景，关卡切换靠销毁并重建 DockingDemo 实现
//  （PDB 解析 ~100 ms，重建比做增量状态机干净得多）。
// ============================================================================

public class GameApp : MonoBehaviour
{
    public static GameApp I { get; private set; }

    // 键盘输入的测试钩子：editmode 批处理里没有真实输入，测试可以挂一个假 probe
    // 再 SendMessage("Update") 走真实的热键分支（跑 UiCheck/FlowTest 时 KeyProbe 为 null，
    // 仍然走 Input.GetKeyDown，行为不变）。
    public static System.Func<KeyCode, bool> KeyProbe;

    public static bool KeyDown(KeyCode key)
    {
        return KeyProbe != null ? KeyProbe(key) : Input.GetKeyDown(key);
    }

    /// <summary>
    /// v0.4：真·玩家启动 → 直接进入「序章 · 尺度之旅」，走完 / ESC 之后才到选关。
    /// 批处理测试（editmode）默认仍从选关起步；要测开场就置 IntroForceInEditMode。
    /// </summary>
    public static bool IntroOnBoot = true;
    public static bool IntroForceInEditMode = false;

    bool ShouldPlayIntro()
    {
        if (!IntroOnBoot) return false;
        if (HasArg("-skipintro") || HasArg("-autoshot") || HasArg("-selftest-back")) return false;
        if (Application.isPlaying) return true;
        return IntroForceInEditMode;
    }

    /// <summary>拿实例；静态字段在某些构建里可能为 null，兜底找一次。</summary>
    public static GameApp Get()
    {
        if (I == null) I = FindObjectOfType<GameApp>();
        return I;
    }

    [Header("进度")]
    public bool PersistBests = true;

    public int CurrentIndex { get; private set; } = -1;
    public DockingDemo Demo { get; private set; }
    public Canvas Ui { get; private set; }

    int _selfTestFail;

    // -selftest-back 用的断言；播放器里没有 NUnit，直接打日志 + 计数。
    void Chk(bool ok, string what, string detail = "")
    {
        if (!ok) _selfTestFail++;
        Debug.Log("SELFTEST " + (ok ? "PASS" : "FAIL") + " " + what
                  + (string.IsNullOrEmpty(detail) ? "" : "   [" + detail + "]"));
    }
    /// <summary>头显启动时先撑一台相机，让选关界面在 XR 里也看得见（进第一关就交棒给关卡相机）</summary>
    public Camera BootCam { get; private set; }

    readonly Dictionary<string, float> _best = new Dictionary<string, float>();
    readonly Dictionary<string, int> _attempts = new Dictionary<string, int>();   // v0.2.0 学习档案：提交次数
    readonly Dictionary<string, float> _last = new Dictionary<string, float>();  // v0.2.0 学习档案：最近一次 RMSD
    LearningReport _report;
    bool _reportClearArmed;
    float _reportClearUntil;
    Text _titleText, _subText, _footText, _toastText, _tipText, _verText, _boardTagText;
    RectTransform _cardsRoot;
    SelectBoard _board;
    Image _headerRule;
    float _tipUntil;
    GameObject _resultPanel;
    CanvasGroup _resultGroup;
    UiReveal _selectReveal;
    Image _fadeImg;
    float _fade, _fadeTarget;
    float _resultPopT;
    bool _resultPopActive;
    Text _resultTitle, _resultNums, _resultDiag, _resultHint;
    GameObject _demoRoot;
    float _toastUntil;

    void Awake() { Boot(); }


    /// <summary>editmode 测试脚本没有 Awake，可以手动调一次</summary>
    public void Boot()
    {
        Debug.Log("GAMEAPP Boot()");
        // 场景里可能烤进了上一次生成的 UI（Arena 场景是 MakeScene 存的），直接重建，
        // 免得改完版式却还在看旧布局。
        if (_demoRoot != null) Kill(_demoRoot);
        if (Ui != null) Kill(Ui.gameObject);
        I = this;
        if (RuntimeStats.I == null) gameObject.AddComponent<RuntimeStats>().Ensure();  // 头显里也能读的自检面板
        Debug.Log("BOOT step=xrPresent?" + VrRig.XrPresent + " dev=" + (XRSettings.loadedDeviceName ?? "null"));
        // 桌面也要一台相机：没有相机时整屏 Overlay 画布画不出来，播放器只剩一块灰窗口
        if (BootCam == null)
        {
            var cgo = new GameObject("Boot Camera");
            cgo.tag = "MainCamera";
            BootCam = cgo.AddComponent<Camera>();
            BootCam.clearFlags = CameraClearFlags.SolidColor;
            BootCam.backgroundColor = new Color(0.031f, 0.039f, 0.063f);
            if (VrRig.XrPresent && VrRig.Current == null) VrRig.Attach(BootCam);
        }
        // --simxr：没有头显也按 XR 方式摆 world-space 面板，用于布局自检
        if (HasArg("--simxr")) VrRig.SimXr = true;   // 测试可先置 true 再 Boot
        // 自截/自检脚本常从终端后台启动：不置真就会被系统暂停在第二帧
        Application.runInBackground = true;

        // 桌面端要能用鼠标点按钮：没有 EventSystem 的话 Button 永远收不到 click
        if (UnityEngine.EventSystems.EventSystem.current == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }
        Debug.Log("BOOT step=eventsystem");
        LoadBests();
        Debug.Log("BOOT step=buildui");
        BuildUi();
        if (ShouldPlayIntro())
        {
            Debug.Log("BOOT step=intro");
            StartScaleJourney();
        }
        else
        {
            Debug.Log("BOOT step=showselect");
            ShowSelect();
        }
        DebugFlags.ApplyClean();   // -clean 出图：隐藏自检面板与教学引导
        Debug.Log("BOOT step=done");
        if (HasArg("-autoshot")) { Debug.Log("AUTOSHOT boot start"); StartCoroutine(AutoShot()); }
        if (HasArg("-selftest-back")) StartCoroutine(SelfTestBack());
    }

    // ---------------- 选关界面 ----------------

    void BuildUi()
    {
        var go = new GameObject("AppUI");
        go.transform.SetParent(transform, false);
        Ui = go.AddComponent<Canvas>();
        Ui.renderMode = RenderMode.ScreenSpaceOverlay;
        go.AddComponent<GraphicRaycaster>();
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;
        VrRig.AttachCanvas(Ui, 1200f, 675f, 0.0013f);   // XR/模拟下转 world-space

        Font font = UiFont.Get();
        // 整屏底：只在选关时显示（进关后由 3D 场景当背景）
        var bg = NewRect("Bg", go.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero);
        var img = bg.gameObject.AddComponent<Image>();
        img.color = new Color(0.031f, 0.039f, 0.063f, 1f);
        bg.name = "SelectBg";

        // 四个文本块都做"横向拉伸"：左右各留 92，任意宽高比都不会跑出屏幕
        _titleText = MakeStretch("Title", go.transform, 92, 92, 84, 64, 44,
                                 new Color(0.94f, 0.97f, 1f), font);
        _titleText.text = "HandDock";

        _subText = MakeStretch("Sub", go.transform, 92, 92, 150, 30, 20,
                               new Color(0.55f, 0.66f, 0.84f), font);
        _subText.text = "VR 分子对接工作台    把药物分子放进靶点口袋，看它到底合不合适";

        // 选关任务板：Cards 只当容器，四张卡是独立物体。名字与 CanvasGroup
        // 仍归 UiReveal / AnimTest / LevelSwitchTest 的契约管。
        _cardsRoot = NewRect("Cards", go.transform, new Vector2(0, 1), new Vector2(1, 1),
                             new Vector2(0, -196), new Vector2(-184, 452), new Vector2(0.5f, 1));
        _board = SelectBoard.Build(_cardsRoot, font, DockingLevels.All);

        // 标题行右侧的板名 + 标题区与任务板之间的分隔线（纯装饰）
        _boardTagText = Make("BoardTag", go.transform, new Vector2(1, 1), new Vector2(-92, -112),
                             new Vector2(360, 24), 14, new Color(0.42f, 0.53f, 0.70f), font);
        _boardTagText.alignment = TextAnchor.MiddleRight;
        _boardTagText.text = "TASK BOARD   ·   " + DockingLevels.All.Length + " LEVELS";
        _headerRule = NewRect("HeaderRule", go.transform, new Vector2(0, 1), new Vector2(1, 1),
                              new Vector2(0, -188), new Vector2(-184, 1), new Vector2(0.5f, 1))
            .gameObject.AddComponent<Image>();
        _headerRule.color = new Color(0.35f, 0.45f, 0.62f, 0.22f);
        _headerRule.raycastTarget = false;

        _footText = MakeStretch("Foot", go.transform, 92, 92, 664, 26, 16,
                                new Color(0.44f, 0.52f, 0.64f), font);
        _footText.text = "按 1 – 4 选择关卡      ESC 回到这里      T 学习档案      5 重看序章";

        // 右下角版本号：与脚注同一行（top 664 / 高 26），靠右对齐单独一块，
        // 免得脚注文本变长时把它挤出屏幕。锚右上 → 任意宽高比都贴右边。
        _verText = Make("Version", go.transform, new Vector2(1, 1), new Vector2(-92, -664),
                        new Vector2(200, 26), 16, new Color(0.34f, 0.41f, 0.52f), font);
        _verText.alignment = TextAnchor.MiddleRight;
        _verText.text = AppVersion.Tag;

        // 右上角：不与左上分数面板、顶部标题、底部操作栏打架
        _toastText = Make("Toast", go.transform, new Vector2(1, 1), new Vector2(-40, -28),
                          new Vector2(520, 34), 19, new Color(0.55f, 0.95f, 0.70f), font);
        _toastText.alignment = TextAnchor.MiddleRight;
        _toastText.text = "";

        // 进关后浮在画面中央上方一步操作提示，几秒后自己消失
        _tipText = MakeStretch("Tip", go.transform, 160, 160, 84, 140, 24,
                               new Color(0.98f, 0.93f, 0.62f), font);
        _tipText.alignment = TextAnchor.MiddleCenter;
        _tipText.lineSpacing = 1.3f;
        _tipText.text = "";
        _tipText.gameObject.SetActive(false);   // 只有 ShowTip 时才出现

        // 选关界面入场：标题、副标题、关卡列表、脚注错峰滑入
        _selectReveal = UiReveal.Attach(go);
        _selectReveal.Add(_titleText.rectTransform, new Vector2(0f, -30f), 0.02f, 0.42f);
        _selectReveal.Add(_subText.rectTransform, new Vector2(0f, -24f), 0.10f, 0.40f);
        _selectReveal.Add(_boardTagText.rectTransform, new Vector2(0f, -14f), 0.08f, 0.36f);
        _selectReveal.Add(_cardsRoot, new Vector2(0f, -22f), 0.16f, 0.46f);
        _selectReveal.Add(_footText.rectTransform, new Vector2(0f, 18f), 0.30f, 0.40f);
        _selectReveal.Add(_verText.rectTransform, new Vector2(0f, 10f), 0.34f, 0.40f);

        // 整屏转场黑幕：进关/回选关时从深色淡出
        var fgo = new GameObject("Fade");
        var frt = fgo.AddComponent<RectTransform>();
        frt.SetParent(go.transform, false);
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
        frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
        _fadeImg = fgo.AddComponent<Image>();
        _fadeImg.color = new Color(0.024f, 0.03f, 0.05f, 0f);
        _fadeImg.raycastTarget = false;
        fgo.SetActive(false);

        BuildResultPanel(go.transform);

        // 最上层：学习档案 · 监管台（默认隐藏，选关页按 T 打开）
        _report = LearningReport.Build(go.transform, font);
    }

    static Text MakeStretch(string name, Transform parent, float left, float right,
                            float top, float height, int fs, Color c, Font f)   // top: 距父顶多少（正数）
    {
        var go = new GameObject(name);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(0.5f, 1);          // 横向拉伸时用居中轴心，位置才不随父宽漂移
        rt.anchoredPosition = new Vector2(0, -top);
        rt.sizeDelta = new Vector2(-(left + right), height);
        var t = go.AddComponent<Text>();
        t.font = f; t.fontSize = fs; t.color = c;
        t.alignment = TextAnchor.UpperLeft;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>editmode 下 Destroy 延迟到帧末，测试永远看不到生效 —— 必须 DestroyImmediate</summary>
    static void Kill(GameObject go)
    {
        if (go == null) return;
#if UNITY_EDITOR
        if (!Application.isPlaying) { UnityEngine.Object.DestroyImmediate(go); return; }
#endif
        UnityEngine.Object.Destroy(go);
    }

    public void ShowSelect()
    {
        if (ScaleJourney.Active) ScaleJourney.ForceClose();
        if (Ui != null && !Ui.gameObject.activeSelf) Ui.gameObject.SetActive(true);
        if (Demo != null) Demo.Teardown();
        if (_demoRoot != null) { Kill(_demoRoot); _demoRoot = null; }
        Demo = null;
        CurrentIndex = -1;
        if (BootCam != null) BootCam.enabled = true;   // 回选关时把开场相机恢复，否则回来是黑屏

        var bg = Ui.transform.Find("SelectBg");
        if (bg != null) bg.gameObject.SetActive(true);
        if (_report != null) { _report.gameObject.SetActive(false); _reportClearArmed = false; _report.SetClearHint(false); }
        foreach (var t in new[] { _titleText, _subText, _boardTagText, _footText, _verText })
            if (t != null) t.gameObject.SetActive(true);
        if (_cardsRoot != null) _cardsRoot.gameObject.SetActive(true);
        if (_headerRule != null) _headerRule.gameObject.SetActive(true);

        // 关卡内的临时提示要一起收掉：它们不属于选关界面。
        // 不收的话按 B 回来会看到"左键拖动=移动配体""准备好就按数字进关"叠在关卡列表上。
        if (_toastText != null) { _toastText.text = ""; _toastUntil = 0f; }
        if (_tipText != null) { _tipText.text = ""; _tipText.gameObject.SetActive(false); _tipUntil = 0f; }

        int n = DockingLevels.All.Length;
        var bests = new string[n];
        var hasBest = new bool[n];
        for (int i = 0; i < n; i++)
        {
            var lv = DockingLevels.All[i];
            bests[i] = BestText(lv.Id);
            hasBest[i] = _best.ContainsKey(lv.Id);
        }
        if (_board != null) _board.Refresh(bests, hasBest);
        if (AnimEnv.On)
        {
            if (_selectReveal != null) _selectReveal.Play();
            StartFade(1f);
        }
        else if (_selectReveal != null) _selectReveal.SnapDone();
        Debug.Log("SELECT board n=" + (_board != null ? _board.Count : 0)
                  + " rect=" + _cardsRoot.rect.width.ToString("F0") + "x" + _cardsRoot.rect.height.ToString("F0")
                  + " active=" + _cardsRoot.gameObject.activeInHierarchy
                  + " best=[" + string.Join(", ", bests) + "]");
        Toast("准备好就按数字进关");
    }

    // ---------------- 进关 / 换关 ----------------

    public void StartLevel(int i)
    {
        var lv = DockingLevels.Get(i);
        if (lv == null) return;

        if (ScaleJourney.Active) ScaleJourney.ForceClose();
        if (Ui != null && !Ui.gameObject.activeSelf) Ui.gameObject.SetActive(true);

        // 旧关卡必须显式拆掉：DockingDemo.Build 造的相机/灯/分子/画布都是场景根物体，
        // 不在 _demoRoot 下面，只 Kill(_demoRoot) 清不掉（会累积出 3 个相机、3 份分子，
        // Camera.main 一直返回第 1 关那台，新关就只剩 UI）。
        if (Demo != null) Demo.Teardown();
        if (_demoRoot != null) { Kill(_demoRoot); _demoRoot = null; }
        Demo = null;
        if (_resultPanel != null) _resultPanel.SetActive(false);
        if (_report != null) { _report.gameObject.SetActive(false); _reportClearArmed = false; _report.SetClearHint(false); }
        CurrentIndex = i;

        var bg = Ui.transform.Find("SelectBg");
        if (bg != null) bg.gameObject.SetActive(false);
        foreach (var t in new[] { _titleText, _subText, _boardTagText, _footText, _verText })
            if (t != null) t.gameObject.SetActive(false);
        if (_cardsRoot != null) _cardsRoot.gameObject.SetActive(false);
        if (_headerRule != null) _headerRule.gameObject.SetActive(false);

        Debug.Log("STARTLEVEL begin " + lv.Id);
        _demoRoot = new GameObject("Level_" + lv.Id);
        Demo = _demoRoot.AddComponent<DockingDemo>();
        Demo.App = this;
        Demo.ProteinFile = lv.Pdb;
        Demo.LigandResName = lv.Ligand;
        Demo.LigandResSeq = lv.LigandSeq;
        Demo.LigandChain = lv.LigandChain;
        Demo.Tutorial = (i == 0);      // 第 1 关走三步引导
        Demo.Judged += OnJudged;
        Debug.Log("STARTLEVEL build " + lv.Pdb);
        Demo.Build(Application.streamingAssetsPath);
        Debug.Log("STARTLEVEL built");
        Debug.Log("STARTLEVEL applylevel");
        Demo.ApplyLevel(lv);
        Debug.Log("STARTLEVEL applied");

        // 头显里：选关画布一开始是屏幕空间的（那时还没有 rig 相机），进关后改挂到世界空间
        if (BootCam != null)
        {
            if (VrRig.XrPresent) VrRig.Attach(Demo.Cam);
            BootCam.enabled = false;   // 只关相机：它的子物体上挂着 GameApp，删了按键监听就没了
        }
        if (VrRig.WorldUiEnabled) RerigCanvas();

        Toast(lv.Briefing);
        DebugFlags.ApplyClean();   // -clean：换关后重建的 UI 再隐藏一次
        ShowTip(VrRig.XrPresent
            ? "右手扳机按住并拖动 = 抓住配体\n左手摇杆或转身 = 换视角\n把配体放进口袋、摆到晶体构象附近"
            : "左键拖动 = 移动配体\n右键拖动 = 转动视角\nShift+左键 = 转配体，滚轮推近，ENTER 判分", 7f);
        if (AnimEnv.On) StartFade(1f);
    }

    /// <summary>
    /// 「序章 · 尺度之旅」（v0.4）：启动即入，也可在选关页按 5 重看。关掉选关 UI / BootCam，把舞台交给它；
    /// 它自己在 Active 期间从 Update 手里接过热键，结束时回到 ShowSelect 或 StartLevel(1)。
    /// </summary>
    public void StartScaleJourney()
    {
        if (ScaleJourney.Active || CurrentIndex >= 0 || Demo != null) return;
        if (ReportOpen) HideReport();
        if (BootCam != null) BootCam.enabled = false;
        if (Ui != null) Ui.gameObject.SetActive(false);
        var go = new GameObject("ScaleJourney");
        var sj = go.AddComponent<ScaleJourney>();
        sj.Begin(this);
    }

    public void ShowTip(string text, float seconds)
    {
        if (DebugFlags.Clean) return;   // 出图模式不要居中大段提示
        if (_tipText == null) return;
        _tipText.text = text;
        _tipText.gameObject.SetActive(true);
        _tipUntil = Time.time + seconds;
    }

    public void NextLevel()
    {
        if (CurrentIndex < 0) { ShowSelect(); return; }
        if (CurrentIndex + 1 < DockingLevels.All.Length) StartLevel(CurrentIndex + 1);
        else { Toast("四关都走完了 —— 这就是全部内容"); ShowSelect(); }
    }

    void OnJudged(DockingDemo demo)
    {
        ShowResult(demo);
        var lv = demo.Level;
        if (lv == null) return;
        float rmsd = demo.Controller.Rmsd;

        // 学习档案：每按一次 ENTER 判分记一次提交（与"是否新纪录"无关）
        int att; att = _attempts.TryGetValue(lv.Id, out att) ? att + 1 : 1;
        _attempts[lv.Id] = att;
        _last[lv.Id] = rmsd;
        if (PersistBests)
        {
            PlayerPrefs.SetInt("handdock.att." + lv.Id, att);
            PlayerPrefs.SetFloat("handdock.last." + lv.Id, rmsd);
            PlayerPrefs.Save();
        }

        if (!_best.ContainsKey(lv.Id) || rmsd < _best[lv.Id])
        {
            _best[lv.Id] = rmsd;
            SaveBests();
            Toast("新纪录：RMSD " + rmsd.ToString("F2") + " Å" + (rmsd <= lv.Par ? "   达标 ✓" : ""));
        }
        else Toast("当前 RMSD " + rmsd.ToString("F2") + " Å    最好 " + _best[lv.Id].ToString("F2") + " Å");
    }

    // ---------------- 输入 ----------------

    void Update()
    {
        StepAnimation(Time.deltaTime);

        // 尺度之旅激活时，GameApp 的 1–4 / N / B / T / ESC 热键全部让位；
        // 它自己处理：点击/拖拽 → 下一个尺度，ESC → 跳过回选关。
        if (ScaleJourney.Active) { ScaleJourney.I.TickInput(); return; }

        // 学习档案 · 监管台（选关页按 T）：打开时吃掉所有热键，防止误进关
        if (_report != null && _report.gameObject.activeSelf)
        {
            if (KeyDown(KeyCode.T) || KeyDown(KeyCode.Escape)) { HideReport(); return; }
            if (KeyDown(KeyCode.X)) { ReportClearStep(); return; }
            return;
        }
        if (CurrentIndex < 0 && Demo == null && KeyDown(KeyCode.T)) { ShowReport(); return; }
        if (CurrentIndex < 0 && Demo == null && KeyDown(KeyCode.Alpha5)) { StartScaleJourney(); return; }

        // 结果面板打开时只认两个键，避免误触关卡热键
        if (_resultPanel != null && _resultPanel.activeSelf && Demo != null)
        {
            if (KeyDown(KeyCode.R)) { StartLevel(CurrentIndex); return; }
            if (KeyDown(KeyCode.N)) { NextLevel(); return; }
        }
        if (KeyDown(KeyCode.Alpha1) || KeyDown(KeyCode.Keypad1)) StartLevel(0);
        if (KeyDown(KeyCode.Alpha2) || KeyDown(KeyCode.Keypad2)) StartLevel(1);
        if (KeyDown(KeyCode.Alpha3) || KeyDown(KeyCode.Keypad3)) StartLevel(2);
        if (KeyDown(KeyCode.Alpha4) || KeyDown(KeyCode.Keypad4)) StartLevel(3);
        if (KeyDown(KeyCode.Escape) || KeyDown(KeyCode.Backspace)) { ShowSelect(); }
        if (KeyDown(KeyCode.N)) NextLevel();
        // Q 不再绑定"退出"：单手误触直接关掉应用太冒险，退出只走 Cmd+Q
        if (KeyDown(KeyCode.P)) SaveShot();
        if (KeyDown(KeyCode.C)) VrRig.Recenter();

        if (_toastText != null && _toastText.text.Length > 0 && Time.time > _toastUntil)
            _toastText.text = "";
        if (_tipText != null && _tipText.gameObject.activeSelf && Time.time > _tipUntil)
            _tipText.gameObject.SetActive(false);
    }

    // ---------------- 学习档案 · 监管台（T） ----------------

    public LearningReport Report { get { return _report; } }
    public bool ReportOpen { get { return _report != null && _report.gameObject.activeSelf; } }

    /// <summary>只在选关界面打开；每次打开都重新读内存里的最好成绩 / 提交次数。</summary>
    public void ShowReport()
    {
        if (_report == null || CurrentIndex >= 0 || Demo != null) return;
        _reportClearArmed = false;
        _report.SetClearHint(false);
        RefreshReport();
        _report.gameObject.SetActive(true);
    }

    public void HideReport()
    {
        if (_report != null) { _report.gameObject.SetActive(false); _report.SetClearHint(false); }
        _reportClearArmed = false;
    }

    public void RefreshReport()
    {
        if (_report == null) return;
        int n = DockingLevels.All.Length;
        var best = new float[n]; var has = new bool[n]; var att = new int[n]; var last = new float[n];
        for (int i = 0; i < n; i++)
        {
            var lv = DockingLevels.All[i];
            float v;
            has[i] = _best.TryGetValue(lv.Id, out v);
            if (has[i]) best[i] = v;
            int a;
            att[i] = _attempts.TryGetValue(lv.Id, out a) ? a : 0;
            float lvLast;
            last[i] = _last.TryGetValue(lv.Id, out lvLast) ? lvLast : 0f;
        }
        _report.Refresh(best, has, att, last);
    }

    /// <summary>X 连按两次才清空（第一次只上提示），避免演示时误删学习记录。</summary>
    public void ReportClearStep()
    {
        if (_report == null) return;
        if (!_reportClearArmed || Time.time > _reportClearUntil)
        {
            _reportClearArmed = true;
            _reportClearUntil = Time.time + 4f;
            _report.SetClearHint(true);
            return;
        }
        _reportClearArmed = false;
        _best.Clear(); _attempts.Clear(); _last.Clear();
        foreach (var lv in DockingLevels.All)
        {
            PlayerPrefs.DeleteKey("handdock.best." + lv.Id);
            PlayerPrefs.DeleteKey("handdock.att." + lv.Id);
            PlayerPrefs.DeleteKey("handdock.last." + lv.Id);
        }
        PlayerPrefs.Save();
        _report.SetClearHint(false);
        RefreshReport();
        Toast("学习记录已清空");
    }

    public int AttemptCount(string id) { int a; return _attempts.TryGetValue(id, out a) ? a : 0; }
    public float LastRmsd(string id) { float v; return _last.TryGetValue(id, out v) ? v : -1f; }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Debug.Log("AUTOSHOT done quit");
        Application.Quit();
#endif
    }

    public void SaveShot()
    {
        var dir = System.IO.Path.Combine(Application.persistentDataPath, "shots");
        System.IO.Directory.CreateDirectory(dir);
        string name = CurrentIndex >= 0 ? DockingLevels.Get(CurrentIndex).Id : "select";
        string path = System.IO.Path.Combine(dir, "HandDock_" + name + "_"
                       + System.DateTime.Now.ToString("HHmmss") + ".png");
        ScreenCapture.CaptureScreenshot(path);
        Toast("截图已存到 " + path);
    }

    // ---------------- 转场 / 面板动画 ----------------

    void StartFade(float from)
    {
        _fade = Mathf.Clamp01(from);
        _fadeTarget = 0f;
        if (_fadeImg != null)
        {
            _fadeImg.gameObject.SetActive(_fade > 0.001f);
            ApplyFade();
        }
    }

    void ApplyFade()
    {
        if (_fadeImg == null) return;
        var c = _fadeImg.color;
        c.a = _fade;
        _fadeImg.color = c;
    }

    public void StepAnimation(float dt)
    {
        if (dt <= 0f) return;
        if (_selectReveal != null) _selectReveal.Step(dt);
        if (_fade != _fadeTarget)
        {
            _fade = Mathf.MoveTowards(_fade, _fadeTarget, dt / 0.35f);
            ApplyFade();
        }
        if (_fade <= 0.001f && _fadeImg != null && _fadeImg.gameObject.activeSelf)
            _fadeImg.gameObject.SetActive(false);

        if (_resultPopActive && _resultGroup != null && _resultPanel != null)
        {
            _resultPopT += dt;
            float t = Mathf.Clamp01(_resultPopT / 0.30f);
            _resultGroup.alpha = Mathf.Clamp01(t * 2.2f);
            _resultPanel.transform.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, AnimEase.OutBack(t));
            if (t >= 1f)
            {
                _resultPopActive = false;
                _resultGroup.alpha = 1f;
                _resultPanel.transform.localScale = Vector3.one;
            }
        }
    }

    // ---------------- 小工具 ----------------

    void Toast(string s)
    {
        if (DebugFlags.Clean) return;   // 出图模式：右上角提示也关掉
        if (_toastText == null) return;
        _toastText.text = s;
        _toastUntil = Time.time + 3.2f;
    }

    public string BestText(string id)
    {
        float v;
        return _best.TryGetValue(id, out v) ? "最佳 " + v.ToString("F2") + " Å" : "未挑战";
    }

    void LoadBests()
    {
        foreach (var lv in DockingLevels.All)
        {
            string k = "handdock.best." + lv.Id;
            if (PlayerPrefs.HasKey(k)) _best[lv.Id] = PlayerPrefs.GetFloat(k);
            string ka = "handdock.att." + lv.Id;
            if (PlayerPrefs.HasKey(ka)) _attempts[lv.Id] = PlayerPrefs.GetInt(ka);
            string kl = "handdock.last." + lv.Id;
            if (PlayerPrefs.HasKey(kl)) _last[lv.Id] = PlayerPrefs.GetFloat(kl);
        }
    }

    void SaveBests()
    {
        if (!PersistBests) return;
        foreach (var kv in _best) PlayerPrefs.SetFloat("handdock.best." + kv.Key, kv.Value);
        PlayerPrefs.Save();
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

    /// <summary>anchor 决定贴着哪个角：左上 (0,1) / 右上 (1,1)</summary>
    static Text Make(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size,
                     int fs, Color c, Font f)
    {
        var pivot = anchor;              // 贴角 = 轴心在同一角，pos 才是"离那个角多远"
        var go = new GameObject(name);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        var t = go.AddComponent<Text>();
        t.font = f; t.fontSize = fs; t.color = c;
        t.alignment = TextAnchor.UpperLeft;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    // ---------------- 自截（验证 player 运行时） ----------------
    static bool HasArg(string a)
    {
        foreach (var x in System.Environment.GetCommandLineArgs()) if (x == a) return true;
        return false;
    }

    /// <summary>
    /// 播放器级自测：进第 1 关 → 按 B 的等价路径 ShowSelect() → 再进关。
    /// 每步截图 + 断言 UI 父链还活着，用来守住"按 B 全黑"那个回归。
    /// 用法：UnityMolVR -selftest-back
    /// </summary>
    System.Collections.IEnumerator SelfTestBack()
    {
        _selfTestFail = 0;

        yield return new WaitForSeconds(1.5f);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot("/tmp/back_0_select.png");

        StartLevel(0);
        yield return new WaitForSeconds(2.5f);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot("/tmp/back_1_level.png");
        Chk(Demo != null, "进关成功", Demo != null ? Demo.Level.Id : "null");
        Chk(Ui != null && Ui.gameObject.activeInHierarchy, "进关后 AppUI 父链仍激活");

        // 走用户按 B 的那条路径
        ShowSelect();
        yield return new WaitForSeconds(1.2f);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot("/tmp/back_2_select_again.png");

        Chk(gameObject.activeInHierarchy, "按 B 后 HandDock 根物体仍激活（否则按键监听全没了）");
        Chk(Ui != null && Ui.gameObject.activeInHierarchy, "按 B 后 AppUI 画布仍激活（否则整屏黑）");
        var cards = Ui != null ? Ui.transform.Find("Cards") : null;
        Chk(cards != null && cards.gameObject.activeInHierarchy, "按 B 后关卡列表可见");
        var cg = cards != null ? cards.GetComponent<CanvasGroup>() : null;
        Chk(cg == null || cg.alpha > 0.99f, "按 B 后关卡列表不透明",
            cg != null ? cg.alpha.ToString("F2") : "no group");
        Chk(Demo == null, "按 B 后关卡已清空");

        // 再进一次，确认没有把状态弄坏
        StartLevel(1);
        yield return new WaitForSeconds(2.5f);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot("/tmp/back_3_level2.png");
        Chk(Demo != null && Demo.Level.Id == "EGFR", "按 B 后还能再进关",
            Demo != null ? Demo.Level.Id : "null");

        Debug.Log("SELFTEST RESULT " + (_selfTestFail == 0 ? "PASS" : "FAIL(" + _selfTestFail + ")"));
        yield return new WaitForSeconds(0.5f);
        Application.Quit();
    }

    System.Collections.IEnumerator AutoShot()
    {
        Debug.Log("AUTOSHOT step1");
        yield return new WaitForSeconds(2.0f);
        ScreenCapture.CaptureScreenshot("/tmp/player_select.png");
        yield return new WaitForSeconds(1.0f);
        Debug.Log("AUTOSHOT step2 level0");
        StartLevel(0);
        yield return new WaitForSeconds(3.0f);
        ScreenCapture.CaptureScreenshot("/tmp/player_level1.png");
        yield return new WaitForSeconds(1.5f);
        Debug.Log("AUTOSHOT done quit");
        Application.Quit();
    }

    // ---------------- 判分结果面板 ----------------

    void BuildResultPanel(Transform parent)
    {
        var go = new GameObject("ResultPanel");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(760, 400);
        rt.anchoredPosition = Vector2.zero;
        var bg = go.AddComponent<Image>();
        bg.color = new Color(0.03f, 0.045f, 0.07f, 0.94f);
        UiSkin.Skin(go, new Color(0.38f, 0.56f, 0.86f, 0.50f), 1.6f, true, 0.60f, 5f);
        _resultGroup = go.AddComponent<CanvasGroup>();

        Font font = UiFont.Get();
        _resultTitle = MakeStretch("RTitle", go.transform, 40, 40, 34, 64, 34, new Color(0.95f, 0.97f, 1f), font);
        _resultTitle.alignment = TextAnchor.MiddleLeft;
        _resultNums = MakeStretch("RNums", go.transform, 40, 40, 112, 44, 24, new Color(0.72f, 0.83f, 0.95f), font);
        _resultNums.alignment = TextAnchor.MiddleLeft;
        _resultDiag = MakeStretch("RDiag", go.transform, 40, 40, 168, 128, 20, new Color(0.95f, 0.85f, 0.6f), font);
        _resultDiag.alignment = TextAnchor.UpperLeft;
        _resultDiag.lineSpacing = 1.25f;
        _resultHint = MakeStretch("RHint", go.transform, 40, 40, 306, 30, 17, new Color(0.5f, 0.62f, 0.78f), font);
        _resultHint.alignment = TextAnchor.MiddleLeft;
        _resultHint.text = "键盘 R / N 也可以";

        MakeButton("BtnRetry", go.transform, "再来一次", new Vector2(-160, -148), new Vector2(280, 58), font,
                   new Color(0.20f, 0.34f, 0.55f), () => StartLevel(CurrentIndex));
        MakeButton("BtnNext", go.transform, "下一关", new Vector2(160, -148), new Vector2(280, 58), font,
                   new Color(0.16f, 0.48f, 0.36f), () => NextLevel());
        go.SetActive(false);
        _resultPanel = go;
    }

    void RerigCanvas() { VrRig.AttachCanvas(Ui, 1200f, 675f, 0.0013f); }

    public void ShowResult(DockingDemo demo)
    {
        if (_resultPanel == null) return;
        var lv = demo.Level;
        var c = demo.Controller;
        float rmsd = c.Rmsd, score = c.CurrentScore;
        bool pass = lv != null && rmsd <= lv.Par;

        _resultTitle.text = pass ? "达标 ✓" : "差一点";
        _resultTitle.color = pass ? new Color(0.5f, 0.95f, 0.62f) : new Color(1f, 0.78f, 0.45f);
        _resultNums.text = $"RMSD {rmsd:F2} Å    优秀线 {(lv != null ? lv.Par : 2f):F2} Å    分数 {score:F2}";

        var off = c.TranslationOffset;
        float ang = Quaternion.Angle(c.LigandRotation, Quaternion.identity);
        string axis = AxesOf(c.LigandRotation);
        _resultDiag.text = pass
            ? "位置偏差只剩 " + off.magnitude.ToString("F2") + " Å，朝向偏差 " + ang.ToString("F0") + "°。\n这个位姿可以直接作为精修初值。"
            : "位置偏差 " + off.magnitude.ToString("F2") + " Å（" + DirText(off) + "）\n朝向偏差 " + ang.ToString("F0") + "°" + axis + "\n先把它推回口袋中心，再转正——分数低不等于摆对，先看接触。";
        if (AnimEnv.On && _resultGroup != null)
        {
            _resultPopT = 0f;
            _resultPopActive = true;
            _resultGroup.alpha = 0f;
            _resultPanel.transform.localScale = Vector3.one * 0.92f;
        }
        else if (_resultGroup != null)
        {
            _resultPopActive = false;
            _resultGroup.alpha = 1f;
            _resultPanel.transform.localScale = Vector3.one;
        }
        _resultPanel.SetActive(true);
    }

    /// <summary>结果面板上的按钮：一块底色 + 居中文案，点中居中触发。锚点固定居中。</summary>
    Button MakeButton(string name, Transform parent, string label, Vector2 pos, Vector2 size, Font font, Color tint, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var img = go.AddComponent<Image>();
        img.color = tint;
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var cb = btn.colors;
        cb.normalColor = tint;
        cb.highlightedColor = new Color(tint.r + 0.18f, tint.g + 0.24f, tint.b + 0.26f, 1f);
        cb.pressedColor = new Color(tint.r * 0.7f, tint.g * 0.7f, tint.b * 0.7f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(onClick);

        var text = Make("Label", go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size, 26,
                        new Color(0.97f, 0.99f, 1f), font);
        text.text = label;
        text.alignment = TextAnchor.MiddleCenter;
        return btn;
    }

    static string DirText(Vector3 d)
    {
        if (d.magnitude < 0.05f) return "基本重合";
        string s = "";
        s += d.x >= 0 ? "X+" : "X−"; s += Mathf.Abs(d.x).ToString("F1");
        s += d.y >= 0 ? " / Y+" : " / Y−"; s += Mathf.Abs(d.y).ToString("F1");
        s += d.z >= 0 ? " / Z+" : " / Z−"; s += Mathf.Abs(d.z).ToString("F1");
        return s;
    }

    static string AxesOf(Quaternion q)
    {
        var e = q.eulerAngles;
        float x = Mathf.DeltaAngle(0, e.x), y = Mathf.DeltaAngle(0, e.y), z = Mathf.DeltaAngle(0, e.z);
        float ax = Mathf.Abs(x), ay = Mathf.Abs(y), az = Mathf.Abs(z);
        if (ax >= ay && ax >= az) return "（主要绕 X 轴）";
        if (ay >= ax && ay >= az) return "（主要绕竖轴）";
        return "（主要绕 Z 轴）";
    }

}

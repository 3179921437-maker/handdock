using System.Text;
using UnityEngine;
using UnityEngine.UI;

// 「序章 · 尺度之旅」自检（v0.4）：
// 启动即入（真 Play）→ 一个可交互 3D 场景 → 点发光的目标（点偏不前进）→
// 镜头 dive → reveal 下一个尺度 → … → 第 5 站 → 进入选关。
// 另验：ESC 随时跳过 / 动画中途吃掉点击 / 无模型资源时 primitive 兜底。
// 用法：-executeMethod ScaleJourneyTest.Run
public static class ScaleJourneyTest
{
    static readonly StringBuilder L = new StringBuilder();
    static int _fail;
    static int _layoutBad;

    static void Check(bool ok, string what, string detail = "")
    {
        if (!ok) _fail++;
        L.AppendLine((ok ? "  PASS  " : "  FAIL  ") + what
                     + (detail.Length > 0 ? "   [" + detail + "]" : ""));
    }

    static void Press(GameApp app, KeyCode k)
    {
        GameApp.KeyProbe = key => key == k;
        app.SendMessage("Update", SendMessageOptions.DontRequireReceiver);
        GameApp.KeyProbe = null;
    }

    static string Tag(int i) { return "阶段 " + i; }

    public static void Run()
    {
        L.Length = 0;
        _fail = 0;
        _layoutBad = 0;
        L.AppendLine("=== SCALE JOURNEY TEST (v0.4 interactive intro) ===");
        AnimEnv.Reset();
        AnimEnv.Force = false;
        GameApp.KeyProbe = null;
        ScaleJourney.DisableModelResources = false;
        GameApp.IntroForceInEditMode = false;

        var root = new GameObject("ScaleJourneyTestRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();
        Canvas.ForceUpdateCanvases();

        // ---------- 0. editmode 的 Boot 仍停在选关（开场只在真 Play 自动走） ----------
        Check(!ScaleJourney.Active, "editmode Boot 默认停在选关（开场只在 Play 自动播）");
        Check(app.CurrentIndex == -1 && app.Demo == null, "起始没进关");
        var foot = app.Ui.transform.Find("Foot");
        Check(foot != null && foot.GetComponent<Text>() != null
              && foot.GetComponent<Text>().text.Contains("5 重看序章"),
              "选关脚注：5 重看序章", foot != null ? foot.GetComponent<Text>().text : "null");

        // ---------- 1. 按 5 进入序章 ----------
        Press(app, KeyCode.Alpha5);
        var sj = ScaleJourney.I;
        Check(sj != null && ScaleJourney.Active, "按 5 进入「序章 · 尺度之旅」");
        if (sj == null) { Finish(root); return; }
        Check(app.CurrentIndex == -1 && app.Demo == null, "开场没有启动 DockingDemo 关卡");
        Check(app.BootCam == null || !app.BootCam.enabled, "BootCam 已让位");
        Check(app.Ui == null || !app.Ui.gameObject.activeInHierarchy, "GameApp 选关 UI 已隐藏");
        Check(sj.Canvas != null && sj.Canvas.renderMode == RenderMode.ScreenSpaceOverlay,
              "序章有自己的 Overlay Canvas");
        Check(sj.Cam != null && sj.Cam.CompareTag("MainCamera") && Camera.main == sj.Cam,
              "序章有自己的 MainCamera（Camera.main 指向它）");
        Check(sj.StageIndex == 0, "阶段 0", "stage=" + sj.StageIndex);
        Check(sj.StageRoot(0) != null && sj.StageRoot(0).activeInHierarchy, "阶段 0 的 3D 根物体激活");
        for (int i = 1; i < ScaleJourney.StageCount; i++)
            Check(sj.StageRoot(i) != null && !sj.StageRoot(i).activeInHierarchy, Tag(i) + " 的 3D 根物体隐藏");
        Check(sj.TitleText == "人体 · 找肺", "阶段 0 标题", sj.TitleText);
        Check(sj.RulerText.Contains("<color=#FFD166><b>~1.7 m</b></color>")
              && sj.RulerText.Contains("~10 μm") && sj.RulerText.Contains("Å"),
              "尺度尺一行，当前 ~1.7 m 高亮", sj.RulerText);
        Check(sj.PromptText == "点击 · 胸腔里的那对肺", "阶段 0 的点击指令", sj.PromptText);
        Check(sj.CaptionText.Contains("1.7 m"), "阶段 0 说明文案", sj.CaptionText);
        Check(sj.FeedbackText.Length == 0, "进入时没有反馈");
        Check(!sj.Transitioning, "batchmode 下瞬时到位（AnimEnv.On=false）");
        Check(sj.TargetRingVisible && sj.TargetRingSegments == 64, "有发光的目标光环（64 段）");
        Check(sj.TargetRingObject != null && sj.TargetRingObject.activeInHierarchy, "光环对象存在");
        Check(sj.TargetName == "肺", "阶段 0 可点目标=肺", sj.TargetName);
        CheckStageChrome(sj, 0);
        CheckModelStage0(sj);
        CheckModelStage1(sj);
        CheckScaleLayout(sj.Canvas, Tag(0));
        ReportLayout(Tag(0), sj.Canvas);

        // ---------- 2. 点偏不前进 / 点中前进 ----------
        Check(!sj.TryPickScreenPoint(new Vector2(2f, 2f)), "屏幕角落不算命中");
        Check(sj.StageIndex == 0, "点偏不前进");
        Check(sj.FeedbackText.Contains("没点中"), "点偏有重试提示", sj.FeedbackText);
        Check(!sj.ScreenIsOnTarget((Vector2)sj.TargetScreenPos + new Vector2(400f, 0f)), "离目标 400px 不算命中");
        Check(sj.ScreenIsOnTarget(sj.TargetScreenPos), "TargetScreenPos 在命中区里");
        Check(!sj.ScreenIsOnTarget(new Vector2(2f, 2f)), "角落不算命中");
        Check(sj.PickTarget(), "PickTarget() 接受");
        Check(sj.StageIndex == 1, "点中 → 阶段 1", "stage=" + sj.StageIndex);
        Check(!sj.Transitioning, "无动画时瞬时到下一尺度");
        Check(sj.TitleText == "肺 · 癌变起点", "阶段 1 标题", sj.TitleText);
        Check(sj.RulerText.Contains("<color=#FFD166><b>~10 cm</b></color>"), "阶段 1 高亮 ~10 cm");
        Check(sj.PromptText == "点击 · 肺里发光的结节", "阶段 1 的点击指令", sj.PromptText);
        Check(sj.StageRoot(1).activeInHierarchy && !sj.StageRoot(0).activeInHierarchy,
              "阶段 1 的 3D 根物体激活、阶段 0 隐藏");
        Check(sj.FeedbackText.Length == 0, "新阶段清空反馈");
        Check(sj.TargetName == "结节" && sj.TargetRingVisible, "阶段 1 目标是肺里的结节");
        CheckStageChrome(sj, 1);
        CheckModelStage1(sj);
        Check(FindDeep(sj.StageRoot(1).transform, "Tumor") != null, "阶段 1 有示意结节 Tumor");
        CheckScaleLayout(sj.Canvas, Tag(1));
        ReportLayout(Tag(1), sj.Canvas);

        // ---------- 3. 一路点到底：2 → 3 → 4 → 5 ----------
        string[] expectedTitles =
        {
            "细胞 · 生长信号", "膜上 EGFR", "ATP 口袋", "对接 · 1M17"
        };
        for (int i = 1; i < ScaleJourney.PickStageCount; i++)
        {
            if (!sj.PickTarget()) Check(false, Tag(i) + " PickTarget 返回 false");
            Check(sj.StageIndex == i + 1, "点中 → 阶段 " + (i + 1), "stage=" + sj.StageIndex);
            Check(sj.TitleText == expectedTitles[i - 1], "阶段 " + (i + 1) + " 标题",
                  sj.TitleText);
            Check(!sj.Transitioning, "无动画时瞬时到阶段 " + (i + 1));
            CheckStageChrome(sj, i + 1);
            CheckScaleLayout(sj.Canvas, Tag(i + 1));
            ReportLayout(Tag(i + 1), sj.Canvas);
        }

        Check(sj.StageIndex == 5, "走完 5 个点击阶段 → 第 5 站", "stage=" + sj.StageIndex);
        Check(sj.TitleText == "对接 · 1M17", "第 5 站标题", sj.TitleText);
        Check(sj.RulerText.Contains("<color=#FFD166><b>Å</b></color>"), "阶段 5 高亮 Å");
        Check(sj.PromptText == "把 erlotinib 摆进 ATP 口袋。", "阶段 5 引导语", sj.PromptText);
        Check(sj.EnterButton != null && sj.EnterButton.gameObject.activeInHierarchy
              && sj.EnterButtonLabel == "进入选关", "阶段 5 有「进入选关」按钮");
        Check(!sj.TargetRingVisible, "阶段 5 没有目标光环（不再答题）");
        Check(sj.TagText.Contains("06 / 06"), "阶段 5 页码 06 / 06", sj.TagText);
        Check(sj.FeedbackText.Length == 0, "阶段 5 无答对/答错反馈");
        Check(sj.StageRoot(5).GetComponentsInChildren<Renderer>(true).Length > 0, "阶段 5 有 3D（口袋）");
        CheckStageChrome(sj, 5);
        CheckScaleLayout(sj.Canvas, Tag(5));
        ReportLayout(Tag(5), sj.Canvas);

        Press(app, KeyCode.Alpha1);
        Check(sj.StageIndex == 5 && app.CurrentIndex == -1, "阶段 5 按数字键不会跳关");
        Press(app, KeyCode.Escape);
        Check(!ScaleJourney.Active && ScaleJourney.I == null, "ESC 回选关并销毁序章实例");
        Check(app.CurrentIndex == -1 && app.Demo == null, "ESC 后回到选关状态");
        Check(app.Ui != null && app.Ui.gameObject.activeInHierarchy, "ESC 后选关 UI 重新打开");
        Check(app.BootCam != null && app.BootCam.enabled, "ESC 后 BootCam 重新启用");
        Check(GameObject.Find("ScaleJourney") == null && GameObject.Find("ScaleCanvas") == null,
              "ESC 后序章的相机/画布对象已清掉");

        // ---------- 4. 重入 → 走到第 5 站 → Enter 进入选关 ----------
        Press(app, KeyCode.Alpha5);
        sj = ScaleJourney.I;
        Check(sj != null && sj.StageIndex == 0, "再次按 5 重入阶段 0");
        if (sj == null) { Finish(root); return; }

        for (int i = 0; i < ScaleJourney.PickStageCount; i++) sj.PickTarget();
        Check(sj.StageIndex == 5, "重入后点到底到第 5 站", "stage=" + sj.StageIndex);
        Press(app, KeyCode.Return);
        Check(!ScaleJourney.Active && ScaleJourney.I == null, "阶段 5 Enter 后序章结束");
        Check(app.CurrentIndex == -1, "Enter 之后不是直接进 EGFR 关，而是回选关", "idx=" + app.CurrentIndex);
        Check(app.Demo == null, "Enter 之后 Demo 为空（停在选关）");
        Check(app.Ui != null && app.Ui.gameObject.activeInHierarchy, "Enter 后选关 UI 可见");
        Check(app.BootCam != null && app.BootCam.enabled, "Enter 后 BootCam 启用");
        Check(GameObject.Find("ScaleCanvas") == null && GameObject.Find("ScaleCamera") == null,
              "序章相机/画布没有残留");
        Check(Object.FindObjectsOfType<ScaleJourney>().Length == 0, "场景里没有残留 ScaleJourney 组件");

        // 选关页的 1–4 仍然正常
        Press(app, KeyCode.Alpha1);
        Check(app.CurrentIndex == 0 && app.Demo != null, "开场走完后 1 键仍能进第 1 关");
        app.ShowSelect();
        Check(app.CurrentIndex == -1, "收尾 ShowSelect 正常");

        // ---------- 5. 动画：dive → reveal，中途吃输入 ----------
        AnimEnv.Force = true;
        Press(app, KeyCode.Alpha5);
        sj = ScaleJourney.I;
        Check(sj != null && sj.StageIndex == 0 && !sj.Transitioning,
              "AnimEnv.Force 时初始阶段仍即时到位");
        float z0 = sj.Cam.transform.position.z;
        Check(sj.PickTarget(), "AnimEnv.On 时 PickTarget=true");
        Check(sj.Transitioning && sj.StageIndex == 0, "Pick 之后先 dive，阶段还没换");
        sj.StepTransition(0.45f);
        Check(sj.Transitioning && sj.StageIndex == 0, "dive 进行中，还在阶段 0");
        Check(sj.Cam.transform.position.z > z0 + 0.05f, "dive 中段镜头朝目标推进",
              "z0=" + z0 + " zNow=" + sj.Cam.transform.position.z);
        Check(sj.Cam.fieldOfView < 36f, "dive 中段视野收窄", sj.Cam.fieldOfView.ToString("F1"));
        Check(!sj.TryPickScreenPoint(sj.TargetScreenPos), "dive 中点击无效（吃掉输入）");
        sj.StepTransition(0.5f);   // 0.95 > 0.9 → dive 结束，进 reveal
        Check(sj.StageIndex == 1, "dive 结束 → 阶段 1");
        Check(sj.Transitioning, "进入阶段 1 后 reveal 动画进行中");
        Check(!sj.TryPickScreenPoint(sj.TargetScreenPos), "reveal 中点击无效");
        sj.StepTransition(0.6f);
        Check(sj.Transitioning && sj.StageIndex == 1, "reveal 中段仍在阶段 1");
        sj.StepTransition(0.6f);
        Check(!sj.Transitioning, "1.15s 后 reveal 结束");
        Check(Mathf.Abs(sj.Cam.transform.position.z + 3.30f) < 0.01f
              && Mathf.Abs(sj.Cam.fieldOfView - 36f) < 0.01f
              && Mathf.Abs(sj.StageRoot(1).transform.localScale.x - 1f) < 0.01f,
              "reveal 结束相机/视野/阶段根比例都到位");
        Check(sj.PickTarget() && sj.Transitioning, "reveal 结束后可以继续 PickTarget");
        Press(app, KeyCode.Escape);
        Check(!ScaleJourney.Active && app.CurrentIndex == -1, "动画态 ESC 仍能回选关");
        AnimEnv.Force = false;
        AnimEnv.Reset();

        // ---------- 5b. 旋转/缩放后推进 → 新站默认视角必须复位 ----------
        // 回归：v0.4.0 的 reveal 只插值了机位没复位朝向；上一站拖转过视角时，
        // 下一站默认画面是空的，要滚一下滚轮（调 ApplyOrbit）才看得见。
        AnimEnv.Force = true;
        Press(app, KeyCode.Alpha5);
        sj = ScaleJourney.I;
        sj.SetOrbit(38f, -18f, 0.70f);
        Check(Quaternion.Angle(sj.Cam.transform.rotation, Quaternion.identity) > 5f,
              "5b 测试前置：视角确实被拖转了",
              Quaternion.Angle(sj.Cam.transform.rotation, Quaternion.identity).ToString("F1"));
        Check(sj.PickTarget() && sj.Transitioning, "5b 转视角后 PickTarget 正常");
        for (int i = 0; i < 8; i++) sj.StepTransition(0.5f);
        Check(sj.StageIndex == 1 && !sj.Transitioning, "5b 转视角后能走到第 1 站");
        Check(Quaternion.Angle(sj.Cam.transform.rotation, Quaternion.identity) < 0.5f,
              "5b 新站默认朝向已复位（不再是上一站拖转的角度）",
              Quaternion.Angle(sj.Cam.transform.rotation, Quaternion.identity).ToString("F1"));
        Vector3 ts5b = sj.Cam.WorldToScreenPoint(sj.TargetWorldPos);
        Check(ts5b.z > 0f && ts5b.x > 0f && ts5b.x < Screen.width && ts5b.y > 0f && ts5b.y < Screen.height,
              "5b 新站目标默认就在画面内",
              "ts=" + ts5b.x.ToString("F0") + "," + ts5b.y.ToString("F0") + " z=" + ts5b.z.ToString("F2"));
        Check(Mathf.Abs(sj.ZoomFactor - 1f) < 0.01f && Mathf.Abs(sj.OrbitYaw) < 0.01f
              && Mathf.Abs(sj.OrbitPitch) < 0.01f,
              "5b 新站的 yaw/pitch/zoom 回到基准值");
        Press(app, KeyCode.Escape);
        Check(!ScaleJourney.Active, "5b 收尾 ESC 回选关");
        AnimEnv.Force = false;
        AnimEnv.Reset();

        // ---------- 6. 无模型资源时：primitive 兜底不能报错 ----------
        ScaleJourney.DisableModelResources = true;
        Press(app, KeyCode.Alpha5);
        sj = ScaleJourney.I;
        Check(sj != null && sj.StageIndex == 0, "禁用真模型资源仍能进入阶段 0");
        if (sj != null)
        {
            for (int i = 0; i < ScaleJourney.PickStageCount; i++)
            {
                int rs = sj.StageRoot(i).GetComponentsInChildren<Renderer>(true).Length;
                Check(rs > 0, Tag(i) + " 无资源时走 primitive 兜底", "renderers=" + rs);
                Check(sj.StageRoot(i).transform.Find("Model_Scale_body") == null
                      && sj.StageRoot(i).transform.Find("Model_Scale_lung") == null,
                      Tag(i) + " 没有用到被禁用的真模型");
                Check(sj.PickTarget(), "兜底阶段 " + i + " PickTarget 返回 true");
            }
            Check(sj.StageIndex == 5 && !sj.Transitioning, "兜底路径能点到第 5 站对接");
            Check(sj.StageRoot(5).GetComponentsInChildren<Renderer>(true).Length > 0,
                  "兜底阶段 5 也有 3D（口袋）");
            Check(sj.EnterButton != null && sj.EnterButton.gameObject.activeInHierarchy,
                  "兜底路径第 5 站显示「进入选关」按钮");
            sj.EnterButton.onClick.Invoke();
            Check(!ScaleJourney.Active && app.CurrentIndex == -1 && app.Demo == null,
                  "兜底路径点按钮也能回到选关");
            app.ShowSelect();
        }
        ScaleJourney.DisableModelResources = false;
        AnimEnv.Reset();

        // ---------- 7. 真·启动即入：IntroForceInEditMode 下 Boot 直接进序章 ----------
        GameApp.IntroForceInEditMode = true;
        app.Boot();
        Canvas.ForceUpdateCanvases();
        Check(ScaleJourney.Active && ScaleJourney.I != null && ScaleJourney.I.StageIndex == 0,
              "IntroForceInEditMode 时 Boot 直接进入序章（启动即入）");
        if (ScaleJourney.Active)
        {
            Press(app, KeyCode.Escape);
            Check(!ScaleJourney.Active && app.CurrentIndex == -1 && app.Ui.gameObject.activeInHierarchy,
                  "从自动开场 ESC 能回选关");
        }
        GameApp.IntroForceInEditMode = false;

        L.AppendLine(_layoutBad == 0 ? "LAYOUT ok" : "LAYOUT bad=" + _layoutBad);
        Finish(root);
    }

    static void Finish(GameObject root)
    {
        GameApp.KeyProbe = null;
        ScaleJourney.DisableModelResources = false;
        AnimEnv.Reset();
        GameApp.IntroForceInEditMode = false;
        if (root != null) Object.DestroyImmediate(root);
        // Boot() 建的是场景根物体（不在测试 root 下），一并收掉，避免污染后面的测试。
        foreach (var n in new[] { "Boot Camera", "EventSystem" })
        {
            var g = GameObject.Find(n);
            if (g != null) Object.DestroyImmediate(g);
        }
        var pi = typeof(GameApp).GetProperty("I");
        if (pi != null) pi.SetValue(null, null);
        L.AppendLine(_fail == 0 && _layoutBad == 0
            ? "RESULT scalejourney=PASS"
            : "RESULT scalejourney=FAIL errors=" + _fail + " layout=" + _layoutBad);
        Debug.Log(L.ToString());
        System.Console.WriteLine(L.ToString());
    }

    // ---- 文案边界 / 真模型断言 ----
    static void CheckStageChrome(ScaleJourney sj, int index)
    {
        string tag = "阶段 " + index;
        Check(sj.ScopeText == "器官：真实解剖数据 · 细胞/膜：示意 · 分子：PDB 1M17 + erlotinib",
              tag + " 常驻口径一行", sj.ScopeText);
        Check(sj.SchematicVisible == (index == 2 || index == 3),
              tag + " 「示意」只在 2/3 显示", "visible=" + sj.SchematicVisible);
        bool note = index >= 3;
        Check((sj.MoleculeNoteText.Length > 0) == note,
              tag + " 1M17 边界说明只在 3/4/5 显示", sj.MoleculeNoteText);
        if (note)
            Check(sj.MoleculeNoteText == "1M17 = 野生型 kinase domain（671–998），不是全长、不是突变体",
                  tag + " 1M17 边界说明文案", sj.MoleculeNoteText);
        if (index == 2 || index == 3)
            Check(sj.SchematicText == "示意", tag + " 示意文案", sj.SchematicText);
        Check(sj.TagText.Contains((index + 1).ToString("00") + " / 06"), tag + " 页码", sj.TagText);
        Check(sj.PromptText.Length > 0, tag + " 有点击指令");
        bool wantRing = index < ScaleJourney.PickStageCount;
        Check(sj.TargetRingVisible == wantRing, tag + " 光环只在可点阶段显示",
              "visible=" + sj.TargetRingVisible);
        bool wantBtn = index == ScaleJourney.StageCount - 1;
        Check(sj.EnterButton != null
              && sj.EnterButton.gameObject.activeInHierarchy == wantBtn,
              tag + " 「进入选关」按钮只在第 5 站显示");
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            if (tr.name == name) return tr;
        return null;
    }

    static Bounds BoundsOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static void CheckModelStage0(ScaleJourney sj)
    {
        var bodyTr = FindDeep(sj.StageRoot(0).transform, "Model_Scale_body");
        var lungTr = FindDeep(sj.StageRoot(0).transform, "Model_Scale_lung");
        Check(bodyTr != null, "阶段 0 用真人体模型（Model_Scale_body）");
        Check(lungTr != null, "阶段 0 含真肺模型（Model_Scale_lung）");
        if (bodyTr == null || lungTr == null) return;
        Check(lungTr.IsChildOf(bodyTr), "阶段 0 的肺是 body 的子物体");
        Bounds bb = BoundsOf(bodyTr.gameObject), lb = BoundsOf(lungTr.gameObject);
        L.AppendLine("   model stage 0 bodyCenter=" + bb.center.ToString("F3") + " bodySize=" + bb.size.ToString("F3")
                     + " lungCenter=" + lb.center.ToString("F3") + " lungSize=" + lb.size.ToString("F3"));
        Check(Mathf.Abs(bb.size.y - 1.70f) < 0.02f, "阶段 0 人体包围盒高约 1.70m", bb.size.ToString("F3"));
        Check(Mathf.Abs(lb.center.x - bb.center.x) < 0.05f && Mathf.Abs(lb.center.z - bb.center.z) < 0.05f,
              "阶段 0 肺在 body 中矢面上（center x/z 对齐）", lb.center.ToString("F3"));
        Check(Mathf.Abs(lb.center.y - (bb.min.y + 1.299f)) < 0.06f,
              "阶段 0 肺中心在 body.min.y + 1.299m",
              "lungY=" + lb.center.y.ToString("F3") + " bodyMinY=" + bb.min.y.ToString("F3"));
        Check(Mathf.Abs(lb.size.y - 0.264f) < 0.03f, "阶段 0 肺高约 0.264m", lb.size.ToString("F3"));
        Check(HasEmission(lungTr), "阶段 0 肺模型材质带自发光高亮");
        Check(Mathf.Abs(sj.TargetWorldPos.y - lb.center.y) < 0.05f, "阶段 0 的可点目标就在肺上",
              sj.TargetWorldPos.ToString("F3") + " vs " + lb.center.ToString("F3"));
    }

    static bool HasEmission(Transform tr)
    {
        foreach (var r in tr.GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterial;
            if (m == null) continue;
            if (m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 0.05f) return true;
        }
        return false;
    }

    static void CheckModelStage1(ScaleJourney sj)
    {
        var lungTr = FindDeep(sj.StageRoot(1).transform, "Model_Scale_lung");
        Check(lungTr != null, "阶段 1 用真肺模型（Model_Scale_lung）");
        if (lungTr == null) return;
        Bounds lb = BoundsOf(lungTr.gameObject);
        L.AppendLine("   model stage 1 lungCenter=" + lb.center.ToString("F3") + " lungSize=" + lb.size.ToString("F3"));
        Check(FindDeep(sj.StageRoot(1).transform, "Model_Scale_body") == null, "阶段 1 不带人体模型");
        Check(Mathf.Abs(lb.size.y - 1.25f) < 0.03f, "阶段 1 肺模型的画面高度约 1.25", lb.size.ToString("F3"));
    }

    // ---- 版面检查：把 UiCheck 的规则用在尺度之旅 canvas 上 ----
    struct Box { public Rect r; public string name; }

    static void CheckScaleLayout(Canvas canvas, string tag)
    {
        Canvas.ForceUpdateCanvases();
        if (canvas == null) { Check(false, tag + " layout: canvas=null"); _layoutBad++; return; }
        var cr = canvas.GetComponent<RectTransform>();
        var half = cr.rect.size * 0.5f;
        var texts = canvas.GetComponentsInChildren<Text>(true);
        var boxes = new System.Collections.Generic.List<Box>();
        int nActive = 0;

        foreach (var t in texts)
        {
            if (!t.gameObject.activeInHierarchy) continue;
            nActive++;
            var rt = t.rectTransform;
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                var p = cr.InverseTransformPoint(c[i]);
                min = Vector2.Min(min, p); max = Vector2.Max(max, p);
            }
            var rect = new Rect(min, max - min);
            bool off = min.x < -half.x - 2 || min.y < -half.y - 2
                    || max.x > half.x + 2 || max.y > half.y + 2;
            // 与 UiCheck 同规则：preferredWidth 对 Wrap 文本是“不换行的自然宽”，不能作为溢出判据。
            bool spill = t.preferredHeight > rect.height + 2f;
            if (off || spill)
            {
                _layoutBad++;
                L.AppendLine("   FAIL LAYOUT " + tag + " " + t.name + " " + rect + " pref="
                             + t.preferredWidth.ToString("F0") + "x" + t.preferredHeight.ToString("F0")
                             + (off ? " OFF" : "") + (spill ? " SPILL" : ""));
            }

            float inkW = Mathf.Min(rect.width, t.preferredWidth);
            float inkX = t.alignment == TextAnchor.MiddleCenter ? rect.x + (rect.width - inkW) * 0.5f
                       : (t.alignment == TextAnchor.MiddleRight || t.alignment == TextAnchor.UpperRight
                          || t.alignment == TextAnchor.LowerRight)
                         ? rect.x + rect.width - inkW : rect.x;
            boxes.Add(new Box { r = new Rect(inkX, rect.y, inkW, rect.height), name = t.name });
        }

        for (int i = 0; i < boxes.Count; i++)
            for (int j = i + 1; j < boxes.Count; j++)
                if (boxes[i].r.Overlaps(boxes[j].r))
                {
                    _layoutBad++;
                    L.AppendLine("   FAIL LAYOUT " + tag + " overlap " + boxes[i].name + " x " + boxes[j].name);
                }

        Check(nActive >= 8, tag + " 版面有足够的文本", "texts=" + nActive);
    }

    static void ReportLayout(string tag, Canvas canvas)
    {
        Canvas.ForceUpdateCanvases();
        L.AppendLine("   canvas " + tag + " rect=" + canvas.GetComponent<RectTransform>().rect
                     + " scale=" + canvas.scaleFactor + " screen=" + Screen.width + "x" + Screen.height);
        var texts = canvas.GetComponentsInChildren<Text>(true);
        foreach (var t in texts)
        {
            if (!t.gameObject.activeInHierarchy) continue;
            L.AppendLine("   layout " + tag + " " + t.name + " prefH="
                         + t.preferredHeight.ToString("F0") + " prefW="
                         + t.preferredWidth.ToString("F0") + " h="
                         + t.rectTransform.rect.height.ToString("F0"));
        }
    }
}

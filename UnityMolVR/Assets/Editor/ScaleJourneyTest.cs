using System.Text;
using UnityEngine;
using UnityEngine.UI;

// 「尺度之旅」自检：按 5 进入 → 阶段 0 → 错题不前进 → 对题等继续 → ESC 回选关 →
// 走完 5 个答题站 + 第 5 站「对接」→ 交棒给 StartLevel(1)（EGFR / 1M17）。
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

    public static void Run()
    {
        L.Length = 0;
        _fail = 0;
        _layoutBad = 0;
        L.AppendLine("=== SCALE JOURNEY TEST ===");
        AnimEnv.Reset();
        AnimEnv.Force = false;
        GameApp.KeyProbe = null;
        ScaleJourney.DisableModelResources = false;

        var root = new GameObject("ScaleJourneyTestRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();
        Canvas.ForceUpdateCanvases();

        var foot = app.Ui.transform.Find("Foot");
        Check(foot != null && foot.GetComponent<Text>() != null
              && foot.GetComponent<Text>().text.Contains("5 尺度之旅"),
              "选关脚注有「5 尺度之旅」入口提示",
              foot != null ? foot.GetComponent<Text>().text : "null");
        Check(app.CurrentIndex == -1 && app.Demo == null, "起始停在选关界面");
        Check(!ScaleJourney.Active, "起始未激活尺度之旅");

        // ---------- 1. 按 5 进入 ----------
        Press(app, KeyCode.Alpha5);
        var sj = ScaleJourney.I;
        Check(sj != null && ScaleJourney.Active, "按 5 进入尺度之旅");
        if (sj == null) { Finish(root); return; }
        Check(app.CurrentIndex == -1 && app.Demo == null, "进入尺度之旅没有启动 DockingDemo 关卡");
        Check(app.BootCam == null || !app.BootCam.enabled, "BootCam 已让位");
        Check(app.Ui == null || !app.Ui.gameObject.activeInHierarchy, "GameApp 选关 UI 已隐藏");
        Check(sj.Canvas != null && sj.Canvas.renderMode == RenderMode.ScreenSpaceOverlay,
              "尺度之旅有自己的 Overlay Canvas");
        Check(sj.Cam != null && sj.Cam.CompareTag("MainCamera") && Camera.main == sj.Cam,
              "尺度之旅有自己的 MainCamera（Camera.main 指向它）");
        Check(sj.StageIndex == 0, "阶段 0 存在", "stage=" + sj.StageIndex);
        Check(sj.StageRoot(0) != null && sj.StageRoot(0).activeInHierarchy, "阶段 0 的 3D 根物体激活");
        for (int i = 1; i < ScaleJourney.StageCount; i++)
            Check(sj.StageRoot(i) != null && !sj.StageRoot(i).activeInHierarchy, "阶段 " + i + " 的 3D 根物体隐藏");
        Check(sj.TitleText == "人体 · 找肺", "阶段 0 标题=人体 · 找肺", sj.TitleText);
        Check(sj.RulerText.Contains("<color=#FFD166><b>~1.7 m</b></color>")
              && sj.RulerText.Contains("~10 μm") && sj.RulerText.Contains("Å"),
              "尺度尺一行，当前 ~1.7 m 高亮", sj.RulerText);
        Check(sj.QuestionText == "这种药要治肺里的肿瘤——先找到器官？", "阶段 0 问题文案", sj.QuestionText);
        Check(sj.OptionCount == 4, "阶段 0 有 4 个选项", sj.OptionCount.ToString());
        Check(sj.OptionText(0).EndsWith("心脏") && sj.OptionText(1).EndsWith("肺")
              && sj.OptionText(2).EndsWith("肝脏") && sj.OptionText(3).EndsWith("肾脏"),
              "阶段 0 选项文案 心脏/肺/肝脏/肾脏");
        Check(sj.FeedbackText.Length == 0, "进入时没有反馈");
        Check(!sj.AwaitingContinue && !sj.Transitioning, "batchmode 下瞬时到位（AnimEnv.On=false）");
        CheckStageChrome(sj, 0, "阶段 0");
        CheckModelStage0(sj);
        CheckModelStage1(sj);

        CheckScaleLayout(sj.Canvas, "阶段 0");
        ReportLayout("阶段 0", sj.Canvas);

        // ---------- 2. 错题不前进 / 1–4 不误进关 ----------
        Press(app, KeyCode.Alpha1);    // 心 → 错
        Check(sj.StageIndex == 0, "答错不前进", "stage=" + sj.StageIndex);
        Check(!sj.AwaitingContinue, "答错不进入等继续状态");
        Check(sj.FeedbackText.Contains("错：目标在肺，不是心／肝／肾。"),
              "答错有重试反馈", sj.FeedbackText);
        Check(app.CurrentIndex == -1 && app.Demo == null, "数字键 1 没有误进 HIV-PR 关");
        Press(app, KeyCode.Alpha4);    // 肾 → 也错
        Check(sj.StageIndex == 0 && !sj.AwaitingContinue && app.Demo == null,
              "数字键 4 仍只是答题，不误进 Spike 关");
        Press(app, KeyCode.N);
        Check(sj.StageIndex == 0 && ScaleJourney.Active && app.Demo == null,
              "N 键在被接管期间不触发 NextLevel");
        Press(app, KeyCode.T);
        Check(!app.ReportOpen, "T 键在被接管期间不打开学习档案");
        Press(app, KeyCode.Alpha3);    // 肝 → 仍错
        Check(sj.StageIndex == 0, "再次答错仍不前进");

        // ---------- 3. ESC 回选关 ----------
        Press(app, KeyCode.Escape);
        Check(!ScaleJourney.Active && ScaleJourney.I == null, "ESC 回选关并销毁尺度之旅实例");
        Check(app.CurrentIndex == -1 && app.Demo == null, "ESC 后回到选关状态");
        Check(app.Ui != null && app.Ui.gameObject.activeInHierarchy, "ESC 后选关 UI 重新打开");
        Check(app.BootCam != null && app.BootCam.enabled, "ESC 后 BootCam 重新启用");
        Check(GameObject.Find("ScaleJourney") == null && GameObject.Find("ScaleCanvas") == null,
              "ESC 后尺度之旅的相机/画布对象已清掉");
        var footAfter = app.Ui.transform.Find("Foot");
        Check(footAfter != null && footAfter.gameObject.activeInHierarchy, "ESC 后脚注仍在（选关界面完整）");

        // ---------- 4. 重入：错→对→继续 ----------
        Press(app, KeyCode.Alpha5);
        sj = ScaleJourney.I;
        Check(sj != null && sj.StageIndex == 0, "再次按 5 能重入阶段 0");
        if (sj == null) { Finish(root); return; }

        Press(app, KeyCode.Alpha1);    // 错
        Check(sj.StageIndex == 0 && sj.FeedbackText.Contains("错：目标在肺"), "重入后错答仍不前进并给反馈");
        Press(app, KeyCode.Alpha2);    // 肺 → 对
        Check(sj.AwaitingContinue, "答对后进入等待继续状态", "await=" + sj.AwaitingContinue);
        Check(sj.FeedbackText == "对！肺在胸腔，是气体交换器官。", "答对反馈出现", sj.FeedbackText);
        Check(sj.StageIndex == 0, "答对后尚未按继续，仍在阶段 0");
        Press(app, KeyCode.N);
        Check(sj.AwaitingContinue && sj.StageIndex == 0, "答对等待继续时 N 不切关");

        Press(app, KeyCode.Return);
        Check(sj.StageIndex == 1, "按 Enter 继续 → 阶段 1", "stage=" + sj.StageIndex);
        Check(!sj.AwaitingContinue && !sj.Transitioning, "继续后回到答题状态（无动画则瞬时）");
        Check(sj.TitleText == "肺 · 癌变起点", "阶段 1 标题=肺 · 癌变起点", sj.TitleText);
        Check(sj.RulerText.Contains("<color=#FFD166><b>~10 cm</b></color>"), "阶段 1 高亮 ~10 cm");
        Check(sj.OptionCount == 4, "阶段 1 有 4 个选项", sj.OptionCount.ToString());
        Check(sj.StageRoot(1).activeInHierarchy && !sj.StageRoot(0).activeInHierarchy,
              "阶段 1 的 3D 根物体激活、阶段 0 隐藏");
        Check(sj.QuestionText == "肺里发生癌变的主要是哪种细胞？" && sj.OptionText(0).EndsWith("上皮细胞")
              && sj.OptionText(3).EndsWith("平滑肌细胞"),
              "阶段 1 问题/选项文案");
        Check(sj.FeedbackText.Length == 0, "新阶段清空反馈");
        CheckStageChrome(sj, 1, "阶段 1");
        CheckModelStage1(sj);
        CheckScaleLayout(sj.Canvas, "阶段 1");
        ReportLayout("阶段 1", sj.Canvas);

        // ---------- 5. 阶段 1：鼠标点击选项 ----------
        var btn0 = sj.OptionButton(0);
        Check(btn0 != null && btn0.onClick != null, "阶段 1 选项 0 有可点击 Button");
        if (btn0 != null) btn0.onClick.Invoke();   // 上皮细胞 → 对
        Check(sj.AwaitingContinue, "鼠标点击正确选项也算答对（鼠标可点）");
        Press(app, KeyCode.Space);
        Check(sj.StageIndex == 2 && sj.TitleText == "细胞 · 生长信号",
              "按空格继续 → 阶段 2 细胞 · 生长信号", sj.TitleText);
        Check(sj.RulerText.Contains("<color=#FFD166><b>~10 μm</b></color>"), "阶段 2 高亮 ~10 μm");
        Check(sj.OptionCount == 3 && sj.OptionText(0).Contains("EGFR"), "阶段 2 选项含 EGFR");
        CheckStageChrome(sj, 2, "阶段 2");
        CheckScaleLayout(sj.Canvas, "阶段 2");
        ReportLayout("阶段 2", sj.Canvas);

        // ---------- 6. 阶段 2：错→对→Enter ----------
        Press(app, KeyCode.Alpha3);    // 胃蛋白酶 → 错
        Check(sj.StageIndex == 2 && sj.FeedbackText.Contains("错：是 EGFR"), "阶段 2 错答不前进");
        Press(app, KeyCode.Alpha1);    // EGFR → 对
        Check(sj.AwaitingContinue, "阶段 2 答对等继续");
        Check(sj.FeedbackText == "对！EGFR 在膜上，把信号传进细胞。", "阶段 2 答对反馈", sj.FeedbackText);
        Press(app, KeyCode.Return);
        Check(sj.StageIndex == 3 && sj.TitleText == "膜上 EGFR", "→ 阶段 3 膜上 EGFR", sj.TitleText);
        Check(sj.RulerText.Contains("<color=#FFD166><b>~100 nm</b></color>"), "阶段 3 高亮 ~100 nm");
        Check(sj.OptionCount == 3 && sj.OptionText(2).Contains("酪氨酸激酶区"),
              "阶段 3 题面为 EGFR 三段");
        Check(sj.QuestionText == "EGFR 的哪一段负责把 ATP 的磷酸基团转给底物？", "阶段 3 问题文案");
        CheckStageChrome(sj, 3, "阶段 3");
        CheckScaleLayout(sj.Canvas, "阶段 3");
        ReportLayout("阶段 3", sj.Canvas);

        // ---------- 7. 阶段 3 → 4 ----------
        Press(app, KeyCode.Alpha3);    // 胞内酪氨酸激酶区 → 对
        Check(sj.AwaitingContinue, "阶段 3 答对等继续");
        Press(app, KeyCode.Return);
        Check(sj.StageIndex == 4 && sj.TitleText == "ATP 口袋", "→ 阶段 4 ATP 口袋", sj.TitleText);
        Check(sj.RulerText.Contains("<color=#FFD166><b>~2 nm</b></color>"), "阶段 4 高亮 ~2 nm");
        Check(sj.OptionCount == 3 && sj.OptionText(0).EndsWith("ATP 口袋·铰链区")
              && sj.OptionText(1).EndsWith("DNA 双螺旋") && sj.OptionText(2).EndsWith("脂双层表面"),
              "阶段 4 选项 1 是 ATP 口袋·铰链区");
        Check(sj.FeedbackText.Length == 0, "阶段 4 新阶段无反馈");
        CheckStageChrome(sj, 4, "阶段 4");
        CheckScaleLayout(sj.Canvas, "阶段 4");
        ReportLayout("阶段 4", sj.Canvas);

        // ---------- 8. 最后一题 → 第 5 站「对接」→ 交给 EGFR 关 ----------
        Press(app, KeyCode.Alpha1);    // ATP 口袋 → 对
        Check(sj.AwaitingContinue && sj.FeedbackText.Contains("Met769"), "阶段 4 答对反馈提到 Met769",
              sj.FeedbackText);
        Check(app.CurrentIndex == -1, "最后继续之前仍在尺度之旅");
        Press(app, KeyCode.Space);
        Check(sj.StageIndex == 5 && sj.TitleText == "对接 · 1M17", "答完 5 题 → 第 5 站对接", sj.TitleText);
        Check(sj.RulerText.Contains("<color=#FFD166><b>Å</b></color>"), "阶段 5 高亮 Å");
        Check(sj.QuestionText == "把 erlotinib 摆进 ATP 口袋。", "阶段 5 引导语", sj.QuestionText);
        Check(sj.OptionCount == 0, "阶段 5 没有选项（不答题）");
        Check(sj.OptionButton(0) != null && !sj.OptionButton(0).gameObject.activeInHierarchy,
              "阶段 5 的选项按钮隐藏");
        Check(sj.EnterButton != null && sj.EnterButton.gameObject.activeInHierarchy
              && sj.EnterButtonText == "进入 EGFR 关", "阶段 5 有「进入 EGFR 关」按钮");
        Check(sj.FeedbackText.Length == 0 && !sj.AwaitingContinue, "阶段 5 没有答对/答错反馈");
        Check(sj.TagText.Contains("06 / 06"), "阶段 5 页码 06 / 06", sj.TagText);
        CheckStageChrome(sj, 5, "阶段 5");
        CheckScaleLayout(sj.Canvas, "阶段 5");
        ReportLayout("阶段 5", sj.Canvas);
        Press(app, KeyCode.Alpha1);
        Check(sj.StageIndex == 5 && !sj.AwaitingContinue && app.CurrentIndex == -1,
              "阶段 5 按数字键不会答题/跳关");
        Press(app, KeyCode.Return);
        Check(!ScaleJourney.Active && ScaleJourney.I == null, "阶段 5 Enter 后尺度之旅实例结束");
        Check(app.CurrentIndex == 1, "最后进入 EGFR 关（CurrentIndex=1）", app.CurrentIndex.ToString());
        Check(app.Demo != null && app.Demo.Level != null && app.Demo.Level.Id == "EGFR",
              "Demo 是 EGFR 关", app.Demo != null && app.Demo.Level != null ? app.Demo.Level.Id : "null");
        Check(app.Demo != null && app.Demo.Level != null && app.Demo.Level.Pdb == "1M17.pdb",
              "EGFR 关用 1M17");
        Check(app.Demo != null && app.Demo.Cam != null && app.Demo.Cam.enabled, "EGFR 关卡相机启用");
        Check(app.Ui != null && app.Ui.gameObject.activeInHierarchy, "EGFR 关 GameApp UI 可见");
        Check(GameObject.Find("ScaleCanvas") == null && GameObject.Find("ScaleCamera") == null,
              "尺度之旅相机/画布没有残留");
        Check(Object.FindObjectsOfType<ScaleJourney>().Length == 0, "场景里没有残留 ScaleJourney 组件");

        // ---------- 9. 收尾：回选关，清掉测试根 ----------
        app.ShowSelect();
        Check(app.CurrentIndex == -1 && app.Demo == null, "收尾 ShowSelect 正常");
        Check(AnimEnv.On == false, "AnimEnv.Force 仍未开启（batchmode 瞬时）");

        // ---------- 10. 动画开启时：1.5s 转场真的在推相机 / 期间吃掉输入 ----------
        AnimEnv.Force = true;
        Press(app, KeyCode.Alpha5);
        sj = ScaleJourney.I;
        Check(sj != null && sj.StageIndex == 0 && !sj.Transitioning,
              "AnimEnv.Force 时初始阶段仍即时到位");
        Press(app, KeyCode.Alpha2);   // 阶段 0 答对
        Press(app, KeyCode.Return);   // 进阶段 1 → 开转场
        Check(sj != null && sj.Transitioning && sj.StageIndex == 1,
              "进入阶段 1 时开始 1.5s 转场");
        float z0 = sj.Cam.transform.position.z;
        Press(app, KeyCode.Alpha1);   // 转场中按键应被吃掉
        Check(!sj.AwaitingContinue, "转场中按键不推进答题");
        sj.StepTransition(0.75f);
        float zHalf = sj.Cam.transform.position.z;
        Check(sj.Transitioning && zHalf > z0 + 0.01f && zHalf < -3.30f,
              "转场中段相机朝 -3.30 推近", "z0=" + z0 + " zHalf=" + zHalf);
        sj.StepTransition(0.8f);
        Check(!sj.Transitioning, "1.55s 后转场结束");
        Check(Mathf.Abs(sj.Cam.transform.position.z + 3.30f) < 0.01f
              && Mathf.Abs(sj.Cam.fieldOfView - 36f) < 0.01f
              && Mathf.Abs(sj.StageRoot(1).transform.localScale.x - 1f) < 0.01f,
              "转场结束相机/视野/阶段根比例都到位");
        Press(app, KeyCode.Alpha1);   // 阶段 1 正确 → 现在应正常答题
        Check(sj.AwaitingContinue, "转场结束后输入恢复");
        Press(app, KeyCode.Escape);   // 直接离开，不动 EGFR
        Check(!ScaleJourney.Active && app.CurrentIndex == -1, "动画态 ESC 仍能回选关");
        AnimEnv.Force = false;
        AnimEnv.Reset();

        // ---------- 11. 无模型资源时：primitive 兜底不能报错 ----------
        ScaleJourney.DisableModelResources = true;
        Press(app, KeyCode.Alpha5);
        sj = ScaleJourney.I;
        Check(sj != null && sj.StageIndex == 0, "禁用真模型资源仍能进入阶段 0");
        if (sj != null)
        {
            int[] ans = { 1, 0, 0, 2, 0 };
            for (int i = 0; i < ScaleJourney.QuestionStageCount; i++)
            {
                int rs = sj.StageRoot(i).GetComponentsInChildren<Renderer>(true).Length;
                Check(rs > 0, "阶段 " + i + " 无资源时走 primitive 兜底", "renderers=" + rs);
                Check(sj.StageRoot(i).transform.Find("Model_Scale_body") == null
                      && sj.StageRoot(i).transform.Find("Model_Scale_lung") == null,
                      "阶段 " + i + " 没有用到被禁用的真模型");
                Check(sj.Answer(ans[i]), "兜底阶段 " + i + " Answer 返回 true");
                Check(sj.Continue(), "兜底阶段 " + i + " Continue 返回 true");
            }
            Check(sj.StageIndex == 5 && !sj.AwaitingContinue, "兜底路径能答到第 5 站对接");
            Check(sj.StageRoot(5).GetComponentsInChildren<Renderer>(true).Length > 0,
                  "兜底阶段 5 也有 3D（口袋）");
            Check(sj.OptionCount == 0 && sj.EnterButton != null
                  && sj.EnterButton.gameObject.activeInHierarchy,
                  "兜底路径第 5 站显示「进入 EGFR 关」按钮");
            sj.EnterButton.onClick.Invoke();    // 鼠标点击按钮这条路径也验一次
            Check(!ScaleJourney.Active && app.CurrentIndex == 1 && app.Demo != null,
                  "兜底路径点按钮也能进入 EGFR 关");
            app.ShowSelect();
        }
        ScaleJourney.DisableModelResources = false;
        AnimEnv.Reset();

        L.AppendLine(_layoutBad == 0 ? "LAYOUT ok" : "LAYOUT bad=" + _layoutBad);
        Finish(root);
    }

    static void Finish(GameObject root)
    {
        GameApp.KeyProbe = null;
        ScaleJourney.DisableModelResources = false;
        AnimEnv.Reset();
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
    static void CheckStageChrome(ScaleJourney sj, int index, string tag)
    {
        Check(sj.ScopeText == "器官：真实解剖数据 · 细胞/膜：示意 · 分子：PDB 1M17 + erlotinib",
              tag + " 常驻口径一行", sj.ScopeText);
        Check(sj.SchematicVisible == (index == 2 || index == 3),
              tag + " 「示意」角标只在 2/3 显示", "visible=" + sj.SchematicVisible);
        bool note = index >= 3;
        Check((sj.MoleculeNoteText.Length > 0) == note,
              tag + " 1M17 边界说明只在 3/4/5 显示", sj.MoleculeNoteText);
        if (note)
            Check(sj.MoleculeNoteText == "1M17 = 野生型 kinase domain（671–998），不是全长、不是突变体",
                  tag + " 1M17 边界说明文案", sj.MoleculeNoteText);
        if (index == 2 || index == 3)
            Check(sj.SchematicText == "示意", tag + " 示意角标文案", sj.SchematicText);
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

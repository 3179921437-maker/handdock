using System.Text;
using UnityEngine;
using UnityEngine.UI;

// 选关任务板自检：结构 / 文案 / 颜色 / 重入 / 成绩刷新。
// 用法：-executeMethod SelectScreenTest.Run
public static class SelectScreenTest
{
    static readonly StringBuilder L = new StringBuilder();
    static int _fail;

    static void Check(bool ok, string what, string detail = "")
    {
        if (!ok) _fail++;
        L.AppendLine((ok ? "  PASS  " : "  FAIL  ") + what
                     + (detail.Length > 0 ? "   [" + detail + "]" : ""));
    }

    static bool Close(Color a, Color b)
    {
        return Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f
               && Mathf.Abs(a.b - b.b) < 0.01f && Mathf.Abs(a.a - b.a) < 0.01f;
    }

    public static void Run()
    {
        L.AppendLine("=== SELECT SCREEN TEST ===");
        AnimEnv.Reset();
        AnimEnv.Force = false;

        var root = new GameObject("SelectScreenRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();
        Canvas.ForceUpdateCanvases();

        // 既有契约仍在：这些名字 + CanvasGroup 由 AnimTest / LevelSwitchTest 直接读
        var title = app.Ui.transform.Find("Title");
        var sub = app.Ui.transform.Find("Sub");
        var foot = app.Ui.transform.Find("Foot");
        var fade = app.Ui.transform.Find("Fade");
        Check(title != null && sub != null && foot != null && fade != null,
              "Title / Sub / Foot / Fade 仍在");

        var cards = app.Ui.transform.Find("Cards") as RectTransform;
        Check(cards != null && cards.gameObject.activeInHierarchy, "Cards 存在且激活");
        if (cards == null) { Finish(); return; }
        var cg = cards.GetComponent<CanvasGroup>();
        Check(cg != null && cg.alpha > 0.99f, "Cards 带 CanvasGroup 且不透明",
              cg != null ? cg.alpha.ToString("F3") : "null");

        var board = cards.GetComponent<SelectBoard>();
        Check(board != null, "Cards 上挂了 SelectBoard");
        if (board == null) { Finish(); return; }
        Check(board.Count == DockingLevels.All.Length && board.Count == 4,
              "任务板生成四张卡", "count=" + board.Count);
        Check(cards.childCount == 4, "Cards 下正好 4 张卡（没有旧的多行 Text 残留）",
              "children=" + cards.childCount);

        int textCount = cards.GetComponentsInChildren<Text>(true).Length;
        Check(textCount >= 4 * 8, "每张卡有充足的独立文本元素（>=32）", "texts=" + textCount);

        for (int i = 0; i < DockingLevels.All.Length; i++)
        {
            var lv = DockingLevels.All[i];
            var c = board.Get(i);
            if (c == null) { Check(false, "第 " + (i + 1) + " 张卡存在"); continue; }

            Check(c.Index.text == (i + 1).ToString("00"), "第 " + (i + 1) + " 张卡：大序号",
                  c.Index.text);
            Check(c.Title.text == lv.Title, "第 " + (i + 1) + " 张卡：关卡名", c.Title.text);
            Check(c.Difficulty.text == lv.Difficulty, "第 " + (i + 1) + " 张卡：难度标签",
                  c.Difficulty.text);
            Check(c.Briefing.text == lv.Briefing, "第 " + (i + 1) + " 张卡：一句说明",
                  c.Briefing.text.Substring(0, Mathf.Min(18, c.Briefing.text.Length)));
            Check(c.Meta.text.Contains(lv.AtomHint.ToString("N0"))
                  && c.Meta.text.Contains(lv.Par.ToString("F2")) && c.Meta.text.Contains(lv.Ligand),
                  "第 " + (i + 1) + " 张卡：原子数 / 达标线 / 配体来自 DockingLevels", c.Meta.text);
            Check(Close(c.Strip.color, lv.Accent) && Close(c.Index.color, lv.Accent),
                  "第 " + (i + 1) + " 张卡：色条 / 大序号用 lv.Accent",
                  c.Strip.color.ToString());
            Check(c.PillBackground != null && c.PillBackground.color.r == lv.Accent.r
                  && Mathf.Abs(c.PillBackground.color.a - 0.16f) < 0.01f,
                  "第 " + (i + 1) + " 张卡：难度胶囊用 Accent 着色");

            // 成绩文案与 PlayerPrefs（GameApp.LoadBests 的来源）一致
            string key = "handdock.best." + lv.Id;
            bool has = PlayerPrefs.HasKey(key);
            string expect = has
                ? "最佳 " + PlayerPrefs.GetFloat(key).ToString("F2") + " Å"
                : "未挑战";
            Check(c.Best.text == expect, "第 " + (i + 1) + " 张卡：最佳成绩文案",
                  c.Best.text + " / expect " + expect);
            Check(has ? c.Best.color.g > 0.55f : c.Best.color.g < 0.6f,
                  "第 " + (i + 1) + " 张卡：有成绩时成绩用亮色");

            // 每段文字自己都要装得下（UiCheck 还会做全屏重叠 / 出界检查）
            CheckFits(c.Index, "第 " + (i + 1) + " 卡 Index");
            CheckFits(c.Title, "第 " + (i + 1) + " 卡 Title");
            CheckFits(c.Meta, "第 " + (i + 1) + " 卡 Meta");
            CheckFits(c.Difficulty, "第 " + (i + 1) + " 卡 Difficulty");
            CheckFits(c.Briefing, "第 " + (i + 1) + " 卡 Briefing");
            CheckFits(c.BestLabel, "第 " + (i + 1) + " 卡 BestLabel");
            CheckFits(c.Best, "第 " + (i + 1) + " 卡 Best");
            CheckFits(c.Hint, "第 " + (i + 1) + " 卡 Hint");
        }

        // 重入：连续 ShowSelect 两次，不重建、不重复加卡、最终态可见
        app.ShowSelect();
        app.ShowSelect();
        Canvas.ForceUpdateCanvases();
        Check(board.Count == 4 && cards.childCount == 4, "连续 ShowSelect 两次仍只有 4 张卡",
              "child=" + cards.childCount);
        Check(cards.gameObject.activeInHierarchy
              && cards.GetComponent<CanvasGroup>().alpha > 0.999f,
              "重入后 Cards 激活且不透明");

        // 进关隐藏任务板，打完一关（提交）回到选关后成绩刷新为 0.00
        app.StartLevel(0);
        Check(!cards.gameObject.activeInHierarchy, "StartLevel 后任务板隐藏");
        app.Demo.Submit();
        app.ShowSelect();
        Canvas.ForceUpdateCanvases();
        Check(app.Demo == null && cards.gameObject.activeInHierarchy, "ShowSelect 后任务板回来");
        var hiv = board.Get(DockingLevels.IndexOf("HIV-PR"));
        Check(hiv != null && hiv.Best.text == "最佳 0.00 Å",
              "打完第 1 关回选关：最佳成绩刷新为最佳 0.00 Å",
              hiv != null ? hiv.Best.text : "null");
        Check(board.Count == 4 && cards.childCount == 4, "成绩刷新没有重建/重复卡片");
        Check(app.BestText("__no_such_level__") == "未挑战", "BestText 无纪录时返回 未挑战");

        // 明确验证一次「未挑战」卡片：临时拿掉 EGFR 的成绩，Boot 一个新实例看，再恢复原值
        string probeKey = "handdock.best.EGFR";
        bool hadProbe = PlayerPrefs.HasKey(probeKey);
        float oldProbe = PlayerPrefs.GetFloat(probeKey, 0f);
        if (hadProbe) PlayerPrefs.DeleteKey(probeKey);

        var root2 = new GameObject("SelectScreenRoot2");
        var app2 = root2.AddComponent<GameApp>();
        app2.Boot();
        Canvas.ForceUpdateCanvases();
        var cards2 = app2.Ui.transform.Find("Cards") as RectTransform;
        var board2 = cards2 != null ? cards2.GetComponent<SelectBoard>() : null;
        int eidx = DockingLevels.IndexOf("EGFR");
        Check(board2 != null && board2.Get(eidx).Best.text == "未挑战",
              "没有成绩时卡片显示 未挑战",
              board2 != null ? board2.Get(eidx).Best.text : "null");
        if (board2 != null)
            Check(board2.Get(eidx).Best.color.g < 0.6f, "未挑战时成绩用弱化色",
                  board2.Get(eidx).Best.color.ToString());
        Object.DestroyImmediate(root2);

        if (hadProbe) PlayerPrefs.SetFloat(probeKey, oldProbe); else PlayerPrefs.DeleteKey(probeKey);
        PlayerPrefs.Save();

        Finish();
    }

    static void CheckFits(Text t, string what)
    {
        if (t == null) { Check(false, what + " 存在"); return; }
        var rt = t.rectTransform;
        Check(t.preferredHeight <= rt.rect.height + 2f, what + " 不溢出",
              "prefH=" + t.preferredHeight.ToString("F1") + " h=" + rt.rect.height.ToString("F0"));
    }

    static void Finish()
    {
        if (_fail == 0) L.AppendLine("RESULT select=PASS");
        else L.AppendLine("RESULT select=FAIL errors=" + _fail);
        Debug.Log(L.ToString());
        System.Console.WriteLine(L.ToString());
        AnimEnv.Reset();
    }
}

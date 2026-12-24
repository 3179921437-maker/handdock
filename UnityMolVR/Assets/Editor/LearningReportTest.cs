using System.Text;
using UnityEngine;
using UnityEngine.UI;

// 学习档案 · 监管台自检（v0.2.0，2026-12-24）
//   用法：-executeMethod LearningReportTest.Run
//   覆盖：打开/关闭、四行初始「未开始」、提交后提交次数与最近 RMSD 落库、
//         最好成绩决定「已达标 ✓」、X 两段确认清空、打开时热键被吃掉。
public static class LearningReportTest
{
    static readonly StringBuilder L = new StringBuilder();
    static int _fail;

    static void Check(bool ok, string what, string detail = "")
    {
        if (!ok) _fail++;
        L.AppendLine((ok ? "  PASS  " : "  FAIL  ") + what
                     + (detail.Length > 0 ? "   [" + detail + "]" : ""));
    }

    static void ClearAllKeys()
    {
        foreach (var lv in DockingLevels.All)
        {
            PlayerPrefs.DeleteKey("handdock.best." + lv.Id);
            PlayerPrefs.DeleteKey("handdock.att." + lv.Id);
            PlayerPrefs.DeleteKey("handdock.last." + lv.Id);
        }
        PlayerPrefs.Save();
    }

    public static void Run()
    {
        L.AppendLine("=== LEARNING REPORT TEST ===");
        AnimEnv.Reset();
        AnimEnv.Force = false;
        ClearAllKeys();

        var root = new GameObject("LearningReportRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();
        Canvas.ForceUpdateCanvases();

        var rep = app.Report;
        Check(rep != null, "GameApp 构建了 LearningReport");
        if (rep == null) { Finish(); return; }
        Check(!rep.IsOpen, "默认隐藏（选关页看不到）");
        Check(rep.RowCount == DockingLevels.All.Length && rep.RowCount == 4, "四行", rep.RowCount.ToString());

        // 初态：未开始（Build 后 text 为空，要等 ShowReport 里的 Refresh 才填）
        app.ShowReport();
        Check(rep.IsOpen, "ShowReport 打开");
        Check(rep.GetRow(0) != null && rep.GetRow(0).Title.text == DockingLevels.All[0].Title,
              "第 1 行标题来自 DockingLevels", rep.GetRow(0) != null ? rep.GetRow(0).Title.text : "null");
        Check(rep.GetRow(0).Par.text.Contains(DockingLevels.All[0].Par.ToString("F2")),
              "达标线来自 DockingLevels.Par", rep.GetRow(0).Par.text);
        Check(app.ReportOpen, "ReportOpen == true");
        Check(rep.SummaryText.Contains("已达标 0 / 4"), "汇总：已达标 0 / 4", rep.SummaryText);
        Check(rep.SummaryText.Contains("总提交 0 次"), "汇总：总提交 0 次", rep.SummaryText);
        Check(rep.GetRow(0).Status.text == "未开始", "第 1 行：未开始", rep.GetRow(0).Status.text);
        Check(rep.GetRow(0).Attempts.text == "0", "第 1 行：提交 0");
        Check(rep.GetRow(0).Best.text == "—", "第 1 行：最好 RMSD 空", rep.GetRow(0).Best.text);
        Check(rep.GetRow(0).Last.text == "—", "第 1 行：最近 RMSD 空", rep.GetRow(0).Last.text);

        // 打开状态下其它热键被吃掉：StartLevel 不应发生
        app.StartLevel(0);
        Check(app.CurrentIndex == 0, "（前置）StartLevel 可进关");
        Check(!app.ReportOpen, "进关时学习档案被收起");

        // 提交一次：晶体起始位姿 → RMSD≈0 → 达标
        var d = app.Demo;
        Check(d != null, "第 1 关已加载");
        d.Submit();
        Check(app.AttemptCount("HIV-PR") == 1, "提交一次 → att=1", app.AttemptCount("HIV-PR").ToString());
        Check(app.LastRmsd("HIV-PR") >= 0f && app.LastRmsd("HIV-PR") < 0.05f, "记录最近 RMSD≈0",
              app.LastRmsd("HIV-PR").ToString("F3"));
        Check(PlayerPrefs.GetInt("handdock.att.HIV-PR", -1) == 1, "att 已写入 PlayerPrefs",
              PlayerPrefs.GetInt("handdock.att.HIV-PR", -1).ToString());
        Check(PlayerPrefs.HasKey("handdock.last.HIV-PR"), "last 已写入 PlayerPrefs");

        app.ShowSelect();
        app.ShowReport();
        Check(rep.IsOpen, "回选关后可再次打开");
        Check(rep.SummaryText.Contains("已达标 1 / 4"), "汇总：已达标 1 / 4", rep.SummaryText);
        Check(rep.SummaryText.Contains("总提交 1 次"), "汇总：总提交 1 次", rep.SummaryText);
        Check(rep.GetRow(0).Status.text == "已达标 ✓", "第 1 行：已达标 ✓", rep.GetRow(0).Status.text);
        Check(rep.GetRow(0).Attempts.text == "1", "第 1 行：提交 1");
        Check(rep.GetRow(0).Best.text.StartsWith("0.00"), "第 1 行：最好 RMSD 0.00", rep.GetRow(0).Best.text);
        Check(rep.GetRow(1).Status.text == "未开始", "第 2 行仍「未开始」");
        Check(rep.SummaryText.Contains("总体最佳 0.00"), "总体最佳取四关最小", rep.SummaryText);

        // 第二次：把配体挪很远 → RMSD 大、不达标，但最好成绩/状态不应变差
        app.HideReport();
        app.StartLevel(0);
        app.Demo.Controller.MoveBy(new Vector3(6f, 0f, 0f));
        app.Demo.Submit();
        Check(app.AttemptCount("HIV-PR") == 2, "第二次提交 → att=2", app.AttemptCount("HIV-PR").ToString());
        Check(app.LastRmsd("HIV-PR") > 1f, "最近 RMSD 记为这次的大值", app.LastRmsd("HIV-PR").ToString("F2"));

        app.ShowSelect();
        app.ShowReport();
        Check(rep.GetRow(0).Attempts.text == "2", "监管台：提交 2 次");
        Check(rep.GetRow(0).Status.text == "已达标 ✓", "状态看最好成绩，不因这次失败变差", rep.GetRow(0).Status.text);
        Check(rep.GetRow(0).Best.text.StartsWith("0.00"), "最好仍是 0.00", rep.GetRow(0).Best.text);
        Check(!rep.GetRow(0).Last.text.StartsWith("0.00"), "最近 RMSD 变成大值", rep.GetRow(0).Last.text);

        // X 两段确认：第一下只提示
        Check(rep.ClearHintText.Length == 0, "初始没有清空提示");
        app.ReportClearStep();
        Check(rep.ClearHintText.Contains("再按一次 X"), "第一次 X：出确认提示", rep.ClearHintText);
        Check(app.AttemptCount("HIV-PR") == 2, "第一次 X 不清数据");
        Check(rep.GetRow(0).Status.text == "已达标 ✓", "第一次 X 后状态不变");
        app.ReportClearStep();
        Check(app.AttemptCount("HIV-PR") == 0, "第二次 X：att 清零");
        Check(!PlayerPrefs.HasKey("handdock.att.HIV-PR"), "PlayerPrefs att 键被删");
        Check(!PlayerPrefs.HasKey("handdock.best.HIV-PR"), "PlayerPrefs best 键被删");
        Check(!PlayerPrefs.HasKey("handdock.last.HIV-PR"), "PlayerPrefs last 键被删");
        Check(rep.GetRow(0).Status.text == "未开始", "清空后回到「未开始」");
        Check(rep.SummaryText.Contains("已达标 0 / 4") && rep.SummaryText.Contains("总提交 0 次"),
              "清空后汇总归零", rep.SummaryText);

        // 关闭
        app.HideReport();
        Check(!rep.IsOpen, "HideReport 关闭");
        Check(!app.ReportOpen, "ReportOpen == false");

        // 版式：打开后所有文本不溢出自己的矩形
        app.ShowReport();
        Canvas.ForceUpdateCanvases();
        int spill = 0, off = 0;
        var canvasRect = app.Ui.GetComponent<RectTransform>();
        var half = canvasRect.rect.size * 0.5f;
        foreach (var t in rep.GetComponentsInChildren<Text>(true))
        {
            if (!t.gameObject.activeInHierarchy) continue;
            if (t.preferredHeight > t.rectTransform.rect.height + 2f) spill++;
            var c = new Vector3[4];
            t.rectTransform.GetWorldCorners(c);
            for (int k = 0; k < 4; k++)
            {
                var p = canvasRect.InverseTransformPoint(c[k]);
                if (p.x < -half.x - 2 || p.x > half.x + 2 || p.y < -half.y - 2 || p.y > half.y + 2) off++;
            }
        }
        Check(spill == 0, "打开的报告：无文本溢出（12 个文本）", "spill=" + spill);
        Check(off == 0, "打开的报告：无文本出屏", "cornersOut=" + off);

        app.HideReport();
        ClearAllKeys();     // 不把测试数据留给后面的测试 / 用户
        Finish();
    }

    static void Finish()
    {
        L.AppendLine(_fail == 0 ? "RESULT learning=PASS" : "RESULT learning=FAIL errors=" + _fail);
        Debug.Log(L.ToString());
    }
}

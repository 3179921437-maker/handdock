using System;
using System.Diagnostics;
using System.Text;
using UnityEngine;

// 关卡链路自检：选关 → 进关 → 移动 → 判分 → 换关 → 回选关。
// 目的不是"看起来能跑"，而是把每一步的中间量打出来，让文字模型也能判断对错。
// 用法：-executeMethod FlowTest.Run（不要加 -nographics，否则渲染读不到像素）
public static class FlowTest
{
    static readonly StringBuilder L = new StringBuilder();
    static int _fail;

    static void Check(bool ok, string what, string detail = "")
    {
        if (!ok) _fail++;
        L.AppendLine((ok ? "  PASS  " : "  FAIL  ") + what + (detail.Length > 0 ? "   [" + detail + "]" : ""));
    }

    public static void Run()
    {
        L.AppendLine("=== FLOW TEST ===");
        var root = new GameObject("FlowRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();

        Check(app.Ui != null, "启动后建出 UI");
        Check(app.CurrentIndex == -1 && app.Demo == null, "初始停在选关界面");

        // ---- 第 1 关 ----
        app.StartLevel(0);
        var d1 = app.Demo;
        Check(d1 != null && d1.Level != null && d1.Level.Id == "HIV-PR", "进第 1 关 HIV-PR");
        Check(d1.HudTitle.Contains("HIV-1"), "HUD 顶部显示靶点名", d1.HudTitle);
        Check(d1.Controller.HasCrystal && d1.Controller.Rmsd < 0.01f,
              "起始构象就是晶体构象", "rmsd=" + d1.Controller.Rmsd.ToString("F3"));
        Check(d1.HudLine.Contains("kcal/mol"), "HUD 显示打分", d1.HudLine);

        float s0 = d1.Controller.CurrentScore;
        d1.Controller.MoveBy(new Vector3(1.5f, 0f, 0f));
        d1.RefreshHud();
        Check(Mathf.Abs(d1.Controller.CurrentScore - s0) > 0.5f, "平移后分数变化",
              s0.ToString("F2") + " -> " + d1.Controller.CurrentScore.ToString("F2"));

        d1.Submit();
        Check(d1.JudgedOnce, "提交后置判分标记");
        Check(d1.VerdictText.Contains("RMSD") && d1.VerdictText.Contains("达标"),
              "判分文案带 RMSD 与达标结论", d1.VerdictText.Substring(0, Mathf.Min(60, d1.VerdictText.Length)));
        Check(PlayerPrefs.HasKey("handdock.best.HIV-PR"), "成绩写进 PlayerPrefs",
              PlayerPrefs.GetFloat("handdock.best.HIV-PR", -1f).ToString("F2"));

        // ---- 第 2 关（含重建）----
        app.StartLevel(1);
        var d2 = app.Demo;
        Check(d2 != null && d2 != d1 && d2.Level.Id == "EGFR", "换到第 2 关 EGFR");
        Check(d1 == null || d1.Equals(null), "旧关卡的物体已销毁");
        Check(d2.HudTitle.Contains("EGFR"), "HUD 换成新靶点", d2.HudTitle);
        Check(d2.Controller.Rmsd < 0.01f, "新关卡同样是晶体起始构象",
              "rmsd=" + d2.Controller.Rmsd.ToString("F3"));

        // ---- 第 3、4 关只验证能装起来 + 计时 ----
        app.NextLevel();
        Check(app.Demo != null && app.Demo.Level.Id == "Mpro", "N 键切到第 3 关 Mpro");

        var sw = Stopwatch.StartNew();
        app.NextLevel();
        sw.Stop();
        var d4 = app.Demo;
        Check(d4 != null && d4.Level.Id == "Spike", "N 键切到第 4 关 Spike");
        L.AppendLine("  第 4 关加载 " + sw.ElapsedMilliseconds + " ms   蛋白原子 "
                     + d4.Protein.AtomCount + "   配体原子 " + d4.Ligand.AtomCount);
        Check(d4.Protein.AtomCount > 20000, "6VXX 确实是两万原子级", d4.Protein.AtomCount.ToString());
        Check(d4.Ligand.AtomCount > 5 && d4.Ligand.AtomCount < 40, "配体只取了一份 NAG，不是全部糖基",
              d4.Ligand.AtomCount.ToString());

        // ---- 回选关 ----
        app.ShowSelect();
        Check(app.Demo == null && app.CurrentIndex == -1, "ESC 回选关并清掉关卡");

        L.AppendLine(_fail == 0 ? "RESULT flow=PASS" : "RESULT flow=FAIL errors=" + _fail);
        UnityEngine.Debug.Log(L.ToString());
        Console.WriteLine(L.ToString());
    }
}
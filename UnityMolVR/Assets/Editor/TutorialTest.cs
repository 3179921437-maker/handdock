using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// ============================================================================
//  教学关分步引导自检：三步必须能各自完成并打勾
//  用法：-executeMethod TutorialTest.Run（不要加 -nographics）
// ============================================================================
public static class TutorialTest
{
    static string StepLine(DockingDemo d)
    {
        var f = typeof(DockingDemo).GetField("_tutTexts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var arr = (Text[])f.GetValue(d);
        string s = "";
        for (int i = 0; i < 3; i++) s += (arr[i] != null ? arr[i].text : "?") + " | ";
        return s;
    }

    static int DoneCount(DockingDemo d)
    {
        var f = typeof(DockingDemo).GetField("_tutTexts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var arr = (Text[])f.GetValue(d);
        int n = 0;
        for (int i = 0; i < 3; i++) if (arr[i] != null && arr[i].text.Contains("✓")) n++;
        return n;
    }

    public static void Run()
    {
        var sb = new StringBuilder();
        var root = new GameObject("TutRoot");
        var demo = root.AddComponent<DockingDemo>();
        demo.ProteinFile = "1hvr.pdb";
        demo.LigandResName = "XK2";
        demo.Tutorial = true;
        demo.Build("Assets/StreamingAssets");
        demo.RefreshTutorial();

        sb.AppendLine("=== TUTORIAL CHECK ===");
        sb.AppendLine("  起手 (完成 " + DoneCount(demo) + "/3)  " + StepLine(demo));
        bool ok0 = DoneCount(demo) == 0;

        demo.Orbit.YawBy(30f);
        demo.RefreshTutorial();
        sb.AppendLine("  转了 30° (完成 " + DoneCount(demo) + "/3)  " + StepLine(demo));
        bool ok1 = DoneCount(demo) == 1;

        demo.Controller.MoveBy(new Vector3(2.2f, 1.5f, 0f));
        demo.RefreshTutorial();
        sb.AppendLine("  挪了配体 RMSD=" + demo.Controller.Rmsd.ToString("F2")
                      + " (完成 " + DoneCount(demo) + "/3)  " + StepLine(demo));
        bool ok2 = DoneCount(demo) == 2;

        demo.Submit();
        demo.RefreshTutorial();
        sb.AppendLine("  判分后 (完成 " + DoneCount(demo) + "/3)  " + StepLine(demo));
        bool ok3 = DoneCount(demo) == 3;

        sb.AppendLine("  判定 " + (ok0 && ok1 && ok2 && ok3 ? "PASS" : "FAIL"));
        Debug.Log(sb.ToString());
        Console.WriteLine(sb.ToString());
    }
}
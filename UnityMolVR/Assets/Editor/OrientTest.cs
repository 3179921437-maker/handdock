using System;
using System.Text;
using UnityEngine;

/// 关键分界：机器精修（只做平移）对"位置错"与"朝向错"的能力差异。
public static class OrientTest
{
    public static void Run()
    {
        var sb = new StringBuilder();
        var root = new GameObject("R");
        var demo = root.AddComponent<DockingDemo>();
        demo.FocusRadius = 15f;
        demo.ClipOffset = 3f;
        demo.Build("Assets/StreamingAssets");
        var c = demo.Controller;
        float crystalScore = c.CurrentScore;   // 现算，别硬编码

        sb.AppendLine("=== ORIENT TEST (1HVR / XK2) ===");
        sb.AppendLine(string.Format("crystal score {0:F3} rmsd 0.00", crystalScore));

        sb.AppendLine();
        sb.AppendLine("-- D. rotate then machine-refine (translation only) --");
        foreach (float deg in new float[] { 10f, 20f, 30f, 45f, 60f, 90f })
        {
            c.ResetToCrystal();
            c.RotateBy(Quaternion.AngleAxis(deg, Vector3.up));
            float s0 = c.CurrentScore, r0 = c.Rmsd;
            c.Refine(80);
            sb.AppendLine(string.Format(
                "  rot {0,3:F0}deg  score {1,9:F3} -> {2,9:F3}   rmsd {3,5:F2} -> {4,5:F2}",
                deg, s0, c.CurrentScore, r0, c.Rmsd));
        }

        sb.AppendLine();
        sb.AppendLine("-- E. rotate + translate (typical human miss) --");
        foreach (float deg in new float[] { 20f, 30f, 45f })
        {
            c.ResetToCrystal();
            c.RotateBy(Quaternion.AngleAxis(deg, Vector3.up));
            c.MoveBy(new Vector3(2f, 1.5f, 1f));
            float s0 = c.CurrentScore, r0 = c.Rmsd;
            c.Refine(80);
            sb.AppendLine(string.Format(
                "  rot {0,3:F0}deg + 2.7A  score {1,9:F3} -> {2,9:F3}   rmsd {3,5:F2} -> {4,5:F2}",
                deg, s0, c.CurrentScore, r0, c.Rmsd));
        }

        sb.AppendLine();
        sb.AppendLine("-- F. false positive check: refined pose vs crystal --");
        c.ResetToCrystal();
        float crystal = c.CurrentScore;
        c.MoveBy(new Vector3(3f, 2f, 1.5f));
        c.Refine(80);
        sb.AppendLine(string.Format("  crystal {0:F3}   refined {1:F3}   rmsd {2:F2}",
            crystal, c.CurrentScore, c.Rmsd));

        Console.WriteLine(sb.ToString());
        UnityEngine.Object.DestroyImmediate(root);
    }
}

using System;
using System.Text;
using UnityEngine;

/// 验证"人拖动 → 分数变化 → 机器局部收敛"这条闭环真的成立，
/// 并把数据打出来（开题 PPT 里要用）。
public static class LoopTest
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
        // 晶体原位分数必须现算，不能硬编码——早期版本把这个值写成 -95.269，
        // 那是打分器还有 bug 时的数字（46 个重原子给 -95 kcal/mol，物理上不可能）。
        float crystalScore = c.CurrentScore;
        sb.AppendLine("=== LOOP TEST (1HVR / XK2) ===");
        sb.AppendLine(string.Format("crystal: score {0:F3}  rmsd {1:F3}", crystalScore, c.Rmsd));

        sb.AppendLine();
        sb.AppendLine("-- A. human drags ligand away (score must get worse) --");
        foreach (float d in new float[] { 0.5f, 1.0f, 1.5f, 2.0f, 3.0f, 5.0f, 8.0f, 12.0f })
        {
            c.ResetToCrystal();
            c.MoveBy(new Vector3(d, 0, 0));
            sb.AppendLine(string.Format("  +{0,5:F1} A   score {1,10:F3}   delta {2,8:F3}   rmsd {3,6:F2}",
                d, c.CurrentScore, c.CurrentScore - crystalScore, c.Rmsd));
        }

        sb.AppendLine();
        sb.AppendLine("-- B. machine refine from that displaced pose --");
        foreach (float d in new float[] { 0.5f, 1.0f, 2.0f, 3.0f, 4.0f, 6.0f, 10.0f })
        {
            c.ResetToCrystal();
            c.MoveBy(new Vector3(d * 0.6f, d * 0.5f, d * 0.4f));
            float before = c.CurrentScore, rmsdBefore = c.Rmsd;
            c.Refine(60);
            sb.AppendLine(string.Format(
                "  start {0,5:F1} A  score {1,9:F3} -> {2,9:F3}   rmsd {3,5:F2} -> {4,5:F2}",
                d, before, c.CurrentScore, rmsdBefore, c.Rmsd));
        }

        sb.AppendLine();
        sb.AppendLine("-- C. rotate in place (orientation search) --");
        foreach (float deg in new float[] { 10f, 20f, 30f, 45f, 90f, 180f })
        {
            c.ResetToCrystal();
            c.RotateBy(Quaternion.AngleAxis(deg, Vector3.up));
            sb.AppendLine(string.Format("  rot {0,5:F0} deg  score {1,10:F3}  rmsd {2,6:F2}",
                deg, c.CurrentScore, c.Rmsd));
        }

        Console.WriteLine(sb.ToString());
        UnityEngine.Object.DestroyImmediate(root);
    }
}

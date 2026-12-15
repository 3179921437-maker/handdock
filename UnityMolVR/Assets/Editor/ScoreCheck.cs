using System;
using System.Text;
using UnityEngine;

public static class ScoreCheck
{
    public static void Run()
    {
        var sb = new StringBuilder();
        var root = new GameObject("DemoRoot");
        var demo = root.AddComponent<DockingDemo>();
        var prot = demo.Build("Assets/StreamingAssets");
        var c = demo.Controller;
        var p = prot.Positions(); var pt = prot.Types();

        sb.AppendLine("=== SCORE CHECK (1HVR / XK2) ===");

        // 最近接触统计
        var lig = c.CurrentPositions;
        var ligT = c.LigandTypes3;
        float minD = 99f; int contacts3 = 0, contacts45 = 0;
        for (int i = 0; i < lig.Length; i++)
        for (int j = 0; j < p.Length; j++)
        {
            float r = Vector3.Distance(lig[i], p[j]);
            if (r < minD) minD = r;
            if (r < 3.2f) contacts3++;
            if (r < 4.5f) contacts45++;
        }
        sb.AppendLine("  ligand " + lig.Length + " atoms, protein " + p.Length
                      + ", closest " + minD.ToString("F2") + " A"
                      + ", pairs<3.2A " + contacts3 + ", <4.5A " + contacts45);

        VinaScoring.HbondVinaOrder = false;
        float a = VinaScoring.ScoreNaive(lig, ligT, p, pt);
        VinaScoring.HbondVinaOrder = true;
        float b = VinaScoring.ScoreNaive(lig, ligT, p, pt);
        VinaScoring.HbondVinaOrder = false;

        sb.AppendLine("  variant A slope_step(0.0,0.7,d) : " + a.ToString("F2") + " kcal/mol");
        sb.AppendLine("  variant B slope_step(0.7,0.0,d) : " + b.ToString("F2") + " kcal/mol");
        sb.AppendLine("  (AutoDock Vina 对 1HVR/XK2 的报告值约 -13.7)");
        VinaScoring.HbondVinaOrder = true;
        sb.AppendLine("  breakdown: " + VinaScoring.TermBreakdown(lig, ligT, p, pt));
        VinaScoring.HbondVinaOrder = false;

        // 远离口袋应当趋近 0
        c.MoveBy(new Vector3(30f, 0f, 0f));
        VinaScoring.HbondVinaOrder = false;
        float farA = VinaScoring.ScoreNaive(c.CurrentPositions, ligT, p, pt);
        VinaScoring.HbondVinaOrder = true;
        float farB = VinaScoring.ScoreNaive(c.CurrentPositions, ligT, p, pt);
        sb.AppendLine("  移开 30A 后 A=" + farA.ToString("F3") + "  B=" + farB.ToString("F3") + " (都应为 0)");

        // 排名能力：这才是这个打分函数在应用里真正承担的工作
        c.ResetToCrystal();
        sb.AppendLine("  --- RMSD 扫描（沿 +x 平移）---");
        foreach (float off in new float[] { 0f, 0.5f, 1f, 2f, 3f, 4f, 6f, 8f })
        {
            c.ResetToCrystal();
            if (off > 0f) c.MoveBy(new Vector3(off, 0f, 0f));
            sb.AppendLine("    offset " + off.ToString("F1") + " A → score " + c.CurrentScore.ToString("F2")
                          + "  rmsd " + c.Rmsd.ToString("F2"));
        }

        Console.WriteLine(sb.ToString());
        Debug.Log(sb.ToString());
    }
}

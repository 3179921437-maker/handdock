using System;
using System.Text;
using UnityEngine;

// 自动对接自检：搜索出的位姿通过 Controller.SetPose 摆回去之后，分数/RMSD 必须对得上
public static class AutoDockTest
{
    public static void Run()
    {
        var sb = new StringBuilder();
        var lv = DockingLevels.Get(0);
        var root = new GameObject("AutoDockTest");
        var demo = root.AddComponent<DockingDemo>();
        demo.ProteinFile = lv.Pdb; demo.LigandResName = lv.Ligand;
        demo.LigandResSeq = lv.LigandSeq; demo.LigandChain = lv.LigandChain;
        demo.Build("Assets/StreamingAssets");

        var c = demo.Controller;
        var res = AutoDocker.Dock(c.Grid, c.CrystalPositions, c.LigandTypes3,
                                 seed: 202, restarts: 2, steps: 800, halfBox: 6f);
        c.SetPose(res.Offset, res.Rot);

        float dScore = Mathf.Abs(c.CurrentScore - res.Score);
        float dRmsd = Mathf.Abs(c.Rmsd - res.Rmsd);
        sb.AppendLine("=== AUTO-DOCK POSE APPLY ===");
        sb.AppendLine(string.Format("  搜索得分 {0:F2}  摆回后 {1:F2}  差 {2:F4}", res.Score, c.CurrentScore, dScore));
        sb.AppendLine(string.Format("  搜索 RMSD {0:F2} Å  摆回后 {1:F2} Å  差 {2:F4}", res.Rmsd, c.Rmsd, dRmsd));
        sb.AppendLine(string.Format("  评估 {0}  用时 {1:F1}s  → {2}", res.Evals, res.Seconds,
                                    (dScore < 0.05f && dRmsd < 0.05f) ? "PASS" : "FAIL"));
        Debug.Log(sb.ToString());
        Console.WriteLine(sb.ToString());
    }
}
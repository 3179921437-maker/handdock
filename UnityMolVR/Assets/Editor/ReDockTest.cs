using System;
using System.Text;
using UnityEngine;

// ============================================================================
//  Re-docking 自评：把配体随机扔进口袋，看算法能不能自己在 2 Å 内找回晶体位姿。
//  对接领域的通行判据：RMSD < 2 Å 视为"找回"。
//  每个口袋跑 3 个随机种子，报告最好/中位数 —— 单次结果没有意义，稳定性才是。
//  用法：-executeMethod ReDockTest.Run   （不要加 -nographics）
// ============================================================================
public static class ReDockTest
{
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== RE-DOCKING (MC + greedy, 6 restarts × 6000 steps, seeds 4242/4249/4256, box ±6 Å) ===");

        for (int i = 0; i < DockingLevels.All.Length; i++)
        {
            var lv = DockingLevels.Get(i);
            var root = new GameObject("ReDock_" + lv.Id);
            var demo = root.AddComponent<DockingDemo>();
            demo.ProteinFile = lv.Pdb;
            demo.LigandResName = lv.Ligand;
            demo.LigandResSeq = lv.LigandSeq;
            demo.LigandChain = lv.LigandChain;
            demo.Build("Assets/StreamingAssets");

            var c = demo.Controller;
            float crystalScore = c.Grid.Score(c.CrystalPositions, c.LigandTypes3);

            var rmsds = new float[3];
            var scores = new float[3];
            double secs = 0;
            for (int k = 0; k < 3; k++)
            {
                var res = AutoDocker.Dock(c.Grid, c.CrystalPositions, c.LigandTypes3,
                                          seed: 4242 + 7 * k, restarts: 6, steps: 6000,
                                          halfBox: 6f, startBox: 6f);
                rmsds[k] = res.Rmsd;
                scores[k] = res.Score;
                secs += res.Seconds;
            }

            Array.Sort(rmsds);
            float best = rmsds[0], median = rmsds[1], worst = rmsds[2];
            sb.AppendLine(string.Format(
                "  {0,-10} 原子 {1,4}  晶体得分 {2,8:F2} | 找回 RMSD 最好 {3,5:F2} / 中位 {4,5:F2} / 最差 {5,5:F2} Å  "
                + "最好得分 {6,8:F2}  3 次共 {7,4:F0}s  {8}",
                lv.Id, c.CrystalPositions.Length, crystalScore,
                best, median, worst, Mathf.Min(scores), secs,
                median < 2f ? "稳定找回 ✓" : (best < 2f ? "偶尔找回" : "未找回")));

            UnityEngine.Object.DestroyImmediate(root);
        }

        Debug.Log(sb.ToString());
        Console.WriteLine(sb.ToString());
    }
}
using System;
using System.Diagnostics;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// ============================================================================
//  batchmode 验证入口：
//    Unity -batchmode -nographics -quit -projectPath <proj> -executeMethod Verify.Run
//  验证项：
//    1) PDB 解析正确性（原子数、配体识别）
//    2) 真实 Vina 打分（网格 vs 朴素一致性）
//    3) 打分性能（每帧毫秒）
//    4) 平移敏感性（证明分数真在算）
// ============================================================================

public static class Verify
{
    const string DATA = "Assets/StreamingAssets/";

    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== UNITY MOLECULAR DOCKING VERIFICATION ===");
        sb.AppendLine("Unity: " + Application.unityVersion);
        sb.AppendLine();

        try
        {
            TestProtein(sb, "1HVR.pdb", "XK2");
            TestProtein(sb, "1M17.pdb", "AQ4");
            TestProtein(sb, "6LU7.pdb", "02J");
            Sensitivity(sb, "1HVR.pdb", "XK2");
            Consistency(sb, "1M17.pdb", "AQ4");
        }
        catch (Exception e)
        {
            sb.AppendLine("EXCEPTION: " + e);
        }

        sb.AppendLine("=== DONE ===");
        UnityEngine.Debug.Log(sb.ToString());
        Console.WriteLine(sb.ToString());
    }

    static void TestProtein(StringBuilder sb, string file, string ligRes)
    {
        string path = DATA + file;
        if (!System.IO.File.Exists(path)) { sb.AppendLine(file + " MISSING"); return; }

        var sw = Stopwatch.StartNew();
        var prot = PdbLoader.Parse(path, null, false);          // 蛋白 + 非配体杂原子
        var lig  = PdbLoader.Parse(path, ligRes, false);        // 仅配体
        sw.Stop();

        var pp = prot.Positions(); var pt = prot.Types();
        var lp = lig.Positions();  var lt = lig.Types();

        sb.AppendLine(string.Format("--- {0} (ligand {1}) ---", file, ligRes));
        sb.AppendLine(string.Format("  protein atoms : {0}", pp.Length));
        sb.AppendLine(string.Format("  ligand atoms  : {0}  res={1}", lp.Length, lig.Atoms.Count > 0 ? lig.Atoms[0].ResName : "?"));
        sb.AppendLine(string.Format("  parse ms      : {0:F1}", sw.Elapsed.TotalMilliseconds));
        if (pp.Length == 0 || lp.Length == 0) { sb.AppendLine("  !! empty, skip"); return; }

        var grid = new AtomGrid(pp, pt);

        // 预热
        grid.Score(lp, lt);
        int N = 200;

        sw.Restart();
        for (int i = 0; i < N; i++) grid.Score(lp, lt);
        sw.Stop();
        float gridMs = (float)sw.Elapsed.TotalMilliseconds / N;
        float score = grid.Score(lp, lt);

        sw.Restart();
        for (int i = 0; i < 10; i++) VinaScoring.ScoreNaive(lp, lt, pp, pt);
        sw.Stop();
        float naiveMs = (float)sw.Elapsed.TotalMilliseconds / 10;
        float scoreN = VinaScoring.ScoreNaive(lp, lt, pp, pt);

        sb.AppendLine(string.Format("  pairs full    : {0}", pp.Length * lp.Length));
        sb.AppendLine(string.Format("  pairs tested  : {0}  ({1:F1}%)", grid.LastTestedPairs,
            100f * grid.LastTestedPairs / (pp.Length * lp.Length)));
        sb.AppendLine(string.Format("  score (grid)  : {0:F3} kcal/mol", score));
        sb.AppendLine(string.Format("  score (naive) : {0:F3}  match={1}", scoreN, Mathf.Abs(score - scoreN) < 1e-4f));
        sb.AppendLine(string.Format("  grid  ms/frame: {0:F3}   ({1:F2}% of 16.67ms)", gridMs, 100f * gridMs / 16.67f));
        sb.AppendLine(string.Format("  naive ms/frame: {0:F3}   speedup {1:F1}x", naiveMs, naiveMs / Mathf.Max(gridMs, 1e-6f)));
        sb.AppendLine(string.Format("  shadow surface: 60fps budget ok = {0}", gridMs < 16.67f * 0.25f));
        sb.AppendLine();
    }

    static void Sensitivity(StringBuilder sb, string file, string ligRes)
    {
        var prot = PdbLoader.Parse(DATA + file, null, false);
        var lig  = PdbLoader.Parse(DATA + file, ligRes, false);
        var pp = prot.Positions(); var pt = prot.Types();
        var lp = lig.Positions();  var lt = lig.Types();
        var grid = new AtomGrid(pp, pt);

        sb.AppendLine("--- translation sensitivity (" + file + ") ---");
        for (int i = 0; i <= 6; i++)
        {
            float d = i * 0.5f;
            var moved = new Vector3[lp.Length];
            for (int k = 0; k < lp.Length; k++) moved[k] = lp[k] + new Vector3(d, 0, 0);
            sb.AppendLine(string.Format("  shift {0:F1} A -> {1,9:F3}", d, grid.Score(moved, lt)));
        }
        sb.AppendLine();
    }

    static void Consistency(StringBuilder sb, string file, string ligRes)
    {
        var prot = PdbLoader.Parse(DATA + file, null, false);
        var lig  = PdbLoader.Parse(DATA + file, ligRes, false);
        var pp = prot.Positions(); var pt = prot.Types();
        var lp = lig.Positions();  var lt = lig.Types();
        var grid = new AtomGrid(pp, pt);

        var rnd = new System.Random(12345);
        float worst = 0f;
        for (int t = 0; t < 50; t++)
        {
            var moved = new Vector3[lp.Length];
            var off = new Vector3((float)(rnd.NextDouble() * 20 - 10), (float)(rnd.NextDouble() * 20 - 10), (float)(rnd.NextDouble() * 20 - 10));
            for (int k = 0; k < lp.Length; k++) moved[k] = lp[k] + off;
            float a = grid.Score(moved, lt);
            float b = VinaScoring.ScoreNaive(moved, lt, pp, pt);
            worst = Mathf.Max(worst, Mathf.Abs(a - b));
        }
        sb.AppendLine("--- grid vs naive over 50 random poses ---");
        sb.AppendLine(string.Format("  max abs diff = {0:E3}  (must be ~0)", worst));
        sb.AppendLine();
    }
}

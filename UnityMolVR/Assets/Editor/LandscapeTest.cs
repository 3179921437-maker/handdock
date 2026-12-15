using System;
using System.Text;
using UnityEngine;

// ============================================================================
//  能量景观 / 权重敏感性检验
//
//  目的：回答"这个打分函数到底是排序器还是答案生成器"。
//    1) 在每个口袋里随机撒 N 个刚体位姿，看晶体位姿在随机位姿里排第几 ——
//       如果大量随机位姿比晶体还"好"，说明当前准备下能量景观是退化的。
//    2) 把五项权重逐项 ±20% 扰动，看"晶体 vs 错位位姿"的先后顺序是否稳定 ——
//       稳定 = 结论不靠调参；不稳 = 必须写清楚"分数只是排序器，权重决定偏好"。
// ============================================================================
public static class LandscapeTest
{
    const int SAMPLES = 400;
    const float SPREAD = 5f;          // 平移采样半径（Å）

    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ENERGY LANDSCAPE / WEIGHT SENSITIVITY ===");
        string dir = Application.streamingAssetsPath;

        for (int li = 0; li < DockingLevels.All.Length; li++)
        {
            var lv = DockingLevels.All[li];
            string path = System.IO.Path.Combine(dir, lv.Pdb);
            var prot = PdbLoader.Parse(path, null, false);
            var lig = PdbLoader.Parse(path, lv.Ligand, false, lv.LigandSeq, lv.LigandChain);
            if (lig == null || lig.Atoms.Count == 0) { sb.AppendLine($"  {lv.Id,-8} 配体缺失，跳过"); continue; }

            var pp = prot.Positions(); var pt = prot.Types();
            var lp = lig.Positions(); var lt = lig.Types();
            var grid = new AtomGrid(pp, pt);
            grid.SetCovalentPairs(lp, lt);

            float crystal = grid.Score(lp, lt);
            Vector3 center = Molecule.CentroidOf(lp);
            var rnd = new System.Random(4242 + li);

            float best = float.MaxValue; float bestRmsd = 0;
            int betterThanCrystal = 0;
            var scores = new float[SAMPLES];
            for (int s = 0; s < SAMPLES; s++)
            {
                // 平移：球内均匀
                Vector3 d;
                do { d = new Vector3((float)rnd.NextDouble() * 2 - 1, (float)rnd.NextDouble() * 2 - 1, (float)rnd.NextDouble() * 2 - 1) * SPREAD; }
                while (d.sqrMagnitude > SPREAD * SPREAD);
                // 旋转：均匀随机四元数（用 rnd 构造，保证可复现）
                double u1 = rnd.NextDouble(), u2 = rnd.NextDouble(), u3 = rnd.NextDouble();
                var q = new Quaternion(
                    (float)(Math.Sqrt(1 - u1) * Math.Sin(2 * Math.PI * u2)),
                    (float)(Math.Sqrt(1 - u1) * Math.Cos(2 * Math.PI * u2)),
                    (float)(Math.Sqrt(u1) * Math.Sin(2 * Math.PI * u3)),
                    (float)(Math.Sqrt(u1) * Math.Cos(2 * Math.PI * u3)));
                var posed = new Vector3[lp.Length];
                for (int i = 0; i < lp.Length; i++) posed[i] = center + d + q * (lp[i] - center);
                float sc = grid.Score(posed, lt);
                scores[s] = sc;
                if (sc < crystal) betterThanCrystal++;
                if (sc < best) { best = sc; bestRmsd = Rmsd(posed, lp); }
            }
            float median = Median(scores);

            sb.AppendLine($"  {lv.Id,-8} 原子{lp.Length,3}  晶体 {crystal,8:F2}  随机位姿中位 {median,8:F2}  最好 {best,8:F2}(RMSD {bestRmsd:F2} Å)  比晶体好的随机位姿 {betterThanCrystal}/{SAMPLES} ({(float)betterThanCrystal / SAMPLES * 100:F1}%)");

            // ---- 权重敏感性：晶体 vs 整体平移 4 Å 的错位位姿 ----
            var wrong = new Vector3[lp.Length];
            for (int i = 0; i < lp.Length; i++) wrong[i] = lp[i] + new Vector3(4f, 0f, 0f);
            float baseW = grid.Score(wrong, lt);
            sb.AppendLine($"           权重基准：晶体 {crystal:F2}  错位4Å {baseW:F2}  差 {baseW - crystal:F2}");

            string[] names = { "gauss1", "gauss2", "repuls", "hydro", "hbond" };
            float[] saved = { VinaScoring.W_GAUSS1, VinaScoring.W_GAUSS2, VinaScoring.W_REPULS, VinaScoring.W_HYDRO, VinaScoring.W_HBOND };
            for (int w = 0; w < 5; w++)
            {
                foreach (float f in new[] { 0.8f, 1.2f })
                {
                    Restore(saved);
                    switch (w)
                    {
                        case 0: VinaScoring.W_GAUSS1 *= f; break;
                        case 1: VinaScoring.W_GAUSS2 *= f; break;
                        case 2: VinaScoring.W_REPULS *= f; break;
                        case 3: VinaScoring.W_HYDRO *= f; break;
                        case 4: VinaScoring.W_HBOND *= f; break;
                    }
                    float c2 = grid.Score(lp, lt);
                    float w2 = grid.Score(wrong, lt);
                    bool ok = w2 > c2;
                    sb.AppendLine($"           {names[w]}×{f:F1}  晶体 {c2,8:F2}  错位 {w2,8:F2}  {(ok ? "晶体更优 ✓" : "顺序反转 ✗")}");
                }
            }
            Restore(saved);
        }
        sb.AppendLine("LANDSCAPE END");
        Debug.Log(sb.ToString());
    }

    static void Restore(float[] w)
    {
        VinaScoring.W_GAUSS1 = w[0]; VinaScoring.W_GAUSS2 = w[1];
        VinaScoring.W_REPULS = w[2]; VinaScoring.W_HYDRO = w[3];
        VinaScoring.W_HBOND = w[4];
    }

    static float Median(float[] a)
    {
        var b = (float[])a.Clone();
        Array.Sort(b);
        return b[b.Length / 2];
    }

    public static float Rmsd(Vector3[] a, Vector3[] b)
    {
        double s = 0;
        for (int i = 0; i < a.Length; i++) { var d = a[i] - b[i]; s += d.x * d.x + d.y * d.y + d.z * d.z; }
        return (float)Math.Sqrt(s / a.Length);
    }
}
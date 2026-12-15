using System;
using System.Text;
using UnityEngine;

/// 吸引域测量：从"口袋中心 + 随机朝向"出发，刚体局部精修能恢复多少？
/// 这决定了"人放一下机器精修"是否已经把人的作用消灭掉。
public static class BasinTest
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

        sb.AppendLine("=== BASIN TEST (1HVR / XK2) ===");
        sb.AppendLine(string.Format("crystal {0:F3} rmsd 0.00", crystalScore));
        sb.AppendLine();

        var rnd = new System.Random(20261207);

        // 1) 位置在口袋中心，只随机朝向
        sb.AppendLine("-- random orientation at pocket center (n=20) --");
        int ok = 0;
        float worstR = 0f;
        for (int i = 0; i < 20; i++)
        {
            c.ResetToCrystal();
            var axis = new Vector3(
                (float)rnd.NextDouble() - 0.5f,
                (float)rnd.NextDouble() - 0.5f,
                (float)rnd.NextDouble() - 0.5f).normalized;
            float ang = (float)(rnd.NextDouble() * 360.0);
            c.RotateBy(Quaternion.AngleAxis(ang, axis));
            float s0 = c.CurrentScore;
            c.Refine(120);
            bool good = c.Rmsd < 2.0f;
            if (good) ok++;
            if (c.Rmsd > worstR && good) worstR = c.Rmsd;
            sb.AppendLine(string.Format(
                "  #{0,2}  ang {1,5:F0}deg  score {2,9:F2} -> {3,9:F2}   rmsd {4,5:F2}  {5}",
                i + 1, ang, s0, c.CurrentScore, c.Rmsd, good ? "OK" : "FAIL"));
        }
        sb.AppendLine(string.Format("  => success {0}/20 = {1:F0}%   worst-ok rmsd {2:F2}A",
            ok, 100f * ok / 20, worstR));

        // 2) 随机朝向 + 口袋里随机平移 3A
        sb.AppendLine();
        sb.AppendLine("-- random orientation + random 3A offset (n=20) --");
        ok = 0;
        for (int i = 0; i < 20; i++)
        {
            c.ResetToCrystal();
            var axis = new Vector3(
                (float)rnd.NextDouble() - 0.5f,
                (float)rnd.NextDouble() - 0.5f,
                (float)rnd.NextDouble() - 0.5f).normalized;
            float ang = (float)(rnd.NextDouble() * 360.0);
            c.RotateBy(Quaternion.AngleAxis(ang, axis));
            var off = new Vector3(
                ((float)rnd.NextDouble() - 0.5f) * 6f,
                ((float)rnd.NextDouble() - 0.5f) * 6f,
                ((float)rnd.NextDouble() - 0.5f) * 6f);
            c.MoveBy(off);
            float s0 = c.CurrentScore;
            c.Refine(150);
            bool good = c.Rmsd < 2.0f;
            if (good) ok++;
            sb.AppendLine(string.Format(
                "  #{0,2}  ang {1,5:F0}deg  off {2,4:F1}A  score {3,9:F2} -> {4,9:F2}   rmsd {5,5:F2}  {6}",
                i + 1, ang, off.magnitude, s0, c.CurrentScore, c.Rmsd, good ? "OK" : "FAIL"));
        }
        sb.AppendLine(string.Format("  => success {0}/20 = {1:F0}%", ok, 100f * ok / 20));

        // 3) 全局盲搜：随机位置 + 随机朝向（证明"人在哪放"才是关键）
        sb.AppendLine();
        sb.AppendLine("-- blind: random position in whole protein + random orientation (n=20) --");
        ok = 0;
        var b = new Bounds();
        // 用蛋白包围盒撒点

        var pb = demo.ProteinMol.Bounds();
        for (int i = 0; i < 20; i++)
        {
            c.ResetToCrystal();
            var axis = new Vector3(
                (float)rnd.NextDouble() - 0.5f,
                (float)rnd.NextDouble() - 0.5f,
                (float)rnd.NextDouble() - 0.5f).normalized;
            float ang = (float)(rnd.NextDouble() * 360.0);
            c.RotateBy(Quaternion.AngleAxis(ang, axis));
            var p = new Vector3(
                pb.center.x + ((float)rnd.NextDouble() - 0.5f) * pb.size.x,
                pb.center.y + ((float)rnd.NextDouble() - 0.5f) * pb.size.y,
                pb.center.z + ((float)rnd.NextDouble() - 0.5f) * pb.size.z);
            c.MoveBy(p - c.LigandCenter);
            float s0 = c.CurrentScore;
            c.Refine(150);
            bool good = c.Rmsd < 2.0f;
            if (good) ok++;
            sb.AppendLine(string.Format("  #{0,2}  score {1,10:F2} -> {2,9:F2}   rmsd {3,6:F2}  {4}",
                i + 1, s0, c.CurrentScore, c.Rmsd, good ? "OK" : "FAIL"));
        }
        sb.AppendLine(string.Format("  => success {0}/20 = {1:F0}%", ok, 100f * ok / 20));

        Console.WriteLine(sb.ToString());
        UnityEngine.Object.DestroyImmediate(root);
    }
}

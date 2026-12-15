using System;
using System.Text;
using UnityEngine;

// ============================================================================
//  能量上色自检：撞进口袋后，配体原子的颜色必须真的被"热度"改掉，
//  而且关掉 EnergyView 后必须还原成元素本色。
//  用法：-executeMethod EnergyColorTest.Run（不要加 -nographics）
// ============================================================================
public static class EnergyColorTest
{
    public static void Run()
    {
        var sb = new StringBuilder();
        var root = new GameObject("ColorRoot");
        var demo = root.AddComponent<DockingDemo>();
        demo.Build("Assets/StreamingAssets");

        var lig = demo.Ligand;
        float[] e0 = (float[])demo.Controller.AtomContrib.Clone();
        float s0 = demo.Controller.CurrentScore;

        // 撞进口袋，让至少两颗原子有强相互作用
        demo.Controller.MoveBy(new Vector3(2.2f, 1.5f, 0f));
        demo.Energy.Enabled = true;
        for (int i = 0; i < 4; i++) demo.Energy.Refresh(0.5f);   // k=1，直接到位

        var baseCol = lig.BaseColors;
        var cur = lig.CurrentColors;
        float[] e = demo.Controller.AtomContrib;

        int tinted = 0, redder = 0;
        float maxDelta = 0f;
        for (int i = 0; i < cur.Length; i++)
        {
            float dr = cur[i].r - baseCol[i].r;
            float dg = cur[i].g - baseCol[i].g;
            float db = cur[i].b - baseCol[i].b;
            float mag = Mathf.Abs(dr) + Mathf.Abs(dg) + Mathf.Abs(db);
            if (mag > 0.02f) tinted++;
            if (e[i] > 1f && dr > 0.05f) redder++;
            if (mag > maxDelta) maxDelta = mag;
        }

        sb.AppendLine("=== ENERGY COLOR CHECK ===");
        sb.AppendLine("  配体原子 " + cur.Length + "   被染色 " + tinted + "   强相互作用且变红 " + redder
                      + "   最大色差 " + maxDelta.ToString("F2"));
        sb.AppendLine("  分数 " + s0.ToString("F3") + " → " + demo.Controller.CurrentScore.ToString("F3")
                      + "（上色不应改变分数）");

        demo.Energy.Enabled = false;
        demo.Energy.Refresh(0.01f);
        int restored = 0;
        for (int i = 0; i < cur.Length; i++)
            if (Mathf.Abs(cur[i].r - baseCol[i].r) < 0.01f
             && Mathf.Abs(cur[i].g - baseCol[i].g) < 0.01f
             && Mathf.Abs(cur[i].b - baseCol[i].b) < 0.01f) restored++;
        sb.AppendLine("  关掉后还原 " + restored + "/" + cur.Length);

        bool ok = tinted >= 3 && redder >= 1 && restored == cur.Length;
        sb.AppendLine("  判定 " + (ok ? "PASS" : "FAIL"));
        Debug.Log(sb.ToString());
        Console.WriteLine(sb.ToString());
    }
}
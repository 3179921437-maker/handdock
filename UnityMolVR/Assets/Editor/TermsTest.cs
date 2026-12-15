using System;
using System.Text;
using UnityEngine;

// ============================================================================
//  分数分解自检
//  1) 五项之和 == 总分（同一套实现，不能各算一套）
//  2) 撞进口袋时"空间排斥"必须变正、总分必须变差（分数是被排斥顶上去的）
//  3) HUD 里确实拍到了这五项
//  用法：-executeMethod TermsTest.Run   （不要加 -nographics）
// ============================================================================
public static class TermsTest
{
    public static void Run()
    {
        var sb = new StringBuilder();
        var root = new GameObject("TermsRoot");
        var demo = root.AddComponent<DockingDemo>();
        demo.Build("Assets/StreamingAssets");
        demo.RefreshHud();

        float[] t = demo.Controller.Terms;
        float sum = t[0] + t[1] + t[2] + t[3] + t[4];
        float score = demo.Controller.CurrentScore;
        sb.AppendLine("=== TERMS CHECK ===");
        sb.AppendLine("  晶体位姿  总分 " + score.ToString("F4")
                      + "   分解和 " + sum.ToString("F4")
                      + "   差 " + Mathf.Abs(sum - score).ToString("F5"));
        sb.AppendLine("  高斯1 " + t[0].ToString("F3") + "  高斯2 " + t[1].ToString("F3")
                      + "  排斥 " + t[2].ToString("F3") + "  疏水 " + t[3].ToString("F3")
                      + "  氢键 " + t[4].ToString("F3"));

        bool ok1 = Mathf.Abs(sum - score) < 0.01f;

        float repCrystal = t[2];
        demo.Controller.MoveBy(new Vector3(2.2f, 1.5f, 0f));
        demo.RefreshHud();
        float[] c = demo.Controller.Terms;
        sb.AppendLine("  撞进口袋  总分 " + demo.Controller.CurrentScore.ToString("F4")
                      + "  排斥 " + c[2].ToString("F3") + "  (晶体位姿 " + repCrystal.ToString("F3") + ")");
        bool ok2 = c[2] > repCrystal + 1f && demo.Controller.CurrentScore > score;

        string dump = DockingDemo.HudDump ?? "";
        bool ok3 = dump.Contains("terms");
        sb.AppendLine("  HUD: " + dump);
        sb.AppendLine("  判定 " + (ok1 && ok2 && ok3 ? "PASS" : "FAIL"));

        Debug.Log(sb.ToString());
        Console.WriteLine(sb.ToString());
    }
}
using System;
using System.IO;
using System.Text;
using UnityEngine;

// 文字模型看不见图，所以把"画面里应该出现什么"量化成像素数字。
// 用法：-executeMethod PixelCheck.Run，输出各层叠加后到底改变了多少像素、什么颜色。
public static class PixelCheck
{
    const int W = 1280, H = 720;

    public static void Run()
    {
        var sb = new StringBuilder();
        var root = new GameObject("DemoRoot");
        var demo = root.AddComponent<DockingDemo>();
        demo.Build("Assets/StreamingAssets");

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.Create();
        demo.Cam.targetTexture = rt;
        Debug.Log("PROBE cam enabled=" + demo.Cam.isActiveAndEnabled
                  + " target=" + (demo.Cam.targetTexture != null)
                  + " rtCreated=" + rt.IsCreated()
                  + " camDepth=" + demo.Cam.depth
                  + " cullingMask=" + demo.Cam.cullingMask
                  + " parentActive=" + demo.Cam.gameObject.activeInHierarchy);

        // 逐层叠加，每层和上一层比：差多少，就是这一层到底画出来了没有
        demo.Energy.Enabled = false;
        demo.SetFieldVisible(false);
        var basePx = Shoot(demo, rt, "/tmp/look_0_base.png");

        demo.SetFieldVisible(true);
        var cloudPx = Shoot(demo, rt, "/tmp/look_1_cloud.png");

        demo.Energy.Enabled = true;
        demo.Energy.Refresh(0.5f);
        var glowPx = Shoot(demo, rt, "/tmp/look_2_glow.png");

        demo.ToggleGhost();
        var ghostPx = Shoot(demo, rt, "/tmp/look_3_ghost.png");
        demo.ToggleGhost();

        sb.AppendLine("=== PIXEL CHECK (逐层差分, " + W + "x" + H + ") ===");
        sb.AppendLine("  能量云    : " + Diff(basePx, cloudPx));
        sb.AppendLine("  能量发光  : " + Diff(cloudPx, glowPx));
        sb.AppendLine("  晶体幽灵  : " + Diff(glowPx, ghostPx));
        sb.AppendLine("  底图亮度  : " + Luma(basePx).ToString("F1"));

        // 撞进口袋：应该出现红色火花 + 红光 + 分数变正
        demo.Controller.MoveBy(new Vector3(2.2f, 1.5f, 0f));
        demo.Energy.Refresh(0.5f);
        var clashPx = Shoot(demo, rt, "/tmp/look_4_clash.png");
        sb.AppendLine("  撞进口袋  : " + Diff(ghostPx, clashPx)
                      + "  sparks=" + demo.Sparks.Count
                      + "  clash=" + demo.Energy.ClashCount
                      + "  score=" + demo.Controller.CurrentScore.ToString("F1"));
        Console.WriteLine(sb.ToString());
        Debug.Log(sb.ToString());
    }

    static Color32[] Shoot(DockingDemo demo, RenderTexture rt, string path)
    {
        demo.EncodeFrame();
        demo.Cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        var px = tex.GetPixels32();
        UnityEngine.Object.DestroyImmediate(tex);
        return px;
    }

    static string Diff(Color32[] a, Color32[] b)
    {
        int changed = 0, greener = 0, redder = 0;
        long addLuma = 0;
        for (int i = 0; i < a.Length; i++)
        {
            int dr = (int)b[i].r - a[i].r, dg = (int)b[i].g - a[i].g, db = (int)b[i].b - a[i].b;
            if (Mathf.Abs(dr) + Mathf.Abs(dg) + Mathf.Abs(db) > 6) changed++;
            if (dg > 10 && dg > dr + 4 && dg > db + 2) greener++;
            if (dr > 12 && dr > dg + 6 && dr > db + 6) redder++;
            addLuma += (dr + dg + db) / 3;
        }
        float n = a.Length;
        return "px " + (100.0 * changed / n).ToString("F2") + "%"
             + "  +绿 " + (100.0 * greener / n).ToString("F2") + "%"
             + "  +红 " + (100.0 * redder / n).ToString("F2") + "%"
             + "  Δ亮度 " + (addLuma / n).ToString("F1");
    }

    static float Luma(Color32[] p)
    {
        long s = 0;
        for (int i = 0; i < p.Length; i++) s += (p[i].r + p[i].g + p[i].b) / 3;
        return (float)s / p.Length;
    }
}
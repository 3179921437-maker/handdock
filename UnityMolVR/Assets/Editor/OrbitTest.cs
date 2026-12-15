using System;
using System.IO;
using System.Text;
using UnityEngine;

// 验证"整个场景能转"：转 40° 画面必须变；转回来必须复原；配体世界坐标不能跟着动。
// 用法：-executeMethod OrbitTest.Run（不要加 -nographics，否则相机渲染出来是灰的）
public static class OrbitTest
{
    const int W = 1280, H = 720;

    public static void Run()
    {
        var sb = new StringBuilder();
        var root = new GameObject("DemoRoot");
        var demo = root.AddComponent<DockingDemo>();
        demo.Build("Assets/StreamingAssets");
        demo.Orbit.AllowInput = false;          // 自检里不让鼠标事件干扰

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.Create();
        demo.Cam.targetTexture = rt;

        Vector3 lig0 = demo.Controller.CurrentPositions[0];
        float score0 = demo.Controller.CurrentScore;
        Vector3 point = demo.Orbit.Point;
        float dist0 = Vector3.Distance(demo.Cam.transform.position, point);

        var a = Shoot(demo, rt, "/tmp/orbit_0.png");
        demo.Orbit.YawBy(40f);
        var b = Shoot(demo, rt, "/tmp/orbit_40.png");
        float yaw40 = demo.Orbit.Yaw;
        demo.Orbit.PitchBy(25f);
        var c = Shoot(demo, rt, "/tmp/orbit_40_p25.png");
        demo.Orbit.YawBy(-40f); demo.Orbit.PitchBy(-25f);
        var d = Shoot(demo, rt, "/tmp/orbit_back.png");

        Vector3 lig1 = demo.Controller.CurrentPositions[0];
        float score1 = demo.Controller.CurrentScore;
        float dist1 = Vector3.Distance(demo.Cam.transform.position, point);

        sb.AppendLine("=== ORBIT CHECK (" + W + "x" + H + ") ===");
        sb.AppendLine("  转 40°      : " + Pct(a, b) + "  yaw=" + yaw40.ToString("F1"));
        sb.AppendLine("  再抬 25°    : " + Pct(b, c));
        sb.AppendLine("  转回原位    : " + Pct(a, d) + "  (应≈0)");
        sb.AppendLine("  配体位移    : " + Vector3.Distance(lig0, lig1).ToString("F4") + " Å  (应为 0)");
        sb.AppendLine("  分数变化    : " + (score1 - score0).ToString("F4") + "  (应为 0)");
        sb.AppendLine("  相机距离    : " + dist0.ToString("F3") + " → " + dist1.ToString("F3") + "  (应相等)");
        sb.AppendLine("  判定        : " + ((Pct(a, b) > 3f && Pct(a, d) < 0.5f
                            && Vector3.Distance(lig0, lig1) < 1e-4f
                            && Mathf.Abs(score1 - score0) < 1e-3f) ? "PASS" : "FAIL"));

        Console.WriteLine(sb.ToString());
        Debug.Log(sb.ToString());
    }

    static double Pct(Color32[] a, Color32[] b)
    {
        int changed = 0;
        for (int i = 0; i < a.Length; i++)
        {
            int d = Mathf.Abs((int)b[i].r - a[i].r) + Mathf.Abs((int)b[i].g - a[i].g) + Mathf.Abs((int)b[i].b - a[i].b);
            if (d > 6) changed++;
        }
        return 100.0 * changed / a.Length;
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
}

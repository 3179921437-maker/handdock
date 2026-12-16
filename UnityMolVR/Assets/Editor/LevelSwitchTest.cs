using System;
using System.Text;
using UnityEngine;

// 换关后"只剩 UI、没有 3D"的复现与量化。
// 用法：-executeMethod LevelSwitchTest.Run
public static class LevelSwitchTest
{
    const int W = 640, H = 360;
    static readonly StringBuilder L = new StringBuilder();
    static int _fail;

    static void Check(bool ok, string what, string detail = "")
    {
        if (!ok) _fail++;
        L.AppendLine((ok ? "  PASS  " : "  FAIL  ") + what + (detail.Length > 0 ? "   [" + detail + "]" : ""));
    }

    static string Roots()
    {
        var sb = new StringBuilder();
        foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            sb.Append(go.name).Append(' ');
        return sb.ToString().Trim();
    }

    static int Cameras()
    {
        return Camera.allCamerasCount;
    }

    static string MainCamInfo()
    {
        var c = Camera.main;
        if (c == null) return "Camera.main=NULL";
        return c.name + " pos=" + c.transform.position.ToString("F1") + " depth=" + c.depth
               + " enabled=" + c.enabled + " active=" + c.gameObject.activeInHierarchy;
    }

    // 渲染一帧，返回"非背景色"像素占比 —— 有分子就应该明显 > 0
    static float Coverage(DockingDemo demo, RenderTexture rt, string path)
    {
        demo.DrawNow();
        demo.Cam.targetTexture = rt;
        demo.Cam.Render();
        demo.Cam.targetTexture = null;

        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;

        var px = tex.GetPixels();
        var bg = demo.Background;
        int hit = 0;
        for (int i = 0; i < px.Length; i++)
            if (Mathf.Abs(px[i].r - bg.r) + Mathf.Abs(px[i].g - bg.g) + Mathf.Abs(px[i].b - bg.b) > 0.08f)
                hit++;

        if (path != null)
        {
            var enc = tex.EncodeToPNG();
            System.IO.File.WriteAllBytes(path, enc);
        }
        UnityEngine.Object.DestroyImmediate(tex);
        return 100f * hit / px.Length;
    }

    public static void Run()
    {
        L.AppendLine("=== LEVEL SWITCH TEST ===");
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.Create();

        var root = new GameObject("FlowRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();

        L.AppendLine("-- 初始: roots=[" + Roots() + "] cams=" + Cameras());

        // ---- 第 1 关 ----
        app.StartLevel(0);
        var d1 = app.Demo;
        L.AppendLine("-- 第1关后: roots=[" + Roots() + "] cams=" + Cameras() + " main=" + MainCamInfo());
        float c1 = Coverage(d1, rt, "/tmp/lv_1.png");
        L.AppendLine("   第1关覆盖 = " + c1.ToString("F2") + "%");
        Check(c1 > 1.0f, "第1关画面有内容", c1.ToString("F2") + "%");

        // 模拟"结束关卡"：判分
        d1.Submit();
        L.AppendLine("-- 判分后: cams=" + Cameras());

        // ---- 第 2 关（用户按 N 的路径）----
        app.NextLevel();
        var d2 = app.Demo;
        L.AppendLine("-- 第2关后: roots=[" + Roots() + "] cams=" + Cameras() + " main=" + MainCamInfo());
        Check(d2 != null && d2.Level.Id == "EGFR", "切到第 2 关");

        // 关键检查：旧关卡的根物体是否还在
        int camN = Cameras();
        Check(camN == 1, "场景里只有 1 个相机", "实际 " + camN);
        int sunN = 0, proteinN = 0, backdropN = 0, ligN = 0;
        // 注意：Backdrop 是相机的子物体，不在根上——必须走整棵层级，只看根会假报 0。
        foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t.GetComponent<Light>() != null) sunN++;
                if (t.name == "Protein") proteinN++;
                if (t.name == "Ligand") ligN++;
                if (t.name == "Backdrop") backdropN++;
            }
        Check(proteinN == 1, "场景里只有 1 个 Protein", "实际 " + proteinN);
        Check(ligN == 1, "场景里只有 1 个 Ligand", "实际 " + ligN);
        Check(backdropN == 1, "场景里只有 1 个 Backdrop", "实际 " + backdropN);
        Check(sunN <= 2, "灯光没有无限累积", "实际 " + sunN);

        float c2 = Coverage(d2, rt, "/tmp/lv_2.png");
        L.AppendLine("   第2关覆盖 = " + c2.ToString("F2") + "%");
        Check(c2 > 1.0f, "第2关画面有内容", c2.ToString("F2") + "%");

        // ---- 第 3 关 ----
        app.NextLevel();
        var d3 = app.Demo;
        L.AppendLine("-- 第3关后: roots=[" + Roots() + "] cams=" + Cameras() + " main=" + MainCamInfo());
        float c3 = Coverage(d3, rt, "/tmp/lv_3.png");
        L.AppendLine("   第3关覆盖 = " + c3.ToString("F2") + "%");
        Check(c3 > 1.0f, "第3关画面有内容", c3.ToString("F2") + "%");

        L.AppendLine("=== 判定 " + (_fail == 0 ? "PASS" : "FAIL(" + _fail + ")") + " ===");
        Debug.Log(L.ToString());
        Console.WriteLine(L.ToString());

        rt.Release();
    }
}

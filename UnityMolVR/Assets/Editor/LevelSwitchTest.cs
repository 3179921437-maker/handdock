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

        // ---- 回选关（用户按 B / ESC 的路径）----
        // 这里曾经整屏全黑：RuntimeStats 挂在 HandDock 根物体上，它的 Update 把根物体
        // reparent 到关卡相机下，换关时 Teardown 先 SetActive(false) 再 Destroy 旧相机，
        // 于是 AppUI 的父链被一起关掉 —— 背景还在、文字全没、按键监听也没了。
        app.ShowSelect();
        L.AppendLine("-- 回选关后: roots=[" + Roots() + "] cams=" + Cameras() + " main=" + MainCamInfo());

        bool uiAlive = app.Ui != null && app.Ui.gameObject.activeInHierarchy;
        Check(uiAlive, "回选关后 AppUI 画布仍是激活的");

        bool handDockAlive = app.gameObject.activeInHierarchy;
        Check(handDockAlive, "回选关后 HandDock 根物体仍是激活的（否则 GameApp.Update 不再跑，按键全失效）");

        var cards = app.Ui != null ? app.Ui.transform.Find("Cards") : null;
        Check(cards != null && cards.gameObject.activeInHierarchy, "回选关后关卡列表可见");
        var cg = cards != null ? cards.GetComponent<CanvasGroup>() : null;
        Check(cg == null || cg.alpha > 0.99f, "回选关后关卡列表不透明",
              cg != null ? cg.alpha.ToString("F2") : "no group");

        Check(app.Demo == null, "回选关后关卡 Demo 已清空");

        // 再进一次关，确认从选关界面出发仍然是通的（B 出去还能再进来）
        app.StartLevel(0);
        L.AppendLine("-- 回选关后再进第1关: cams=" + Cameras() + " main=" + MainCamInfo());
        Check(app.Demo != null && app.Demo.Level.Id == "HIV-PR", "回选关后能再次进关");
        float cAgain = Coverage(app.Demo, rt, "/tmp/lv_again.png");
        L.AppendLine("   再进第1关覆盖 = " + cAgain.ToString("F2") + "%");
        Check(cAgain > 1.0f, "回选关后再进关画面有内容", cAgain.ToString("F2") + "%");

        L.AppendLine("=== 判定 " + (_fail == 0 ? "PASS" : "FAIL(" + _fail + ")") + " ===");
        Debug.Log(L.ToString());
        Console.WriteLine(L.ToString());

        rt.Release();
    }
}

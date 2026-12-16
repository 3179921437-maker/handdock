using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

// 为开题 PPT 第 6 页出一张"实机运行"截图：980x695（与原图占位一致），带 HUD。
// Unity -batchmode -quit -projectPath <p> -executeMethod SlideShot.Run
public static class SlideShot
{
    const int W = 980, H = 695;

    public static void Run()
    {
        var sb = new StringBuilder();
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.Create();

        var root = new GameObject("SlideRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();
        app.StartLevel(0);
        var demo = app.Demo;

        demo.RefreshHud();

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

        string p = "/tmp/slide_shot.png";
        File.WriteAllBytes(p, tex.EncodeToPNG());

        sb.AppendLine("=== SLIDE SHOT ===");
        sb.AppendLine("  level " + demo.Level.Id + "  atoms " + demo.ProteinMol.Atoms.Count + "/" + demo.Ligand.AtomCount);
        sb.AppendLine("  hud: " + DockingDemo.HudDump);
        sb.AppendLine("  wrote " + p + " (" + new FileInfo(p).Length + " bytes)");

        Debug.Log(sb.ToString());
        Console.WriteLine(sb.ToString());

        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
    }
}

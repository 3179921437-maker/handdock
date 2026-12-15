using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

// 离屏拍"带 HUD 的可玩原型"一张图，并输出真实数字
public static class ShotDemo
{
    const int W = 1280, H = 720;

    public static void Run()
    {
        var sb = new StringBuilder();
        var swAll = Stopwatch.StartNew();

        var root = new GameObject("DemoRoot");
        var demo = root.AddComponent<DockingDemo>();
        var prot = demo.Build("Assets/StreamingAssets");

        swAll.Stop();
        sb.AppendLine("=== DEMO SHOT ===");
        sb.AppendLine("  build: " + swAll.ElapsedMilliseconds + " ms");
        sb.AppendLine("  protein atoms " + prot.Atoms.Count + "  ligand atoms " + demo.Ligand.AtomCount);
        sb.AppendLine("  " + MoleculeRenderer.InitLog);
        sb.AppendLine("  score " + demo.Controller.CurrentScore.ToString("F3")
                      + "   rmsd " + demo.Controller.Rmsd.ToString("F3")
                      + "   pairs " + demo.Controller.TestedPairs);

        demo.RefreshHud();
        sb.AppendLine("  hud: " + DockingDemo.HudDump);

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        demo.Cam.targetTexture = rt;

        demo.Energy.Refresh(0.5f);

        var t = Stopwatch.StartNew();
        demo.EncodeFrame();
        demo.Cam.Render();
        t.Stop();

        sb.AppendLine("  draw calls " + demo.Protein.DrawCallsThisFrame + " + " + demo.Ligand.DrawCallsThisFrame);
        sb.AppendLine("  render " + t.Elapsed.TotalMilliseconds.ToString("F2") + " ms");

        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        const string outPath = "/tmp/demo_1hvr.png";
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        sb.AppendLine("  png " + outPath + " (" + new FileInfo(outPath).Length + " bytes)");

        Console.WriteLine(sb.ToString());
        UnityEngine.Debug.Log(sb.ToString());
    }
}

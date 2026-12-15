using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

public static class ClipSweep
{
    const int W = 640, H = 360;
    public static void Run()
    {
        var sb = new StringBuilder();
        foreach (float fr in new float[] { 12f, 15f, 18f })
        {
            var root = new GameObject("R");
            var demo = root.AddComponent<DockingDemo>();
            // 必须在 Build 之前设：Build 内部据此算相机取景
            demo.FocusRadius = fr;
            demo.ClipOffset = 3f;
            demo.Build("Assets/StreamingAssets");
            demo.RefreshHud();

            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 2;
            demo.Cam.targetTexture = rt;
            var cb = new CommandBuffer();
            demo.Protein.AppendTo(cb);
            demo.Ligand.AppendTo(cb);
            demo.Cam.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, cb);
            demo.Cam.Render();
            demo.Cam.RemoveAllCommandBuffers();

            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string p = "/tmp/focus_" + fr.ToString("F0") + ".png";
            File.WriteAllBytes(p, tex.EncodeToPNG());
            sb.AppendLine(p + " " + new FileInfo(p).Length);
            UnityEngine.Object.DestroyImmediate(root);
        }
        Console.WriteLine(sb.ToString());
    }
}

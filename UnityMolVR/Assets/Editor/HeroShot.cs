using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

// ============================================================================
//  拍"一看就是实机运行"的整屏截图：带 HUD、带口袋层次、1280x720
//    Unity -batchmode -quit -projectPath <p> -executeMethod HeroShot.Run
// ============================================================================

public static class HeroShot
{
    const int W = 1280, H = 720;

    public static void Run()
    {
        var sb = new StringBuilder();
        var variants = new (float focus, float clip, float lig, string name, Vector3 dir)[]
        {
            (16f, 3f, 0.42f, "A", new Vector3(0.52f, 0.34f, -1f)),
            (22f, 4f, 0.42f, "B", new Vector3(0.52f, 0.34f, -1f)),
            (26f, 5f, 0.46f, "C", new Vector3(0.52f, 0.34f, -1f)),
            (20f, 4f, 0.44f, "D", new Vector3(0.15f, 0.55f, -1f)),
        };

        foreach (var v in variants)
        {
            try { Shoot(sb, v.focus, v.clip, v.lig, v.name, v.dir); }
            catch (Exception e) { sb.AppendLine(v.name + " EXCEPTION: " + e); }
        }
        Debug.Log(sb.ToString());
        Console.WriteLine(sb.ToString());
    }

    static void Shoot(StringBuilder sb, float focus, float clip, float ligScale, string name, Vector3 dir)
    {
        var root = new GameObject("HeroRoot_" + name);
        var demo = root.AddComponent<DockingDemo>();
        demo.FocusRadius = focus;
        demo.ClipOffset = clip;
        demo.LigandAtomScale = ligScale;
        demo.Build("Assets/StreamingAssets");

        // 相机方向按变体重摆，距离沿用 FocusRadius 取景
        var lig = demo.Ligand;
        Vector3 center = lig.transform.position + Vector3.zero;
        var cam = demo.Cam;
        var b = demo.ProteinMol.Bounds();
        Vector3 target = demo.Controller.LigandCenter;
        float radius = focus * 1.35f;
        cam.transform.position = target + dir.normalized * (radius * demo.FramingDistance);
        cam.transform.LookAt(target, Vector3.up);

        demo.RefreshHud();

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;

        var cb = new CommandBuffer();
        demo.Protein.AppendTo(cb);
        demo.Ligand.AppendTo(cb);
        cam.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, cb);
        cam.Render();
        cam.RemoveAllCommandBuffers();

        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        string p = "/tmp/hero_" + name + ".png";
        File.WriteAllBytes(p, tex.EncodeToPNG());

        sb.AppendLine("--- " + name + " --- focus " + focus + " clip " + clip
            + " atoms " + demo.ProteinMol.Atoms.Count + "/" + demo.Ligand.AtomCount
            + " drawcalls " + demo.Protein.DrawCallsThisFrame + "+" + demo.Ligand.DrawCallsThisFrame);
        sb.AppendLine("  hud: " + DockingDemo.HudDump);
        sb.AppendLine("  wrote " + p + " (" + new FileInfo(p).Length + " bytes)");

        UnityEngine.Object.DestroyImmediate(root);
    }
}

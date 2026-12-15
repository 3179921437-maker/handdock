using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

// 规模测试：整条蛋白全原子渲染 + 打分耗时，用来回答"PICO Neo 3 上跑不跑得动"
public static class ScaleTest
{
    const string DATA = "Assets/StreamingAssets/";
    const int W = 1280, H = 720;

    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== SCALE TEST ===");
        sb.AppendLine("unity=" + Application.unityVersion + "  gfx=" + SystemInfo.graphicsDeviceType
                      + "  gpu=" + SystemInfo.graphicsDeviceName);

        Shoot(sb, "1HVR.pdb", "XK2", "/tmp/scale_1hvr.png", false);
        Shoot(sb, "1M17.pdb", "AQ4", "/tmp/scale_1m17.png", false);
        Shoot(sb, "6LU7.pdb", "02J", "/tmp/scale_6lu7.png", false);
        Shoot(sb, "6VXX.pdb", null, "/tmp/scale_6vxx.png", true);

        Debug.Log(sb.ToString());
        Console.WriteLine(sb.ToString());
    }

    static void Shoot(StringBuilder sb, string file, string ligRes, string outPath, bool skipLigand)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var prot = PdbLoader.Parse(DATA + file, null, false);
        long parseMs = sw.ElapsedMilliseconds;

        Molecule lig = null;
        if (!skipLigand && ligRes != null)
        {
            try { lig = PdbLoader.Parse(DATA + file, ligRes, false); } catch { lig = null; }
        }

        var goP = new GameObject("P_" + file);
        var pr = goP.AddComponent<MoleculeRenderer>();
        pr.EnsureInit();
        pr.AtomScale = 0.28f;
        pr.ShowHydrogens = false;
        pr.SetMolecule(prot);

        MoleculeRenderer lr = null;
        if (lig != null && lig.Atoms.Count > 0)
        {
            var goL = new GameObject("L_" + file);
            lr = goL.AddComponent<MoleculeRenderer>();
            lr.EnsureInit();
            lr.AtomScale = 0.42f;
            lr.SetMolecule(lig);
        }

        // 打分耗时（整条蛋白 × 配体，网格加速）
        double scoreMs = -1; int tested = 0; float score = 0;
        if (lig != null && lig.Atoms.Count > 0)
        {
            var grid = new AtomGrid(prot.Positions(), prot.Types());
            var lp = lig.Positions(); var lt = lig.Types();
            for (int i = 0; i < 3; i++) grid.Score(lp, lt);          // 预热
            const int N = 60;
            var t0 = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < N; i++) score = grid.Score(lp, lt);
            t0.Stop();
            scoreMs = t0.Elapsed.TotalMilliseconds / N;
            tested = grid.LastTestedPairs;
        }

        // ---- 渲染 ----
        var camGo = new GameObject("Cam");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f, 1f);
        cam.fieldOfView = 38f;
        cam.nearClipPlane = 0.5f;
        cam.farClipPlane = 5000f;

        var center = prot.Centroid();
        float radius = 1f;
        var b = prot.Bounds();
        radius = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * 0.5f;
        var dir = new Vector3(0.5f, 0.38f, -1f).normalized;
        cam.transform.position = center + dir * (radius * 2.55f);
        cam.transform.LookAt(center);

        var lightGo = new GameObject("Sun");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(38f, 32f, 0f);
        light.intensity = 1.2f;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.30f, 0.32f, 0.38f);

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;

        var cb = new CommandBuffer();
        pr.AppendTo(cb);
        if (lr != null) lr.AppendTo(cb);
        int dcP = pr.DrawCallsThisFrame, dcL = lr != null ? lr.DrawCallsThisFrame : 0;

        var tR = System.Diagnostics.Stopwatch.StartNew();
        cam.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, cb);
        cam.Render();
        cam.RemoveAllCommandBuffers();
        tR.Stop();

        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        long bytes = new FileInfo(outPath).Length;

        sb.AppendLine("--- " + file + " ---");
        sb.AppendLine(string.Format("  atoms: protein {0}  ligand {1}   (parse {2} ms)",
            prot.Atoms.Count, lig != null ? lig.Atoms.Count : 0, parseMs));
        sb.AppendLine(string.Format("  draw calls: {0} + {1} = {2}   render {3:F2} ms",
            dcP, dcL, dcP + dcL, tR.Elapsed.TotalMilliseconds));
        if (scoreMs >= 0)
            sb.AppendLine(string.Format("  score: {0:F3} kcal/mol   {1:F3} ms/frame   pairs tested {2}", score, scoreMs, tested));
        sb.AppendLine(string.Format("  png {0} ({1} bytes)", outPath, bytes));

        UnityEngine.Object.DestroyImmediate(goP);
        if (lr != null) UnityEngine.Object.DestroyImmediate(lr.gameObject);
        UnityEngine.Object.DestroyImmediate(camGo);
        UnityEngine.Object.DestroyImmediate(lightGo);
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
    }
}

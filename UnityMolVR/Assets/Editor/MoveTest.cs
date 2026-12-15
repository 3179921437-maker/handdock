using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

// ============================================================================
//  可验证性测试：证明"人动配体，画面真的动，分数也真的变"
//  —— 这是上一版最要命的缺口：Recompute 算出了新坐标却没人推给渲染器。
//
//  Unity -batchmode -quit -projectPath <proj> -executeMethod MoveTest.Run
// ============================================================================
public static class MoveTest
{
    const int W = 960, H = 540;

    public static void Run()
    {
        var sb = new StringBuilder();
        var sw = Stopwatch.StartNew();

        var root = new GameObject("DemoRoot");
        var demo = root.AddComponent<DockingDemo>();
        var prot = demo.Build("Assets/StreamingAssets");
        sb.AppendLine("=== MOVE TEST ===");
        sb.AppendLine("  build " + sw.ElapsedMilliseconds + " ms   atoms " + prot.Atoms.Count
                      + " / ligand " + demo.Ligand.AtomCount);

        // ---- 1. 逐原子贡献必须能把总分加回来 ----
        var c = demo.Controller;
        float sum = 0f;
        for (int i = 0; i < c.AtomContrib.Length; i++) sum += c.AtomContrib[i];
        sb.AppendLine("  score " + c.CurrentScore.ToString("F4")
                      + "  sum(contrib) " + sum.ToString("F4")
                      + "  diff " + Mathf.Abs(sum - c.CurrentScore).ToString("E2"));
        bool contribOk = Mathf.Abs(sum - c.CurrentScore) < 1e-3f;

        // ---- 2. 与朴素 O(N*M) 打分对账 ----
        var lig = demo.Ligand;
        float naive = VinaScoring.ScoreNaive(c.CurrentPositions, c.LigandTypes3,
                                             prot.Positions(), prot.Types());
        sb.AppendLine("  naive " + naive.ToString("F4") + "  grid " + c.CurrentScore.ToString("F4"));
        bool naiveOk = Mathf.Abs(naive - c.CurrentScore) < 1e-2f;

        // ---- 3. 移动配体 → 画面必须变 ----
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        demo.Cam.targetTexture = rt;

        demo.Energy.Refresh(0.5f);          // batchmode 没有 Update，手动让它把颜色算出来
        var pxA = RenderPixels(demo, rt);
        Vector3 centerA = c.LigandCenter;

        var swMove = Stopwatch.StartNew();
        c.MoveBy(new Vector3(2.5f, 1.2f, 0f));
        swMove.Stop();

        demo.Energy.Refresh(0.5f);
        var pxB = RenderPixels(demo, rt);
        Vector3 centerB = c.LigandCenter;

        int diff = 0;
        for (int i = 0; i < pxA.Length; i++)
        {
            int d = Mathf.Abs(pxA[i].r - pxB[i].r) + Mathf.Abs(pxA[i].g - pxB[i].g) + Mathf.Abs(pxA[i].b - pxB[i].b);
            if (d > 6) diff++;
        }
        float changedPct = 100f * diff / pxA.Length;

        sb.AppendLine("  move " + (centerB - centerA).magnitude.ToString("F3") + " A"
                      + "  in " + swMove.Elapsed.TotalMilliseconds.ToString("F2") + " ms");
        sb.AppendLine("  pixels changed " + diff + " / " + pxA.Length
                      + "  (" + changedPct.ToString("F2") + "%)");
        sb.AppendLine("  score now " + c.CurrentScore.ToString("F3")
                      + "  rmsd " + c.Rmsd.ToString("F3"));

        // ---- 4. 每帧打分开销 ----
        var swScore = Stopwatch.StartNew();
        const int N = 200;
        for (int i = 0; i < N; i++)
        {
            c.MoveBy(new Vector3(0.01f, 0f, 0f));
        }
        swScore.Stop();
        sb.AppendLine("  scoring " + (swScore.Elapsed.TotalMilliseconds / N).ToString("F3")
                      + " ms/pose (incl. colour arrays)");

        // ---- 5. 落盘两张图，便于人眼复核 ----
        SavePng(rt, "/tmp/move_a.png");
        c.MoveBy(new Vector3(-2.5f, -1.2f, 0f));
        RenderPixels(demo, rt);
        SavePng(rt, "/tmp/move_b.png");

        bool moveOk = changedPct > 0.3f && (centerB - centerA).magnitude > 2f;
        sb.AppendLine("  --- 效果层 ---");
        sb.AppendLine("  " + (demo.FieldLog ?? "no field"));
        sb.AppendLine("  field points " + (demo.FieldPoints != null ? demo.FieldPoints.Count : 0)
                      + "  sparks " + (demo.Sparks != null ? demo.Sparks.Count : 0)
                      + "  clash " + demo.Energy.ClashCount
                      + "  peak " + demo.Energy.PeakClash.ToString("F2"));
        sb.AppendLine("  glow: " + GlowPoints.InitLog + " / " + EnergyAudio.InitLog);
        sb.AppendLine("  field log: " + PocketField.Log);

        sb.AppendLine("  RESULT contrib=" + (contribOk ? "PASS" : "FAIL")
                      + " naive=" + (naiveOk ? "PASS" : "FAIL")
                      + " visual=" + (moveOk ? "PASS" : "FAIL")
                      + " drawcalls " + demo.Protein.DrawCallsThisFrame + "+" + demo.Ligand.DrawCallsThisFrame);
        Console.WriteLine(sb.ToString());
        UnityEngine.Debug.Log(sb.ToString());
    }

    static Color32[] RenderPixels(DockingDemo demo, RenderTexture rt)
    {
        demo.EncodeFrame();
        demo.Cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        var px = tex.GetPixels32();
        UnityEngine.Object.DestroyImmediate(tex);
        return px;
    }

    static void SavePng(RenderTexture rt, string path)
    {
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }
}
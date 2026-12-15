using System.Diagnostics;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// 实测性能：绘制批次、每帧 CPU（打分+打包实例矩阵+刷新 HUD）、整帧提交（Camera.Render）。
/// 用法：-executeMethod PerfCheck.Run （必须不要带 -nographics）
/// </summary>
public static class PerfCheck
{
    public static void Run()
    {
        var go = new GameObject("PerfRoot");
        var demo = go.AddComponent<DockingDemo>();
        var lv = DockingLevels.Get(3);          // 第 4 关：6VXX，22812 原子
        demo.ProteinFile = lv.Pdb;
        demo.LigandResName = lv.Ligand;
        demo.LigandResSeq = lv.LigandSeq;
        demo.LigandChain = lv.LigandChain;

        var sw = Stopwatch.StartNew();
        demo.Build(Application.streamingAssetsPath);
        demo.ApplyLevel(lv);
        sw.Stop();
        long buildMs = sw.ElapsedMilliseconds;

        // ---- 绘制批次：清空计数后重放一次打包 ----
        demo.EncodeFrame();
        int draws = demo.Protein.DrawCallsThisFrame + demo.Ligand.DrawCallsThisFrame;
        // 特效层各是一到两次 DrawMeshInstanced，固定开销，不单独计数

        // ---- 每帧 CPU：打分 + 打包 + HUD ----
        const int N = 200;
        demo.Controller.MoveBy(Vector3.zero);   // 预热
        sw.Restart();
        for (int i = 0; i < N; i++)
        {
            demo.Controller.MoveBy(Vector3.zero);
            demo.EncodeFrame();
            demo.RefreshHud();
        }
        sw.Stop();
        double cpuMs = sw.Elapsed.TotalMilliseconds / N;

        // ---- 整帧提交：1280x720 ----（渲染到 RT，把 GPU 提交也计进去）
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        rt.Create();
        demo.Cam.targetTexture = rt;
        demo.Cam.Render();                       // 预热（编译着色器）
        const int M = 30;
        sw.Restart();
        for (int i = 0; i < M; i++) demo.Cam.Render();
        sw.Stop();
        double renderMs = sw.Elapsed.TotalMilliseconds / M;
        demo.Cam.targetTexture = null;
        rt.Release();

        var sb = new StringBuilder();
        sb.AppendLine("=== PERF (" + lv.Id + ", 蛋白原子 " + demo.Protein.AtomCount + ", 配体原子 " + demo.Ligand.AtomCount + ") ===");
        sb.AppendLine("  首次构建（解析+建网格+网格化打分）: " + buildMs + " ms");
        sb.AppendLine("  绘制批次: 蛋白 " + demo.Protein.DrawCallsThisFrame + " + 配体 " + demo.Ligand.DrawCallsThisFrame
                      + " = " + draws + "  （能量云/幽灵/火花各自 1–2 批）");
        sb.AppendLine("  每帧 CPU（打分+打包+HUD）: " + cpuMs.ToString("F3") + " ms");
        sb.AppendLine("  整帧提交 1280x720: " + renderMs.ToString("F3") + " ms");
        Debug.Log(sb.ToString());
    }
}

using System.Text;
using UnityEngine;
using UnityEngine.UI;

// 「序章 · 尺度之旅」6 站实机截图：-executeMethod ShotScale.Run -quit（不要 -nographics）
// 每站一张 /tmp/scale_stageN.png，另出 dive / reveal 转场中段各一张。
public static class ShotScale
{
    const int W = 1280, H = 720;

    static void Shoot(ScaleJourney sj, RenderTexture rt, string path)
    {
        var canvas = sj.Canvas;
        var prevMode = canvas.renderMode;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = sj.Cam;
        canvas.planeDistance = 1.2f;
        Canvas.ForceUpdateCanvases();

        sj.Cam.targetTexture = rt;
        sj.Cam.Render();
        sj.Cam.targetTexture = null;
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        canvas.renderMode = prevMode;
        canvas.worldCamera = prevMode == RenderMode.ScreenSpaceCamera ? sj.Cam : null;
    }

    public static void Run()
    {
        AnimEnv.Reset();
        AnimEnv.Force = false;
        GameApp.KeyProbe = null;
        ScaleJourney.DisableModelResources = false;

        var sb = new StringBuilder();
        sb.AppendLine("=== SHOT SCALE ===");

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.Create();

        var root = new GameObject("ShotScaleRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();
        app.StartScaleJourney();

        var sj = ScaleJourney.I;
        if (sj == null)
        {
            sb.AppendLine("  FAIL no ScaleJourney");
            Debug.Log(sb.ToString());
            return;
        }

        for (int stage = 0; stage < ScaleJourney.StageCount; stage++)
        {
            if (sj.StageIndex != stage)
                sb.AppendLine("  WARN stage index=" + sj.StageIndex + " expected " + stage);

            string p = "/tmp/scale_stage" + stage + ".png";
            Shoot(sj, rt, p);
            sb.AppendLine("  stage " + stage + " -> " + p + "  (" + sj.TitleText + " | " + sj.PromptText + ")");

            if (stage < ScaleJourney.PickStageCount)
            {
                if (!sj.PickTarget())
                    sb.AppendLine("  WARN cannot pick stage " + stage);
                // 转场在 AnimEnv.On=false 时瞬时完成；保险起见把时间推进一下
                sj.StepTransition(1f);
                Canvas.ForceUpdateCanvases();
            }
        }

        sb.AppendLine("  final stage=" + sj.StageIndex + " title=" + sj.TitleText);
        Debug.Log(sb.ToString());

        // 转场中段：回选关重进阶段 0，dive 0.45s，然后进入下一站的 reveal 0.55s
        sj.BackToSelect();
        app.StartScaleJourney();
        sj = ScaleJourney.I;
        if (sj == null) { sb.AppendLine("  FAIL cannot restart scale journey"); Debug.Log(sb.ToString()); return; }
        AnimEnv.Force = true;
        sj.PickTarget();
        sj.StepTransition(0.45f);
        Shoot(sj, rt, "/tmp/scale_dive_mid.png");
        sj.StepTransition(0.5f);
        Shoot(sj, rt, "/tmp/scale_reveal_start.png");
        sj.StepTransition(0.55f);
        Shoot(sj, rt, "/tmp/scale_reveal_mid.png");
        sj.StepTransition(1f);
        AnimEnv.Reset();

        rt.Release();
    }
}

using System.Text;
using UnityEngine;
using UnityEngine.UI;

// 「尺度之旅」6 站实机截图：-executeMethod ShotScale.Run -quit（不要 -nographics）
// 每站一张 /tmp/scale_stageN.png，另出一张 stage 0 答对的反馈态 /tmp/scale_stage0_ok.png。
public static class ShotScale
{
    const int W = 1280, H = 720;
    static readonly int[] Correct = { 1, 0, 0, 2, 0 };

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

        for (int stage = 0; stage < 6; stage++)
        {
            if (sj.StageIndex != stage)
                sb.AppendLine("  WARN stage index=" + sj.StageIndex + " expected " + stage);

            string p = "/tmp/scale_stage" + stage + ".png";
            Shoot(sj, rt, p);
            sb.AppendLine("  stage " + stage + " -> " + p + "  (" + sj.TitleText + " | " + sj.QuestionText + ")");

            if (stage == 0)
            {
                if (sj.Answer(Correct[stage]))
                    sb.AppendLine("  stage 0 answer ok, feedback=" + sj.FeedbackText);
                Shoot(sj, rt, "/tmp/scale_stage0_ok.png");
            }

            if (stage < 5)
            {
                if (!sj.AwaitingContinue && !sj.Answer(Correct[stage]))
                    sb.AppendLine("  WARN cannot answer stage " + stage);
                if (sj.AwaitingContinue) sj.Continue();
                // 转场在 AnimEnv.On=false 时瞬时完成；保险起见把时间推进一下
                sj.StepTransition(1f);
                Canvas.ForceUpdateCanvases();
            }
        }

        sb.AppendLine("  final stage=" + sj.StageIndex + " title=" + sj.TitleText);
        Debug.Log(sb.ToString());

        // 清掉 PlayerPrefs 可能留下的记录（本脚本不进关、不判分，理论上没有）
        rt.Release();
    }
}

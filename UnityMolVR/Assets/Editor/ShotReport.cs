using System.IO;
using UnityEngine;

// 截「学习档案 · 监管台」一张：-executeMethod ShotReport.Run -quit（不要 -nographics）
public static class ShotReport
{
    const int W = 1280, H = 720;

    static void Shoot(Camera cam, RenderTexture rt, string path)
    {
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    public static void Run()
    {
        AnimEnv.Reset();
        AnimEnv.Force = false;

        // 从干净档案开始
        foreach (var lv in DockingLevels.All)
        {
            PlayerPrefs.DeleteKey("handdock.best." + lv.Id);
            PlayerPrefs.DeleteKey("handdock.att." + lv.Id);
            PlayerPrefs.DeleteKey("handdock.last." + lv.Id);
        }
        PlayerPrefs.Save();

        var root = new GameObject("ShotReportRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();

        // 造三种状态：已达标 / 练习中 / 练习中 / 未开始
        app.StartLevel(0);
        app.Demo.Submit();                                 // RMSD≈0 → 已达标 ✓
        app.ShowSelect();
        app.StartLevel(1);
        app.Demo.Controller.MoveBy(new Vector3(4.6f, 0f, 0f));
        app.Demo.Submit();                                 // 不达标 → 练习中
        app.ShowSelect();
        app.StartLevel(2);
        app.Demo.Controller.MoveBy(new Vector3(3.1f, 0f, 0f));
        app.Demo.Submit();
        app.ShowSelect();

        var camGo = new GameObject("ShotCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.031f, 0.039f, 0.063f, 1f);
        cam.cullingMask = ~0;
        cam.orthographic = true;
        cam.depth = -10;

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.Create();
        cam.targetTexture = rt;

        app.Ui.renderMode = RenderMode.ScreenSpaceCamera;
        app.Ui.worldCamera = cam;
        app.Ui.planeDistance = 1f;

        app.ShowReport();
        Canvas.ForceUpdateCanvases();
        Shoot(cam, rt, "/tmp/ui_report.png");

        app.HideReport();
        // 不留数据
        foreach (var lv in DockingLevels.All)
        {
            PlayerPrefs.DeleteKey("handdock.best." + lv.Id);
            PlayerPrefs.DeleteKey("handdock.att." + lv.Id);
            PlayerPrefs.DeleteKey("handdock.last." + lv.Id);
        }
        PlayerPrefs.Save();
        Debug.Log("SHOTREPORT ok /tmp/ui_report.png");
    }
}

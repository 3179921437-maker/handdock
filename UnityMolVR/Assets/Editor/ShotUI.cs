using System.IO;
using UnityEngine;

// 把"选关界面"和"进关后的 HUD"各截一张，供视觉复核（文字模型自己看不见图，交给视觉桥）。
// 用法：-executeMethod ShotUI.Run   不要加 -nographics
public static class ShotUI
{
    const int W = 1280, H = 720;

    public static void Run()
    {
        var root = new GameObject("ShotRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();

        // ---- 选关界面：Overlay 画布不会进相机，临时改成 ScreenSpaceCamera 才能截到 ----
        var camGo = new GameObject("ShotCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.031f, 0.039f, 0.063f, 1f);
        cam.cullingMask = ~0;   // 之前设 0，把 UI 层一起裁掉了 → 截出来是纯色
        cam.orthographic = true;
        cam.depth = -10;

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.Create();
        cam.targetTexture = rt;

        app.Ui.renderMode = RenderMode.ScreenSpaceCamera;
        app.Ui.worldCamera = cam;
        app.Ui.planeDistance = 1f;
        Shoot(cam, rt, "/tmp/ui_select.png");

        // ---- 第 1 关：HUD 本来就是 ScreenSpaceCamera，直接截 ----
        app.StartLevel(0);
        var demo = app.Demo;
        // 进关后 AppUI 的选关内容已隐藏；把它的相机也指向 demo 相机，保证不抢渲染
        app.Ui.worldCamera = demo.Cam;
        demo.Cam.targetTexture = rt;
        Shoot(demo.Cam, rt, "/tmp/ui_level1.png");

        // ---- 第 1 关：开能量云 + 幽灵后的满配画面 ----
        if (RuntimeStats.I != null)
        {
            var st = RuntimeStats.I;
            st.transform.SetParent(demo.Cam.transform, false);
            st.transform.localPosition = RuntimeStats.PanelLocal;
            st.transform.localRotation = Quaternion.identity;
            st.ForceRefresh();
            Debug.Log("SHOTUI stats=[" + st.name + "]");
        }
        demo.SetFieldVisible(true);
        demo.Energy.Refresh(0.5f);
        demo.ToggleGhost();
        Shoot(demo.Cam, rt, "/tmp/ui_level1_fx.png");

        Debug.Log("SHOTUI ok select/level1/fx");
    }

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
}
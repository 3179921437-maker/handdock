using UnityEngine;
using System.IO;

// 世界空间 UI 的"看得见"证据（编辑器里渲染，不依赖播放器，也不需要头显）。
//   VrRig.SimXr = true → 画布按 XR 方式转 world-space，然后从相机渲染一帧存 PNG。
// 用法：-executeMethod XrShotTest.Run
public static class XrShotTest
{
    public static void Run()
    {
        VrRig.SimXr = true;
        var root = new GameObject("XrShotRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();

        Shot(Camera.main, "/tmp/xr_select.png");

        app.StartLevel(0);
        Shot(app.Demo != null ? app.Demo.Cam : Camera.main, "/tmp/xr_hud.png");

        Debug.Log("RESULT xrshot=DONE");
    }

    static void Shot(Camera cam, string path)
    {
        if (cam == null) { Debug.Log("RESULT xrshot=FAIL no camera " + path); return; }
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = prev;

        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        Debug.Log("RESULT xrshot saved " + path);
    }
}
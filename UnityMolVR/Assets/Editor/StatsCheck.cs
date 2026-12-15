using System.IO;
using UnityEngine;
using UnityEngine.UI;

// 验证运行时自检面板：几何是否在视野内、文字是否溢出、真的有没有画到像素上。
// 方法：同一机位拍两张（面板开/关）做差分，变化的像素就是面板本身。
public static class StatsCheck
{
    const int W = 1280, H = 720;

    public static void Run()
    {
        var root = new GameObject("StatsRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();
        app.StartLevel(0);
        var demo = app.Demo;
        var st = RuntimeStats.I;
        if (st == null) { Debug.Log("STATSCHECK fail: no RuntimeStats"); return; }

        st.transform.SetParent(demo.Cam.transform, false);
        st.transform.localPosition = RuntimeStats.PanelLocal;
        st.transform.localRotation = Quaternion.identity;
        st.ForceRefresh();

        var canvas = st.GetComponentInChildren<Canvas>();
        var text = st.GetComponentInChildren<Text>();
        Canvas.ForceUpdateCanvases();

        // ---- 几何 ----
        float dist = Vector3.Distance(demo.Cam.transform.position, canvas.transform.position);
        Vector3 halfH = canvas.transform.up * (canvas.GetComponent<RectTransform>().rect.height * 0.5f * canvas.transform.lossyScale.y);
        Vector3 halfW = canvas.transform.right * (canvas.GetComponent<RectTransform>().rect.width * 0.5f * canvas.transform.lossyScale.x);
        float vfov = 2f * Mathf.Atan(Mathf.Tan(demo.Cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
        float hFov = 2f * Mathf.Atan(Mathf.Tan(vfov * 0.5f * Mathf.Deg2Rad) * demo.Cam.aspect) * Mathf.Rad2Deg;
        float panelH = halfH.magnitude * 2f, panelW = halfW.magnitude * 2f;
        float angH = 2f * Mathf.Atan(panelH * 0.5f / dist) * Mathf.Rad2Deg;
        float angW = 2f * Mathf.Atan(panelW * 0.5f / dist) * Mathf.Rad2Deg;

        // 四角是否都在视野内
        Vector3[] corners = new Vector3[4];
        canvas.GetComponent<RectTransform>().GetWorldCorners(corners);
        int inside = 0; float minVp = 9f, maxVp = -9f;
        foreach (var c in corners)
        {
            var vp = demo.Cam.WorldToViewportPoint(c);
            bool ok = vp.z > 0 && vp.x > 0.02f && vp.x < 0.98f && vp.y > 0.02f && vp.y < 0.98f;
            if (ok) inside++;
            minVp = Mathf.Min(minVp, vp.x); maxVp = Mathf.Max(maxVp, vp.x);
        }

        Debug.Log($"STATSCHECK cam fov={demo.Cam.fieldOfView:F1} aspect={demo.Cam.aspect:F3} rect={demo.Cam.rect} lossyScale={canvas.transform.lossyScale} canvasLocal={canvas.transform.localPosition} statsLocal={st.transform.localPosition}");
        foreach (var c in corners)
            Debug.Log($"STATSCHECK corner {c} vp={demo.Cam.WorldToViewportPoint(c)}");
        Debug.Log($"STATSCHECK dist={dist:F3}m panel={panelW:F3}x{panelH:F3}m ang={angW:F1}°x{angH:F1}° (cam {hFov:F1}°x{vfov:F1}°) corners_inside={inside}/4 vp_x={minVp:F2}..{maxVp:F2}");
        Debug.Log($"STATSCHECK text prefW={text.preferredWidth:F0}px prefH={text.preferredHeight:F0}px rectW={text.rectTransform.rect.width:F0}px rectH={text.rectTransform.rect.height:F0}px overflow={text.preferredWidth > text.rectTransform.rect.width + 1 || text.preferredHeight > text.rectTransform.rect.height + 1}");
        Debug.Log("STATSCHECK content=[" + text.text.Replace("\n", " / ") + "]");

        // ---- 像素差分 ----
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
        rt.Create();
        var oldTarget = demo.Cam.targetTexture;
        demo.Cam.targetTexture = rt;
        var on = Shoot(demo.Cam, rt);
        canvas.enabled = false;
        var off = Shoot(demo.Cam, rt);
        demo.Cam.targetTexture = oldTarget;

        int diff = 0, x0 = W, x1 = -1, y0 = H, y1 = -1;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                var ca = on.GetPixel(x, y); var cb = off.GetPixel(x, y);
                if (Mathf.Abs(ca.r - cb.r) + Mathf.Abs(ca.g - cb.g) + Mathf.Abs(ca.b - cb.b) > 0.02f)
                {
                    diff++;
                    if (x < x0) x0 = x; if (x > x1) x1 = x;
                    if (y < y0) y0 = y; if (y > y1) y1 = y;
                }
            }
        Debug.Log($"STATSCHECK pixel diff={diff} ({100f * diff / (W * H):F2}%) bbox=({x0},{y0})-({x1},{y1}) size={x1 - x0 + 1}x{y1 - y0 + 1}");
        Debug.Log(diff > 3000 && inside == 4 ? "RESULT stats=PASS" : "RESULT stats=FAIL");
    }

    static Texture2D Shoot(Camera cam, RenderTexture rt)
    {
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        return tex;
    }
}

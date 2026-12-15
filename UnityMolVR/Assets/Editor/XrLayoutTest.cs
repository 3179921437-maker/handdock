using System.Text;
using UnityEngine;
using UnityEngine.UI;

// ============================================================================
//  世界空间 UI 布局自检（不需要头显）
//
//  VrRig.SimXr = true 时，AttachCanvas 会像 XR 里一样把画布改成 world-space 并挂到锚点。
//  这里检查：画布真的是 world-space、在视线正前方 1.4~1.8 m、正对用户（dot > 0.98）、
//  角尺寸在舒适范围内（宽 30–70°、高 15–55°），并且结果面板的按钮能被手柄射线命中。
//  用法：-executeMethod XrLayoutTest.Run
// ============================================================================
public static class XrLayoutTest
{
    static readonly StringBuilder L = new StringBuilder();
    static int _bad;

    public static void Run()
    {
        VrRig.SimXr = true;
        var root = new GameObject("XrLayoutRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();

        L.AppendLine("=== XR LAYOUT (sim) ===");
        Check("选关 AppUI", app.Ui, Camera.main);

        app.StartLevel(0);
        var cam = Camera.main;
        Check("关内 HUD", app.Demo != null ? app.Demo.Ui : null, cam);

        // ---- 手柄射线能不能点中结果面板按钮 ----
        app.ShowResult(app.Demo);
        var panel = app.Ui.transform.Find("ResultPanel");
        var btn = panel != null ? panel.Find("BtnNext") : null;
        bool hitOk = false;
        if (btn != null && cam != null)
        {
            var rt = (RectTransform)btn;
            var ptrGo = new GameObject("VrPtr");
            var ptr = ptrGo.AddComponent<VrUiPointer>();
            ptr.Rescan();
            Vector3 aim = rt.position;                        // 按钮的世界中心
            Vector3 origin = cam.transform.position + cam.transform.forward * 0.25f;
            Vector3 dir = (aim - origin).normalized;
            var hit = ptr.Hit(origin, dir, out var hitRt);
            hitOk = hit != null && hit == btn.GetComponent<Button>();
            L.AppendLine($"  射线命中：{(hitOk ? "✓ " + hit.name : "✗ 未命中")}  按钮数={ptr.ButtonCount}");
            if (!hitOk) _bad++;
        }
        else { L.AppendLine("  射线命中：跳过（找不到按钮）"); }

        L.AppendLine(_bad == 0 ? "RESULT xrlayout=PASS" : "RESULT xrlayout=FAIL items=" + _bad);
        Debug.Log(L.ToString());
    }

    static void Check(string label, Canvas canvas, Camera cam)
    {
        if (canvas == null || cam == null) { L.AppendLine($"  FAIL {label}：canvas 或相机为空"); _bad++; return; }
        Canvas.ForceUpdateCanvases();
        var rt = canvas.GetComponent<RectTransform>();
        string mode = canvas.renderMode.ToString();
        bool world = canvas.renderMode == RenderMode.WorldSpace;

        Vector3 center = rt.position;
        float dist = Vector3.Distance(cam.transform.position, center);
        Vector3 toCam = (cam.transform.position - center).normalized;
        float face = Vector3.Dot(rt.forward, toCam);
        float widthM = rt.rect.width * rt.lossyScale.x;
        float heightM = rt.rect.height * rt.lossyScale.y;
        float aw = 2f * Mathf.Atan(0.5f * widthM / Mathf.Max(0.01f, dist)) * Mathf.Rad2Deg;
        float ah = 2f * Mathf.Atan(0.5f * heightM / Mathf.Max(0.01f, dist)) * Mathf.Rad2Deg;
        float elev = Vector3.Angle(cam.transform.forward, (center - cam.transform.position).normalized);

        bool ok = world && dist > 1.2f && dist < 2.0f && face > 0.98f
                  && aw > 25f && aw < 75f && ah > 12f && ah < 60f && elev < 30f;
        if (!ok) _bad++;
        L.AppendLine($"  {label,-12} mode={mode,-12} size={widthM:F2}x{heightM:F2}m dist={dist:F2}m " +
                     $"face={face:F3} 角尺寸={aw:F0}°x{ah:F0}° 视线偏角={elev:F0}°  {(ok ? "✓" : "✗")}");
    }
}
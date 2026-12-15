using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using System.Text;

// ============================================================================
//  射线点按钮自检：头显里用手柄射线能不能命中结果面板的两个按钮。
//  用法：Unity -batchmode -quit -executeMethod ClickCheck.Run
// ============================================================================

public static class ClickCheck
{
    public static void Run()
    {
        var sb = new StringBuilder();
        bool ok = true;

        var go = new GameObject("ClickCheck");
        var app = go.AddComponent<GameApp>();
        app.Boot();
        app.StartLevel(0);
        app.ShowResult(app.Demo);

        var panel = app.transform.Find("AppUI/ResultPanel");
        if (panel == null) { Debug.Log("CLICKCHECK panel missing"); EditorApplication.Exit(1); return; }

        // 与 VrRig.AttachCanvas 同款世界空间布局（batchmode 里没有 XR，手动切）
        var uiRt = app.Ui.GetComponent<RectTransform>();
        app.Ui.renderMode = RenderMode.WorldSpace;
        uiRt.sizeDelta = new Vector2(1200, 675);
        var scaler = app.Ui.GetComponent<CanvasScaler>();
        if (scaler != null) { scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; scaler.scaleFactor = 1f; }
        uiRt.position = new Vector3(0f, 1.35f, 1.6f);
        uiRt.rotation = Quaternion.Euler(12f, 0f, 0f);
        uiRt.localScale = Vector3.one * 0.0016f;

        var ptr = go.AddComponent<VrUiPointer>();
        ptr.Rescan();
        sb.AppendLine("CLICKCHECK buttons=" + ptr.ButtonCount);

        foreach (var nm in new[] { "BtnRetry", "BtnNext" })
        {
            var brt = panel.Find(nm) as RectTransform;
            if (brt == null) { sb.AppendLine("CLICKCHECK missing " + nm); ok = false; continue; }

            var target = brt.TransformPoint(Vector3.zero);
            var fwd = app.Ui.transform.forward;
            var origin = target + fwd * 0.8f;      // 站在画布前方 0.8 m
            var dir = -fwd;                        // 看向画布

            var hit = ptr.Hit(origin, dir, out var rt);
            bool okHit = hit != null && hit.name == nm;
            sb.AppendLine($"CLICKCHECK {nm} hit={(hit != null ? hit.name : "null")} ok={okHit}");
            if (!okHit) ok = false;

            // 偏 0.6 m 看别处应当打空（避免"永远命中屏幕中心"的假阳性）
            var miss = ptr.Hit(origin + new Vector3(0.9f, 0.9f, 0f), dir, out _);
            sb.AppendLine($"CLICKCHECK {nm} offAxis={(miss != null ? miss.name : "null")} empty={miss == null}");
            if (miss != null && miss.name == nm) ok = false;
        }

        // 按钮接线：点"再来一次"应当收起面板并重开本关
        var retry = panel.Find("BtnRetry").GetComponent<Button>();
        retry.onClick.Invoke();
        var panel2 = app.transform.Find("AppUI/ResultPanel");
        bool hidden = panel2 == null || !panel2.gameObject.activeSelf;
        sb.AppendLine("CLICKCHECK retryHidesPanel=" + hidden);
        if (!hidden) ok = false;

        sb.AppendLine("RESULT click=" + (ok ? "PASS" : "FAIL"));
        Debug.Log(sb.ToString());
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
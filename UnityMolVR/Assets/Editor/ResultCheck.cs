using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using System.Text;

// ============================================================================
//  结果面板自检：判分后弹出的"差在哪"面板是否真的建出来、文字是否装得下。
//  用法：Unity -batchmode -quit -executeMethod ResultCheck.Run
// ============================================================================

public static class ResultCheck
{
    public static void Run()
    {
        var sb = new StringBuilder();
        bool ok = true;

        var go = new GameObject("ResultCheck");
        var app = go.AddComponent<GameApp>();
        app.Boot();
        app.StartLevel(0);
        if (app.Demo == null) { Debug.Log("RESULTCHECK no demo"); EditorApplication.Exit(1); return; }

        app.ShowResult(app.Demo);

        var panel = app.transform.Find("AppUI/ResultPanel");
        if (panel == null) { Debug.Log("RESULTCHECK panel missing"); EditorApplication.Exit(1); return; }
        sb.AppendLine("RESULTCHECK active=" + panel.gameObject.activeSelf);

        // batchmode 的 Game 视图只有 640×480，CanvasScaler 也不会跑；
        // 切到 world-space 并把画布设成实机参考尺寸（与 VrRig.AttachCanvas 一致）再量
        var prt = panel as RectTransform;
        var uiRt = app.Ui.GetComponent<RectTransform>();
        var scaler = app.Ui.GetComponent<CanvasScaler>();
        app.Ui.renderMode = RenderMode.WorldSpace;
        uiRt.sizeDelta = new Vector2(1200, 675);
        if (scaler != null) { scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; scaler.scaleFactor = 1f; }
        float halfW = prt.sizeDelta.x * 0.5f, halfH = prt.sizeDelta.y * 0.5f;
        float cx = prt.anchoredPosition.x, cy = prt.anchoredPosition.y;
        bool inScreen = Mathf.Abs(cx) + halfW <= uiRt.sizeDelta.x * 0.5f + 0.5f &&
                        Mathf.Abs(cy) + halfH <= uiRt.sizeDelta.y * 0.5f + 0.5f;
        sb.AppendLine($"RESULTCHECK canvas={uiRt.sizeDelta.x}x{uiRt.sizeDelta.y} panel={prt.sizeDelta.x}x{prt.sizeDelta.y} at=({cx:F0},{cy:F0}) inside={inScreen}");
        if (!inScreen) ok = false;

        foreach (var name in new[] { "RTitle", "RNums", "RDiag", "RHint" })
        {
            var t = panel.Find(name) as RectTransform;
            if (t == null) { sb.AppendLine("RESULTCHECK missing " + name); ok = false; continue; }
            var txt = t.GetComponent<Text>();
            float prefH = txt.preferredHeight, prefW = txt.preferredWidth;
            float rectH = t.rect.height, rectW = t.rect.width;
            bool fit = prefH <= rectH + 0.5f && prefW <= rectW + 0.5f;
            sb.AppendLine($"RESULTCHECK {name} rect={rectW:F0}x{rectH:F0} pref={prefW:F0}x{prefH:F0} fit={fit}");
            sb.AppendLine($"RESULTCHECK {name} text=[{txt.text.Replace("\n", " / ")}]");
            if (!fit) ok = false;
        }

        // 真实判分最常见的是"差一点"：挪偏一点再看最长的那段诊断文字装不装得下
        app.Demo.Controller.MoveBy(new Vector3(1.8f, -1.1f, 1.4f));
        app.Demo.Controller.RotateBy(Quaternion.AngleAxis(35f, Vector3.up));
        app.ShowResult(app.Demo);
        var diag = panel.Find("RDiag").GetComponent<Text>();
        var drt = diag.rectTransform;
        bool diagFit = diag.preferredHeight <= drt.rect.height + 0.5f && diag.preferredWidth <= drt.rect.width + 0.5f;
        sb.AppendLine($"RESULTCHECK mismatch diagPref={diag.preferredWidth:F0}x{diag.preferredHeight:F0} rect={drt.rect.width:F0}x{drt.rect.height:F0} fit={diagFit}");
        sb.AppendLine("RESULTCHECK mismatch text=[" + diag.text.Replace("\n", " / ") + "]");
        if (!diagFit) ok = false;

        // 重来一次要能把面板收起来
        app.StartLevel(0);
        var panel2 = app.transform.Find("AppUI/ResultPanel");
        bool hidden = panel2 == null || !panel2.gameObject.activeSelf;
        sb.AppendLine("RESULTCHECK restartHidesPanel=" + hidden);
        if (!hidden) ok = false;

        // 进关提示（最长那条 = 头显版三行）
        app.StartLevel(0);
        app.ShowTip("右手扳机按住并拖动 = 抓住配体\n左手摇杆或转身 = 换视角\n把配体放进口袋、摆到晶体构象附近", 7f);
        var tip = app.transform.Find("AppUI/Tip").GetComponent<Text>();
        var trt = tip.rectTransform;
        bool tipFit = tip.preferredHeight <= trt.rect.height + 0.5f;
        sb.AppendLine($"RESULTCHECK tipPref={tip.preferredWidth:F0}x{tip.preferredHeight:F0} rect={trt.rect.width:F0}x{trt.rect.height:F0} fit={tipFit}");
        if (!tipFit) ok = false;

        sb.AppendLine("RESULT result=" + (ok ? "PASS" : "FAIL"));
        Debug.Log(sb.ToString());
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
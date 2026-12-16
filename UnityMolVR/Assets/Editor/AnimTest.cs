using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// 动画验证：用 AnimEnv.Force 在 editmode 里按固定 dt 手动推进动画，
// 每一步都断言"动到了 / 没跳过 / 落定后回到基准"。像素部分复用 PixelCheck 的渲染方式。
public static class AnimTest
{
    const int W = 1280, H = 720;
    static readonly StringBuilder L = new StringBuilder();
    static int _fail;

    static void Check(bool ok, string what, string detail = "")
    {
        L.AppendLine((ok ? "PASS " : "FAIL ") + what + (detail.Length > 0 ? "  | " + detail : ""));
        if (!ok) _fail++;
    }

    static RectTransform Find(Transform root, string name)
    {
        var t = root.Find(name);
        if (t != null) return t as RectTransform;
        foreach (Transform c in root)
        {
            var r = Find(c, name);
            if (r != null) return r;
        }
        return null;
    }

    static float Alpha(Transform rt)
    {
        if (rt == null) return -1f;
        var g = rt.GetComponent<CanvasGroup>();
        return g != null ? g.alpha : -1f;
    }

    static float Y(Transform rt) { return rt is RectTransform ? ((RectTransform)rt).anchoredPosition.y : 0f; }

    public static void Run()
    {
        L.Clear(); _fail = 0;
        L.AppendLine("=== ANIM TEST ===");
        AnimEnv.Reset();
        AnimEnv.Force = true;

        var root = new GameObject("AnimAppRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();

        // ---------- 1. 选关：错峰淡入 + 滑入 + 黑幕淡出 ----------
        var title = Find(app.Ui.transform, "Title");
        var sub = Find(app.Ui.transform, "Sub");
        var cards = Find(app.Ui.transform, "Cards");
        var foot = Find(app.Ui.transform, "Foot");
        var fade = Find(app.Ui.transform, "Fade");

        Check(title != null && sub != null && cards != null && foot != null, "选关四段文本都找到");
        Check(Alpha(title) < 0.01f, "起始：标题 alpha≈0", "alpha=" + Alpha(title).ToString("F3"));
        Check(fade != null && fade.gameObject.activeSelf && fade.GetComponent<Image>().color.a > 0.99f,
              "起始：整屏黑幕不透明", "active=" + (fade != null && fade.gameObject.activeSelf));

        float y0 = Y(title);
        float finalY = y0 + 30f;           // offset (0,-30)：起点在基准下方 30
        app.StepAnimation(0.10f);
        Check(Alpha(title) > 0.05f && Alpha(title) < 0.99f, "0.10s：标题淡入中", "alpha=" + Alpha(title).ToString("F3"));
        Check(Y(title) > y0 + 0.5f, "0.10s：标题向上滑入", "y " + y0.ToString("F1") + " -> " + Y(title).ToString("F1"));
        Check(Alpha(sub) < 0.05f, "0.10s：副标题还在延迟（错峰）", "alpha=" + Alpha(sub).ToString("F3"));
        Check(Alpha(cards) < 0.05f, "0.10s：卡片还在延迟（错峰）", "alpha=" + Alpha(cards).ToString("F3"));
        Check(fade.GetComponent<Image>().color.a > 0.4f && fade.GetComponent<Image>().color.a < 0.8f,
              "0.10s：黑幕正在淡出", "a=" + fade.GetComponent<Image>().color.a.ToString("F3"));

        app.StepAnimation(2.0f);
        Check(Alpha(title) >= 0.999f, "2s：标题不透明", "alpha=" + Alpha(title).ToString("F3"));
        Check(Mathf.Abs(Y(title) - finalY) < 0.02f, "2s：标题落回基准位置", "y=" + Y(title).ToString("F2"));
        Check(Alpha(cards) >= 0.999f, "2s：卡片完整显示");
        Check(!fade.gameObject.activeSelf, "2s：黑幕淡完自动关闭");

        // ---------- 2. 进关：原子逐层出现 + 镜头推近 + HUD 滑入 ----------
        app.StartLevel(0);
        var demo = app.Demo;
        Check(demo != null, "StartLevel 创建关卡");
        Check(demo.RevealActive, "进关 reveal 激活");
        Check(Shader.GetGlobalFloat("_RevealOn") > 0.5f && Shader.GetGlobalFloat("_RevealTime") < 0.01f,
              "reveal 全局从 0 开始", "on=" + Shader.GetGlobalFloat("_RevealOn") + " t=" + Shader.GetGlobalFloat("_RevealTime"));
        Check(demo.Orbit != null && demo.Orbit.InIntro, "镜头 intro 已启动");
        float introDist = demo.Orbit != null ? demo.Orbit.Distance : 0f;

        var score = Find(demo.Ui.transform, "ScorePanel");
        var barRt = Find(demo.Ui.transform, "Bar");
        Check(score != null && Alpha(score) < 0.01f, "HUD 记分牌起始不可见", "alpha=" + Alpha(score).ToString("F3"));
        Check(barRt != null && Alpha(barRt) < 0.01f, "HUD 底栏起始不可见", "alpha=" + Alpha(barRt).ToString("F3"));
        float scoreX0 = score != null ? ((RectTransform)score).anchoredPosition.x : 0f;

        demo.SetFieldVisible(false);
        demo.Energy.Enabled = false;

        // 背景幕布（渐变+中心柔光）会铺满整屏，LitPixels 的"和左上角背景色差异"判据
        // 会把整片渐变都算成亮点，于是 t=0 就有 35% 亮像素、且数量随镜头/雾变化而抖动。
        // 这个用例量的是"原子有没有逐层长出来"，所以先把幕布关掉再数。
        // 同理，HUD 是 ScreenSpaceCamera 画布，Cam.Render() 会把它一起画进 RT：
        // 暗角（Vignette）压暗四角后，px[0] 取的角点就成了"暗"基准，整屏中间都算亮点。
        var backdrop = demo.Cam.transform.Find("Backdrop");
        if (backdrop != null) backdrop.gameObject.SetActive(false);
        bool uiWas = demo.Ui != null && demo.Ui.gameObject.activeSelf;
        if (demo.Ui != null) demo.Ui.gameObject.SetActive(false);

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.Create();
        demo.Cam.targetTexture = rt;

        int lit0 = LitPixels(demo, rt);
        demo.StepAnimation(0.30f);
        int litMid = LitPixels(demo, rt);
        float midReveal = Shader.GetGlobalFloat("_RevealTime");
        demo.StepAnimation(0.40f);
        int litLater = LitPixels(demo, rt);
        demo.StepAnimation(1.10f);
        int litFull = LitPixels(demo, rt);

        int total = W * H;
        Check(lit0 * 100 < total * 2, "reveal t=0：画面基本为空", "亮点 " + lit0 + " (" + (100f * lit0 / total).ToString("F2") + "%)");
        Check(litMid > lit0 + total / 200, "reveal 0.30s：已有原子出现", "亮点 " + litMid);
        Check(litLater > litMid, "reveal 0.70s：出现得更多（逐层）", "亮点 " + litLater);
        Check(litFull > litLater && litFull * 100 > total * 3, "reveal 1.5s 后：完整模型只剩最终态",
              "亮点 " + litFull + " (" + (100f * litFull / total).ToString("F2") + "%)");
        Check(!demo.RevealActive && Shader.GetGlobalFloat("_RevealOn") < 0.5f, "reveal 结束后全局关闭", "t=" + midReveal);
        Check(demo.Orbit != null && !demo.Orbit.InIntro, "镜头 intro 结束");
        Check(demo.Orbit != null && demo.Orbit.Distance < introDist - 0.01f, "镜头推近到位",
              "dist " + introDist.ToString("F2") + " -> " + (demo.Orbit != null ? demo.Orbit.Distance : 0).ToString("F2"));
        Check(Alpha(score) >= 0.999f, "HUD 记分牌淡入完成", "alpha=" + Alpha(score).ToString("F3"));
        Check(Mathf.Abs(((RectTransform)score).anchoredPosition.x - (scoreX0 + 36f)) < 0.05f, "HUD 记分牌滑回基准",
              "x=" + ((RectTransform)score).anchoredPosition.x.ToString("F2"));
        Check(Alpha(barRt) >= 0.999f, "HUD 底栏淡入完成");

        demo.Cam.targetTexture = null;
        if (backdrop != null) backdrop.gameObject.SetActive(true);
        if (demo.Ui != null) demo.Ui.gameObject.SetActive(uiWas);
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);

        // ---------- 3. 实体：按住配体脉冲放大 ----------
        float s0 = demo.Ligand.VisualScale;
        Check(Mathf.Abs(s0 - 1f) < 0.001f, "配体默认缩放 1", "s=" + s0.ToString("F3"));
        demo.Controller.VrGrabbing = true;
        for (int k = 0; k < 25; k++) demo.StepAnimation(0.02f);
        Check(demo.HoldPulse > 0.95f, "按住配体：holdPulse 拉满", "pulse=" + demo.HoldPulse.ToString("F3"));
        Check(demo.Ligand.VisualScale > 1.03f && demo.Ligand.VisualScale < 1.07f, "按住配体：原子轻微放大",
              "scale=" + demo.Ligand.VisualScale.ToString("F3"));
        demo.Controller.VrGrabbing = false;
        for (int k = 0; k < 60; k++) demo.StepAnimation(0.02f);
        Check(demo.HoldPulse < 0.02f, "松开：holdPulse 归零", "pulse=" + demo.HoldPulse.ToString("F3"));
        Check(Mathf.Abs(demo.Ligand.VisualScale - 1f) < 0.006f, "松开：缩放回到 1", "scale=" + demo.Ligand.VisualScale.ToString("F3"));

        // ---------- 4. 实体：晶体幽灵淡入淡出 ----------
        demo.ToggleGhost();
        Check(demo.GhostOn, "幽灵开关打开");
        Check(demo.GhostAlpha < 0.01f && demo.Ghost.Count > 0, "幽灵淡入起点 alpha≈0（点已生成）",
              "alpha=" + demo.GhostAlpha.ToString("F3") + " n=" + demo.Ghost.Count);
        demo.StepAnimation(0.15f);
        Check(demo.GhostAlpha > 0.3f && demo.GhostAlpha < 0.98f, "幽灵 0.15s 半透明",
              "alpha=" + demo.GhostAlpha.ToString("F3"));
        demo.StepAnimation(0.50f);
        Check(demo.GhostAlpha >= 0.999f && Mathf.Abs(demo.Ghost.Fade - 1f) < 0.001f, "幽灵淡入完成",
              "alpha=" + demo.GhostAlpha.ToString("F3") + " fade=" + demo.Ghost.Fade.ToString("F3"));
        demo.ToggleGhost();
        Check(!demo.GhostOn && demo.GhostAlpha > 0.9f, "关闭幽灵：先淡出不立刻消失",
              "alpha=" + demo.GhostAlpha.ToString("F3"));
        demo.StepAnimation(0.50f);
        Check(demo.GhostAlpha < 0.01f && demo.Ghost.Count == 0, "幽灵淡出完成并清空",
              "alpha=" + demo.GhostAlpha.ToString("F3") + " n=" + demo.Ghost.Count);

        // ---------- 5. 判分：结果面板 pop + 配体 kick ----------
        demo.Submit();
        var result = Find(app.Ui.transform, "ResultPanel");
        Check(result != null && result.gameObject.activeSelf, "提交后结果面板显示");
        var rg = result.GetComponent<CanvasGroup>();
        Check(rg != null && rg.alpha < 0.05f, "结果面板 pop 起点透明", "alpha=" + (rg != null ? rg.alpha : -1));
        Check(result.localScale.x < 0.95f, "结果面板 pop 起点缩小", "scale=" + result.localScale.x.ToString("F3"));
        app.StepAnimation(0.12f);
        Check(rg.alpha > 0.3f && rg.alpha < 1f, "结果面板 0.12s 淡入中", "alpha=" + rg.alpha.ToString("F3"));
        Check(result.localScale.x > 0.95f, "结果面板 0.12s 弹起", "scale=" + result.localScale.x.ToString("F3"));
        app.StepAnimation(0.40f);
        Check(rg.alpha >= 0.999f && Mathf.Abs(result.localScale.x - 1f) < 0.02f, "结果面板落定",
              "alpha=" + rg.alpha.ToString("F3") + " scale=" + result.localScale.x.ToString("F3"));

        demo.StepAnimation(0.08f);
        Check(Mathf.Abs(demo.Ligand.VisualScale - 1f) > 0.01f, "判分 kick：达标时配体弹一下",
              "scale=" + demo.Ligand.VisualScale.ToString("F3"));
        demo.StepAnimation(0.60f);
        Check(Mathf.Abs(demo.Ligand.VisualScale - 1f) < 0.006f, "判分 kick 结束回到 1",
              "scale=" + demo.Ligand.VisualScale.ToString("F3"));

        // ---------- 6. 回选关：重新播放入场 ----------
        app.ShowSelect();
        Check(app.Demo == null, "回选关销毁关卡");
        var title2 = Find(app.Ui.transform, "Title");
        Check(title2 != null && Alpha(title2) < 0.01f, "回选关入场重新从 0 开始", "alpha=" + Alpha(title2).ToString("F3"));
        app.StepAnimation(0.10f);
        Check(Alpha(title2) > 0.05f && Alpha(title2) < 0.99f, "回选关 0.10s 标题淡入中", "alpha=" + Alpha(title2).ToString("F3"));
        app.StepAnimation(1.0f);
        Check(Alpha(title2) >= 0.999f, "回选关入场完整显示", "alpha=" + Alpha(title2).ToString("F3"));

        AnimEnv.Reset();
        UnityEngine.Object.DestroyImmediate(root);
        L.AppendLine(_fail == 0 ? "RESULT anim=PASS" : "RESULT anim=FAIL errors=" + _fail);
        Debug.Log(L.ToString());
        Console.WriteLine(L.ToString());
    }

    // 数"亮点"：和左上角背景色差异明显的像素（原子/配体都会改变背景）
    static int LitPixels(DockingDemo demo, RenderTexture rt)
    {
        demo.EncodeFrame();
        demo.Cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        var px = tex.GetPixels32();
        UnityEngine.Object.DestroyImmediate(tex);
        Color32 bg = px[0];
        int lit = 0;
        for (int i = 0; i < px.Length; i++)
        {
            int dr = Mathf.Abs(px[i].r - bg.r), dg = Mathf.Abs(px[i].g - bg.g), db = Mathf.Abs(px[i].b - bg.b);
            if (dr + dg + db > 30) lit++;
        }
        return lit;
    }
}

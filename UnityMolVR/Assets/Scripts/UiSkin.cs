using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 面板皮肤：运行时生成贴图，给卡片加「圆角 + 细描边 + 柔和投影」。
///
/// 为什么不用 Outline 组件：Outline 是四方向偏移复制，直角贴图复制出来仍是硬直角，
/// 放大后描边粗细还不均。真正让面板"像设计过的"是三件事——圆角、细而均匀的描边、
/// 向下偏移的大范围柔和投影。全部运行时生成，不占仓库体积。
///
/// 绘制顺序的坑（踩过）：uGUI 里父物体自己的 Image 先于子物体绘制，所以
/// 「垫在面板下面的描边/投影」如果做成子物体，会被面板本体盖住；做成**兄弟**物体
/// 又不会跟着面板 SetActive(false) 一起隐藏——结果隐藏的结果面板在屏幕上留下一个
/// 巨大的蓝色空框。
///
/// 解法：描边和投影都用「只在面板外侧可见」的贴图（内部全透明），做成**子物体**。
/// 它们画在面板本体之上，但重叠区域是透明的，看上去仍然像垫在下面；同时自动跟随
/// 面板的显隐、缩放与淡入淡出。
/// </summary>
public static class UiSkin
{
    const int TexSize = 128;
    const int Radius = 26;       // 圆角半径（像素，9-slice 后拉伸区保留）
    const int Pad = 34;          // 九宫格边距，必须 > Radius
    const float RingWidth = 2.0f; // 描边粗细（像素）

    static Sprite _round, _ring, _shadow, _radial, _backdrop;

    /// <summary>圆角矩形，内部实心（白色，靠 Image.color 上色）</summary>
    public static Sprite Round { get { if (_round == null) _round = Build("UiRound", SdfInside, false); return _round; } }

    /// <summary>圆角描边环：只有边框那一圈不透明，内外都透明</summary>
    public static Sprite Ring { get { if (_ring == null) _ring = Build("UiRing", SdfRing, false); return _ring; } }

    /// <summary>投影：面板内侧透明，外侧向外衰减（画在面板之上也不会盖住内容）</summary>
    public static Sprite SoftShadow { get { if (_shadow == null) _shadow = Build("UiShadow", SdfOuter, true); return _shadow; } }

    static Sprite Build(string name, System.Func<float, float> alphaOfSdf, bool shrinkForShadow)
    {
        var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[TexSize * TexSize];
        // 圆角矩形在贴图里必须**撑到边缘附近**（只留 2px），否则九宫格的 border
        // 区域会包含透明像素，Sliced 拉伸后形状被撕坏——面板底色会整块消失。
        // 只有投影需要往内缩，给外侧衰减留出空间。
        float box = shrinkForShadow ? (TexSize * 0.5f - Pad * 0.5f) : (TexSize * 0.5f - 2f);
        for (int y = 0; y < TexSize; y++)
        {
            for (int x = 0; x < TexSize; x++)
            {
                float d = Sdf(x + 0.5f, y + 0.5f, box);
                float a = Mathf.Clamp01(alphaOfSdf(d));
                px[y * TexSize + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, TexSize, TexSize), new Vector2(0.5f, 0.5f),
                               100f, 0, SpriteMeshType.FullRect,
                               new Vector4(Pad, Pad, Pad, Pad));
        sp.name = name;
        return sp;
    }

    // 圆角矩形的有符号距离：<0 在内部，>0 在外部
    static float Sdf(float x, float y, float box)
    {
        const float half = TexSize * 0.5f;
        float qx = Mathf.Abs(x - half) - (box - Radius);
        float qy = Mathf.Abs(y - half) - (box - Radius);
        float ax = Mathf.Max(qx, 0f), ay = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(qx, qy), 0f) - Radius;
    }

    static float SdfInside(float d) { return Mathf.Clamp01(0.5f - d); }                       // 实心 + 1px 抗锯齿
    static float SdfRing(float d) { return Mathf.Clamp01(RingWidth * 0.5f - Mathf.Abs(d)); }   // 只有 |d| 很小的一圈
    static float SdfOuter(float d)                                                            // 只有外侧
    {
        if (d <= 0f) return 0f;
        return Mathf.Pow(Mathf.Clamp01(1f - d / (Pad * 0.85f)), 2.4f);
    }

    /// <summary>
    /// 把已有的直角面板改成圆角卡片。可重复调用（会先删掉上次生成的 Border/Shadow 子物体）。
    /// 描边与投影是子物体并自动拉伸到面板尺寸，因此跟随面板显隐与动画。
    /// </summary>
    public static void Skin(GameObject panel, Color border, float borderWidth = 1.6f,
                            bool shadow = true, float shadowAlpha = 0.55f, float shadowOffset = 3f)
    {
        if (panel == null) return;
        var rt = panel.GetComponent<RectTransform>();
        var img = panel.GetComponent<Image>();
        if (rt == null || img == null) return;

        img.sprite = Round;
        img.type = Image.Type.Sliced;

        // 清掉上一次生成的（含旧版本做在父级上的兄弟节点）
        foreach (var old in new[] { "Border", "Shadow" })
        {
            var t = rt.Find(old);
            if (t != null) Object.DestroyImmediate(t.gameObject);
            if (rt.parent != null)
            {
                var s = rt.parent.Find(old);
                if (s != null && s.parent == rt.parent) Object.DestroyImmediate(s.gameObject);
            }
        }
        var legacy = panel.GetComponent<Outline>();
        if (legacy != null) Object.DestroyImmediate(legacy);

        if (shadow)
        {
            var sgo = new GameObject("Shadow", typeof(RectTransform));
            var srt = (RectTransform)sgo.transform;
            srt.SetParent(rt, false);
            Stretch(srt, -shadowOffset * 3f, -shadowOffset * 3f + shadowOffset);
            var simg = sgo.AddComponent<Image>();
            simg.sprite = SoftShadow;
            simg.type = Image.Type.Sliced;
            simg.color = new Color(0f, 0f, 0f, shadowAlpha);
            simg.raycastTarget = false;
            srt.SetAsFirstSibling();
        }

        var bgo = new GameObject("Border", typeof(RectTransform));
        var brt = (RectTransform)bgo.transform;
        brt.SetParent(rt, false);
        Stretch(brt, -borderWidth, -borderWidth);
        var bimg = bgo.AddComponent<Image>();
        bimg.sprite = Ring;
        bimg.type = Image.Type.Sliced;
        bimg.color = border;
        bimg.raycastTarget = false;
        brt.SetSiblingIndex(Mathf.Min(1, rt.childCount - 1));
    }

    /// <summary>四边向外扩（负值）或向内收（正值）</summary>
    static void Stretch(RectTransform rt, float insetX, float insetY)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(insetX, insetY);
        rt.offsetMax = new Vector2(-insetX, -insetY);
    }

    /// <summary>全屏暗角：压掉四角，让视线回到中间</summary>
    public static Image Vignette(Transform canvas, float strength = 0.55f)
    {
        var go = new GameObject("Vignette", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(canvas, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.sprite = RadialFade();
        img.type = Image.Type.Simple;
        img.color = new Color(0f, 0f, 0f, strength);
        img.raycastTarget = false;
        rt.SetAsFirstSibling();
        return img;
    }

    /// <summary>径向：中心透明、四周不透明（用作暗角）</summary>
    static Sprite RadialFade()
    {
        if (_radial != null) return _radial;
        const int S = 128;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                float nx = (x + 0.5f) / S * 2f - 1f;
                float ny = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx * 0.86f + ny * ny);   // 略扁，贴合 16:9
                float a = Mathf.Pow(Mathf.Clamp01(r), 2.2f);
                px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        _radial = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f));
        _radial.name = "UiVignette";
        return _radial;
    }
}

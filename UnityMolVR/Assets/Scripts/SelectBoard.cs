using UnityEngine;
using UnityEngine.UI;

// ============================================================================
//  选关任务板：四张 2×2 卡片，不再是一整块多行 Text。
//  - 每张卡：大序号 / 关卡名 / 难度标签 / 原子数 + 达标线 + 配体 / 一句任务 / 最佳成绩
//  - 所有关卡文案来自 DockingLevel 已有字段；颜色来自 lv.Accent；成绩由 GameApp 传入。
//  - "Cards" 根物体上的 CanvasGroup 与 UiReveal 错峰动画由 GameApp 照旧管理。
// ============================================================================
public class SelectBoard : MonoBehaviour
{
    public class Card
    {
        public RectTransform Root;
        public Image Background, Strip, Divider, PillBackground;
        public Text Index, Title, Meta, Difficulty, Briefing, BestLabel, Best, Hint;
    }

    const float GapX = 18f;
    const float GapY = 14f;

    DockingLevel[] _levels = new DockingLevel[0];
    Card[] _cards = new Card[0];

    public int Count { get { return _cards.Length; } }
    public Card Get(int i) { return i >= 0 && i < _cards.Length ? _cards[i] : null; }

    public static SelectBoard Build(Transform parent, Font font, DockingLevel[] levels)
    {
        var board = parent.gameObject.AddComponent<SelectBoard>();
        board._levels = levels ?? new DockingLevel[0];
        board._cards = new Card[board._levels.Length];
        for (int i = 0; i < board._cards.Length; i++)
            board._cards[i] = BuildCard(parent, i, board._levels[i], font);
        return board;
    }

    /// <summary>刷新四张卡的最佳成绩。每次 ShowSelect 都调，重入/打完一关回来都能看到最新纪录。</summary>
    public void Refresh(string[] bestTexts, bool[] hasBest)
    {
        for (int i = 0; i < _cards.Length; i++)
        {
            var c = _cards[i];
            var lv = _levels[i];
            bool has = hasBest != null && i < hasBest.Length && hasBest[i];
            string text = bestTexts != null && i < bestTexts.Length ? bestTexts[i] : "未挑战";
            c.Best.text = text;
            c.Best.color = has
                ? Color.Lerp(lv.Accent, Color.white, 0.22f)
                : new Color(0.45f, 0.52f, 0.63f);
            c.BestLabel.color = has
                ? new Color(lv.Accent.r, lv.Accent.g, lv.Accent.b, 0.86f)
                : new Color(0.40f, 0.47f, 0.58f);
        }
    }

    // ---------------- 单张卡片 ----------------

    static Card BuildCard(Transform parent, int i, DockingLevel lv, Font font)
    {
        var card = new Card();
        int col = i % 2, row = i / 2;

        var go = new GameObject("Card" + (i + 1), typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(col * 0.5f, row == 0 ? 0.5f : 0f);
        rt.anchorMax = new Vector2((col + 1) * 0.5f, row == 0 ? 1f : 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(col == 0 ? 0f : GapX * 0.5f, row == 0 ? GapY * 0.5f : 0f);
        rt.offsetMax = new Vector2(col == 0 ? -GapX * 0.5f : 0f, row == 0 ? 0f : -GapY * 0.5f);
        card.Root = rt;

        // 卡面：深色圆角板，向本关 Accent 轻微偏色；细描边 + 柔和投影
        card.Background = go.AddComponent<Image>();
        card.Background.color = Color.Lerp(new Color(0.052f, 0.070f, 0.108f, 0.97f), lv.Accent, 0.055f);
        card.Background.raycastTarget = false;
        UiSkin.Skin(go, new Color(lv.Accent.r, lv.Accent.g, lv.Accent.b, 0.34f), 1.2f, true, 0.45f, 4f);

        // 左侧 Accent 色条（上下留白，避开圆角）
        var stripRt = new GameObject("Accent", typeof(RectTransform)).GetComponent<RectTransform>();
        stripRt.SetParent(rt, false);
        stripRt.anchorMin = new Vector2(0f, 0f);
        stripRt.anchorMax = new Vector2(0f, 1f);
        stripRt.pivot = new Vector2(0f, 0.5f);
        stripRt.offsetMin = new Vector2(0f, 18f);
        stripRt.offsetMax = new Vector2(4f, -18f);
        card.Strip = stripRt.gameObject.AddComponent<Image>();
        card.Strip.color = lv.Accent;
        card.Strip.raycastTarget = false;

        // 大序号
        card.Index = MakeText(Fixed("Index", rt, 20f, 8f, 68f, 64f), font, 42,
                              lv.Accent, TextAnchor.UpperLeft);
        card.Index.fontStyle = FontStyle.Bold;
        card.Index.text = (i + 1).ToString("00");

        // 关卡名
        card.Title = MakeText(Stretch("Title", rt, 96f, 104f, 16f, 36f), font, 25,
                              Color.Lerp(Color.white, lv.Accent, 0.14f), TextAnchor.MiddleLeft);
        card.Title.text = lv.Title;

        // 原子数 / 配体 / 达标线 —— 全部来自 DockingLevels
        card.Meta = MakeText(Stretch("Meta", rt, 96f, 22f, 54f, 22f), font, 14,
                             new Color(0.56f, 0.65f, 0.82f), TextAnchor.MiddleLeft);
        card.Meta.text = lv.AtomHint.ToString("N0") + " 原子   ·   配体 " + lv.Ligand
                         + "   ·   达标线 " + lv.Par.ToString("F2") + " Å";

        // 难度标签：右上角 Accent 小胶囊
        var pill = FixedRight("Difficulty", rt, 18f, 18f, 88f, 26f);
        card.PillBackground = pill.gameObject.AddComponent<Image>();
        card.PillBackground.color = new Color(lv.Accent.r, lv.Accent.g, lv.Accent.b, 0.16f);
        card.PillBackground.raycastTarget = false;
        UiSkin.Skin(pill.gameObject, new Color(lv.Accent.r, lv.Accent.g, lv.Accent.b, 0.58f), 1.1f, false);

        var pillTextRt = new GameObject("DifficultyLabel", typeof(RectTransform)).GetComponent<RectTransform>();
        pillTextRt.SetParent(pill, false);
        pillTextRt.anchorMin = Vector2.zero; pillTextRt.anchorMax = Vector2.one;
        pillTextRt.offsetMin = new Vector2(2f, 0f); pillTextRt.offsetMax = new Vector2(-2f, 0f);
        card.Difficulty = MakeText(pillTextRt, font, 14,
                                   Color.Lerp(lv.Accent, Color.white, 0.42f), TextAnchor.MiddleCenter);
        card.Difficulty.horizontalOverflow = HorizontalWrapMode.Overflow;
        card.Difficulty.text = lv.Difficulty;

        // 分隔线
        var divRt = Stretch("Divider", rt, 24f, 24f, 88f, 1f);
        card.Divider = divRt.gameObject.AddComponent<Image>();
        card.Divider.color = new Color(lv.Accent.r, lv.Accent.g, lv.Accent.b, 0.26f);
        card.Divider.raycastTarget = false;

        // 一句任务说明
        card.Briefing = MakeText(Stretch("Briefing", rt, 24f, 24f, 94f, 46f), font, 15,
                                 new Color(0.82f, 0.88f, 0.97f), TextAnchor.UpperLeft);
        card.Briefing.text = lv.Briefing;

        // 最佳成绩：小标签 + 大字
        card.BestLabel = MakeText(Fixed("BestLabel", rt, 24f, 146f, 120f, 18f), font, 12,
                                  new Color(0.40f, 0.47f, 0.58f), TextAnchor.UpperLeft);
        card.BestLabel.text = "最佳成绩";
        card.Best = MakeText(Fixed("Best", rt, 24f, 164f, 230f, 32f), font, 22,
                             new Color(0.45f, 0.52f, 0.63f), TextAnchor.MiddleLeft);
        card.Best.text = "未挑战";

        // 右下角入口提示
        card.Hint = MakeText(FixedRight("Hint", rt, 18f, 170f, 120f, 24f), font, 13,
                             new Color(0.55f, 0.64f, 0.80f), TextAnchor.MiddleRight);
        card.Hint.horizontalOverflow = HorizontalWrapMode.Overflow;
        card.Hint.text = "按 " + (i + 1) + " 进入  →";

        return card;
    }

    // ---------------- 布局小工具（锚点 / 尺寸约束都以卡片左上角为基准） ----------------

    static RectTransform Stretch(string name, Transform parent, float left, float right, float top, float height)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.offsetMin = new Vector2(left, -top - height);
        rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    static RectTransform Fixed(string name, Transform parent, float left, float top, float width, float height)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(left, -top);
        rt.sizeDelta = new Vector2(width, height);
        return rt;
    }

    static RectTransform FixedRight(string name, Transform parent, float right, float top, float width, float height)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-right, -top);
        rt.sizeDelta = new Vector2(width, height);
        return rt;
    }

    static Text MakeText(RectTransform rt, Font font, int fs, Color color, TextAnchor align)
    {
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = fs;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }
}

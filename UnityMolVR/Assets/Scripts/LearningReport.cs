using UnityEngine;
using UnityEngine.UI;

// ============================================================================
//  「学习档案 · 监管台」——教师 / 助教视角的学习记录（v0.2.0，2026-12-24）
//
//    · 选关页按 T 打开 / 再按 T、ESC 关掉；打开时其它热键全部被吃掉（避免误进关）。
//    · 一屏：汇总（已达标 n/4 · 总提交 n 次 · 总体最佳）+ 四关逐行（状态 / 提交次数 /
//      最好 RMSD / 最近 RMSD / 达标线）。
//    · 数据由 GameApp 传进来；这里不读 PlayerPrefs，方便测试直接喂假数据。
//    · 状态口径：
//        未开始   = 一次都没有按 ENTER 判分
//        练习中   = 判过分，但最好 RMSD 还没进该关的达标线（DockingLevel.Par）
//        已达标 ✓ = 最好 RMSD ≤ 该关达标线
//    · 记录只存本机（PlayerPrefs），不联网、不上传。清空在 GameApp（X 两次确认）。
// ============================================================================
public class LearningReport : MonoBehaviour
{
    public class Row
    {
        public Text Index, Title, Status, Attempts, Best, Last, Par;
        public Image Strip;
    }

    const float SheetW = 920f;
    const float SheetH = 560f;

    Row[] _rows = new Row[0];
    DockingLevel[] _levels = new DockingLevel[0];
    Font _font;
    Text _summary, _clearHint;
    Image _headRule;

    public bool IsOpen { get { return gameObject.activeSelf; } }
    public int RowCount { get { return _rows.Length; } }
    public string SummaryText { get { return _summary != null ? _summary.text : ""; } }
    public string ClearHintText { get { return _clearHint != null ? _clearHint.text : ""; } }
    public Row GetRow(int i) { return i >= 0 && i < _rows.Length ? _rows[i] : null; }

    // ---------------- 构建 ----------------

    public static LearningReport Build(Transform parent, Font font)
    {
        var go = new GameObject("LearningReport", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

        var r = go.AddComponent<LearningReport>();
        r._font = font;
        r._levels = DockingLevels.All;
        r.BuildUi();
        go.SetActive(false);
        return r;
    }

    void BuildUi()
    {
        // 全屏遮罩：把选关页压暗，同时视觉上告诉玩家"这是另一层"
        var dimRt = MakeRect("Dim", transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                             Vector2.zero, Vector2.zero);
        var dim = dimRt.gameObject.AddComponent<Image>();
        dim.color = new Color(0.006f, 0.010f, 0.018f, 0.80f);
        dim.raycastTarget = false;

        // 主面板：居中 920×560
        var sheet = MakeRect("Sheet", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                             new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(SheetW, SheetH));
        var sheetImg = sheet.gameObject.AddComponent<Image>();
        sheetImg.color = new Color(0.043f, 0.058f, 0.086f, 0.99f);
        UiSkin.Skin(sheet.gameObject, new Color(0.32f, 0.48f, 0.64f, 0.55f), 1.6f, true, 0.5f, 5f);

        // 顶部一条 Accent 线
        var topLine = MakeRect("TopLine", sheet, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
                               new Vector2(0, 0), new Vector2(-2, 3));
        var tl = topLine.gameObject.AddComponent<Image>();
        tl.color = new Color(0.30f, 0.72f, 0.95f, 0.85f);
        tl.raycastTarget = false;

        var title = Label("ReportTitle", sheet, 44, 22, 620, 44, 32,
                          new Color(0.93f, 0.97f, 1f), TextAnchor.MiddleLeft);
        title.text = "学习档案 · 监管台";

        var tag = Label("ReportTagText", sheet, 0, 30, 360, 24, 13,
                        new Color(0.38f, 0.50f, 0.66f), TextAnchor.MiddleRight);
        tag.rectTransform.anchorMin = new Vector2(1, 1);
        tag.rectTransform.anchorMax = new Vector2(1, 1);
        tag.rectTransform.pivot = new Vector2(1, 1);
        tag.rectTransform.anchoredPosition = new Vector2(-44, -30);
        tag.rectTransform.sizeDelta = new Vector2(360, 24);
        tag.text = "TEACHER VIEW   ·   LOCAL RECORD";

        _summary = Label("ReportSummary", sheet, 44, 72, 832, 30, 20,
                         new Color(0.66f, 0.84f, 1f), TextAnchor.MiddleLeft);
        _summary.text = "已达标 0 / 4   ·   总提交 0 次   ·   总体最佳 —";

        _headRule = Line("ReportRule", sheet, 44, 112, 818, 1, new Color(0.32f, 0.45f, 0.60f, 0.35f));

        // 表头
        Header(sheet, "ColLevel", 48, 132, 120, "关卡");
        Header(sheet, "ColState", 360, 132, 120, "状态");
        Header(sheet, "ColAttempts", 480, 132, 80, "提交次数");
        Header(sheet, "ColBest", 554, 132, 100, "最好 RMSD");
        Header(sheet, "ColLast", 654, 132, 100, "最近 RMSD");
        Header(sheet, "ColPar", 762, 132, 100, "达标线");

        // 四行
        const float rowTop = 154f, rowH = 70f, rowStep = 74f;
        _rows = new Row[_levels.Length];
        for (int i = 0; i < _levels.Length; i++)
        {
            var lv = _levels[i];
            var row = new Row();
            var rowRt = MakeRect("ReportRow" + (i + 1), sheet, new Vector2(0, 1), new Vector2(0, 1),
                                 new Vector2(0, 1), new Vector2(44, -(rowTop + i * rowStep)),
                                 new Vector2(832, rowH));
            var rowImg = rowRt.gameObject.AddComponent<Image>();
            rowImg.color = i % 2 == 0
                ? new Color(0.065f, 0.086f, 0.126f, 0.95f)
                : new Color(0.055f, 0.074f, 0.108f, 0.95f);
            UiSkin.Skin(rowRt.gameObject, new Color(lv.Accent.r, lv.Accent.g, lv.Accent.b, 0.22f),
                        1.1f, false);

            var stripRt = MakeRect("RowStrip", rowRt, new Vector2(0, 0), new Vector2(0, 1),
                                   new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(3, -24));
            row.Strip = stripRt.gameObject.AddComponent<Image>();
            row.Strip.color = lv.Accent;
            row.Strip.raycastTarget = false;

            // 序号
            row.Index = SubLabel("Index", rowRt, 20, 14, 52, 42, 26, lv.Accent, TextAnchor.MiddleLeft);
            row.Index.fontStyle = FontStyle.Bold;
            // 关卡名
            row.Title = SubLabel("Title", rowRt, 82, 14, 230, 42, 19,
                                 new Color(0.90f, 0.95f, 1f), TextAnchor.MiddleLeft);
            // 状态 / 提交 / 最好 / 最近 / 达标线
            row.Status = SubLabel("Status", rowRt, 316, 14, 110, 42, 18,
                                  new Color(0.45f, 0.52f, 0.63f), TextAnchor.MiddleLeft);
            row.Attempts = SubLabel("Attempts", rowRt, 436, 14, 70, 42, 18,
                                    new Color(0.82f, 0.88f, 0.96f), TextAnchor.MiddleLeft);
            row.Best = SubLabel("Best", rowRt, 510, 14, 92, 42, 18,
                                new Color(0.82f, 0.88f, 0.96f), TextAnchor.MiddleLeft);
            row.Last = SubLabel("Last", rowRt, 610, 14, 92, 42, 18,
                                new Color(0.72f, 0.80f, 0.90f), TextAnchor.MiddleLeft);
            row.Par = SubLabel("Par", rowRt, 716, 14, 96, 42, 16,
                               new Color(0.55f, 0.65f, 0.78f), TextAnchor.MiddleLeft);
            _rows[i] = row;
        }

        var note = Label("ReportNote", sheet, 44, 448, 832, 22, 13,
                         new Color(0.44f, 0.53f, 0.66f), TextAnchor.MiddleLeft);
        note.text = "达标 = 最好 RMSD ≤ 本关达标线；「未开始」= 还没有按 ENTER 判分。";

        _clearHint = Label("ReportClearHint", sheet, 44, 474, 832, 22, 15,
                           new Color(1f, 0.64f, 0.36f), TextAnchor.MiddleLeft);
        _clearHint.text = "";

        var foot = Label("ReportFoot", sheet, 44, 508, 832, 22, 13,
                         new Color(0.46f, 0.54f, 0.66f), TextAnchor.MiddleLeft);
        foot.text = "T / ESC 关闭   ·   X 两次清空学习记录   ·   记录只保存在本机（PlayerPrefs），不联网、不上传";
    }

    // ---------------- 刷新数据 ----------------

    /// <summary>由 GameApp 在打开 / 判分后调用；数组长度与 DockingLevels.All 一致。</summary>
    public void Refresh(float[] best, bool[] hasBest, int[] attempts, float[] last)
    {
        int pass = 0, total = 0, n = _levels.Length;
        bool anyBest = false;
        float overall = float.MaxValue;

        for (int i = 0; i < _rows.Length; i++)
        {
            var row = _rows[i];
            var lv = _levels[i];
            bool has = hasBest != null && i < hasBest.Length && hasBest[i];
            int att = attempts != null && i < attempts.Length ? attempts[i] : 0;
            float bestV = best != null && i < best.Length ? best[i] : 0f;
            float lastV = last != null && i < last.Length ? last[i] : 0f;

            bool ok = has && bestV <= lv.Par;
            if (ok) pass++;
            total += att;
            if (has) { anyBest = true; overall = Mathf.Min(overall, bestV); }

            row.Index.text = (i + 1).ToString("00");
            row.Title.text = lv.Title;
            row.Attempts.text = att.ToString();
            row.Best.text = has ? bestV.ToString("F2") + " Å" : "—";
            row.Last.text = att > 0 && lastV > 0f ? lastV.ToString("F2") + " Å" : "—";
            row.Par.text = lv.Par.ToString("F2") + " Å";

            if (att <= 0)
            {
                row.Status.text = "未开始";
                row.Status.color = new Color(0.45f, 0.52f, 0.63f);
            }
            else if (ok)
            {
                row.Status.text = "已达标 ✓";
                row.Status.color = new Color(0.48f, 0.95f, 0.62f);
            }
            else
            {
                row.Status.text = "练习中";
                row.Status.color = new Color(1f, 0.78f, 0.45f);
            }
        }

        if (_summary != null)
            _summary.text = "已达标 " + pass + " / " + n + "   ·   总提交 " + total + " 次   ·   总体最佳 "
                            + (anyBest ? overall.ToString("F2") + " Å" : "—");
    }

    public void SetClearHint(bool armed)
    {
        if (_clearHint != null) _clearHint.text = armed ? "再按一次 X 清空全部学习记录（不可撤销）" : "";
    }

    // ---------------- 小工具 ----------------

    static RectTransform MakeRect(string name, Transform parent, Vector2 aMin, Vector2 aMax,
                                  Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        var rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    Text Label(string name, Transform parent, float x, float y, float w, float h, int fs,
               Color c, TextAnchor align)
    {
        var rt = MakeRect(name, parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                          new Vector2(x, -y), new Vector2(w, h));
        var t = rt.gameObject.AddComponent<Text>();
        t.font = _font; t.fontSize = fs; t.color = c;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>行内元素：相对 row 的左上角放（x 向右、y 向下）。</summary>
    Text SubLabel(string name, Transform row, float x, float y, float w, float h, int fs,
                  Color c, TextAnchor align)
    {
        var rt = MakeRect(name, row, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                          new Vector2(x, -y), new Vector2(w, h));
        var t = rt.gameObject.AddComponent<Text>();
        t.font = _font; t.fontSize = fs; t.color = c;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    void Header(Transform sheet, string name, float x, float y, float w, string text)
    {
        var t = Label(name, sheet, x, y, w, 20, 13, new Color(0.42f, 0.53f, 0.68f), TextAnchor.MiddleLeft);
        t.text = text;
    }

    static Image Line(string name, Transform parent, float x, float y, float w, float h, Color c)
    {
        var rt = MakeRect(name, parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                          new Vector2(x, -y), new Vector2(w, h));
        var img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }
}

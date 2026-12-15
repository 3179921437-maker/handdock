using System.Text;
using UnityEngine;
using UnityEngine.UI;

// 版面自检：把每个 Text 的世界矩形换算到画布坐标，检查
//   1) 是否跑出 1280×720 画布（会被裁掉）
//   2) 内容高度是否超过给它的矩形高度（会溢到别的元素上）
//   3) 同级文本之间是否重叠
// 这样"排版有没有炸"就不再依赖看图判断。
// 用法：-executeMethod UiCheck.Run
public static class UiCheck
{
    static readonly StringBuilder L = new StringBuilder();
    static int _bad;

    public static void Run()
    {
        var root = new GameObject("UiCheckRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();
        L.AppendLine("=== UI CHECK (1280x720) ===");
        Report("选关界面", app.Ui);

        app.StartLevel(0);
        Report("第 1 关 HUD", app.Demo.Ui);

        L.AppendLine(_bad == 0 ? "RESULT ui=PASS" : "RESULT ui=FAIL items=" + _bad);
        Debug.Log(L.ToString());
    }

    static void Report(string title, Canvas canvas)
    {
        if (canvas == null) { L.AppendLine("  FAIL  " + title + "：没有 canvas"); _bad++; return; }
        Canvas.ForceUpdateCanvases();

        var canvasRect = canvas.GetComponent<RectTransform>();
        var half = canvasRect.rect.size * 0.5f;   // 画布局部坐标以中心为原点
        var texts = canvas.GetComponentsInChildren<Text>(true);
        L.AppendLine("-- " + title + "  texts=" + texts.Length);

        var boxes = new System.Collections.Generic.List<(string name, Rect rect)>();
        foreach (var t in texts)
        {
            if (!t.gameObject.activeInHierarchy) continue;

            var rt = t.rectTransform;
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                var p = canvasRect.InverseTransformPoint(c[i]);
                min = Vector2.Min(min, p); max = Vector2.Max(max, p);
            }
            var rect = new Rect(min, max - min);

            bool offCanvas = min.x < -half.x - 2 || min.y < -half.y - 2
                          || max.x > half.x + 2 || max.y > half.y + 2;
            bool spill = t.preferredHeight > rect.height + 2f;
            string flag = (offCanvas ? " 出界" : "") + (spill ? " 溢出" : "");
            if (offCanvas || spill) _bad++;

            L.AppendLine(string.Format("   {0,-14} {1,4:F0},{2,4:F0} {3,4:F0}x{4,4:F0}  prefH={5,4:F0}  「{6}」{7}",
                         t.name, rect.x, rect.y, rect.width, rect.height, t.preferredHeight,
                         Short(t.text), flag));
            float inkW = Mathf.Min(rect.width, t.preferredWidth);
            float inkX = t.alignment == TextAnchor.MiddleCenter ? rect.x + (rect.width - inkW) * 0.5f
                       : t.alignment == TextAnchor.MiddleRight ? rect.x + rect.width - inkW
                       : rect.x;
            boxes.Add((t.name, new Rect(inkX, rect.y, inkW, rect.height)));
        }

        // 重叠：只比较同级的（父物体相同）
        for (int i = 0; i < boxes.Count; i++)
            for (int j = i + 1; j < boxes.Count; j++)
            {
                if (boxes[i].rect.Overlaps(boxes[j].rect))
                {
                    string a = boxes[i].name, b = boxes[j].name;
                    if (a == "ToastText" || b == "ToastText") continue;   // 提示条故意压在顶层
                    L.AppendLine("   !重叠 " + a + " × " + b);
                    _bad++;
                }
            }
    }

    static string Short(string s)
    {
        if (string.IsNullOrEmpty(s)) return "(空)";
        s = s.Replace("\n", " / ");
        return s.Length <= 34 ? s : s.Substring(0, 34) + "…";
    }
}
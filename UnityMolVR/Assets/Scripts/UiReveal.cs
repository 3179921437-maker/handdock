using System.Collections.Generic;
using UnityEngine;

// ============================================================================
//  UI 入场动画：错峰滑入 + 淡入。
//
//  用法：
//      var reveal = UiReveal.Attach(canvasRoot);
//      reveal.Add(titleRect, new Vector2(0, -26), 0.00f, 0.38f);
//      ...
//      reveal.Play();        // 播放
//      reveal.Step(dt);      // 由宿主（GameApp/DockingDemo）在 Update/StepAnimation 里驱动
//      reveal.SnapDone();    // 直接落到最终态（editmode 测试必须走这里）
//
//  注意：basePos 记录的是 Add 时的 anchoredPosition，所有动画都只改
//  "从 basePos 偏移" 这一项，所以不会把布局推歪。
// ============================================================================
public class UiReveal : MonoBehaviour
{
    class Item
    {
        public RectTransform rt;
        public CanvasGroup group;
        public Vector2 offset;
        public float delay;
        public float dur;
        public Vector2 basePos;
        public float baseAlpha;
    }

    readonly List<Item> _items = new List<Item>();
    float _t;
    bool _running;

    public bool Running { get { return _running; } }
    public int Count { get { return _items.Count; } }

    public static UiReveal Attach(GameObject go)
    {
        var r = go.GetComponent<UiReveal>();
        if (r == null) r = go.AddComponent<UiReveal>();
        return r;
    }

    public void Add(RectTransform rt, Vector2 offset, float delay = 0f, float dur = 0.34f)
    {
        if (rt == null) return;
        var group = rt.GetComponent<CanvasGroup>();
        if (group == null) group = rt.gameObject.AddComponent<CanvasGroup>();
        _items.Add(new Item
        {
            rt = rt,
            group = group,
            offset = offset,
            delay = delay,
            dur = Mathf.Max(0.01f, dur),
            basePos = rt.anchoredPosition,
            baseAlpha = 1f,
        });
    }

    public void Play()
    {
        _t = 0f;
        _running = _items.Count > 0;
        Apply(0f);
    }

    public void SnapDone()
    {
        _running = false;
        _t = 0f;
        foreach (var it in _items)
        {
            if (it.rt == null) continue;
            it.rt.anchoredPosition = it.basePos;
            if (it.group != null) it.group.alpha = it.baseAlpha;
        }
    }

    public void Step(float dt)
    {
        if (!_running) return;
        _t += dt;
        Apply(_t);
    }

    void Apply(float t)
    {
        bool all = true;
        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i];
            if (it.rt == null || it.group == null) continue;
            float local = Mathf.Clamp01((t - it.delay) / it.dur);
            if (local < 1f) all = false;
            float e = AnimEase.OutCubic(local);
            it.group.alpha = it.baseAlpha * e;
            it.rt.anchoredPosition = it.basePos + it.offset * (1f - e);
        }
        if (all) _running = false;
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 头显里用手柄射线点世界空间 UI：射线撞画布平面 → 换算到画布局部坐标 → 落在哪个 RectTransform 里。
/// 刻意不用 Physics / GraphicRaycaster / PointerEventData：我们的画布本来就是 world-space，
/// 自己算平面交点最直接，也不会被 EventSystem 的输入模块绑死。
/// </summary>
public class VrUiPointer : MonoBehaviour
{
    public Transform Hand;                 // 右手（HandTracker 所在物体）
    public float MaxDistance = 6f;
    public Color Normal = Color.white;
    public Color HoverColor = new Color(0.45f, 1f, 0.7f);
    public Color PressColor = new Color(1f, 1f, 0.5f);

    public RectTransform Hover { get; private set; }
    public int ButtonCount { get { return _buttons.Count; } }
    public Button HoverButton { get; private set; }

    readonly List<Button> _buttons = new List<Button>();
    float _nextScan;
    bool _prevTrigger;
    Image _lastHoverImg;
    Color _lastHoverColor;

    void Update()
    {
        if (Hand == null) return;

        if (Time.unscaledTime > _nextScan) { _nextScan = Time.unscaledTime + 0.5f; Rescan(); }

        Button b = Hit(Hand.position, Hand.forward, out var rt);
        if (_lastHoverImg != null) _lastHoverImg.color = _lastHoverColor;
        _lastHoverImg = null;
        Hover = rt; HoverButton = b;

        var ht = Hand.GetComponent<HandTracker>();
        bool trig = ht != null && ht.Trigger > 0.55f;
        if (b != null)
        {
            var img = b.GetComponent<Image>();
            if (img != null) { _lastHoverImg = img; _lastHoverColor = img.color; img.color = trig ? PressColor : HoverColor; }
            if (trig && !_prevTrigger) { Debug.Log("VRUI click " + b.name); b.onClick.Invoke(); }
        }
        _prevTrigger = trig;
    }

    public void Rescan()
    {
        _buttons.Clear();
        // 所有已挂载的 world-space 画布
        var canvases = FindObjectsOfType<Canvas>();
        foreach (var c in canvases)
        {
            if (c.renderMode != RenderMode.WorldSpace) continue;
            foreach (var b in c.GetComponentsInChildren<Button>(true)) if (b.isActiveAndEnabled) _buttons.Add(b);
        }
    }

    /// <summary>射线命中的按钮；rt 返回命中的那个 RectTransform。</summary>
    public Button Hit(Vector3 origin, Vector3 dir, out RectTransform rt)
    {
        rt = null;
        Button best = null;
        float bestDist = MaxDistance;

        foreach (var b in _buttons)
        {
            if (b == null) continue;
            var crt = b.transform as RectTransform;
            var canvas = b.GetComponentInParent<Canvas>();
            if (crt == null || canvas == null || canvas.renderMode != RenderMode.WorldSpace) continue;

            var plane = new Plane(canvas.transform.forward, canvas.transform.position);
            if (!plane.Raycast(new Ray(origin, dir), out float d) || d < 0f || d > MaxDistance) continue;
            if (d > bestDist) continue;

            var p = origin + dir * d;
            var local = crt.InverseTransformPoint(p);
            var r = crt.rect;
            if (local.x >= r.xMin && local.x <= r.xMax && local.y >= r.yMin && local.y <= r.yMax)
            { best = b; bestDist = d; rt = crt; }
        }
        return best;
    }
}
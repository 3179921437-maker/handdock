using UnityEngine;

/// <summary>
/// UI 统一字体：优先用打进包的思源黑体/Noto Sans SC（OFL），
/// 保证 macOS 和 Windows 上字宽、行高、断行一致。
/// 以前用 GetBuiltinResource&lt;Font&gt;("LegacyRuntime.ttf")，中文靠系统字体回退，
/// 苹方和微软雅黑的度量不同，Windows 上可能出现截断。
/// </summary>
public static class UiFont
{
    static Font _font;

    public static Font Get()
    {
        if (_font != null) return _font;
        _font = Resources.Load<Font>("Fonts/NotoSansSC-Regular");
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return _font;
    }
}

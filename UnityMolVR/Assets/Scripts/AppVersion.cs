using UnityEngine;

/// <summary>
/// 版本号的唯一来源：直接读 ProjectSettings 的 bundleVersion（Application.version），
/// 不在代码里再写一份字面量——写两份迟早对不上，界面显示的是包真正带的那个号。
/// </summary>
public static class AppVersion
{
    /// <summary>纯版本号，如 "0.1.0"。</summary>
    public static string Number => string.IsNullOrEmpty(Application.version) ? "0.0.0" : Application.version;

    /// <summary>带前缀，如 "v0.1.0"，界面直接用这个。</summary>
    public static string Tag => "v" + Number;
}

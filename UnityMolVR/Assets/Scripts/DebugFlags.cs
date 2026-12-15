using UnityEngine;

// 命令行开关，只用于出包后定位"洋红/不显示"这类只能在 player 里复现的问题。
// 例：./UnityMolVR -noglow -plainmat
public static class DebugFlags
{
    public static bool NoGlow, PlainMat, NoAtoms;
    // -clean：出图用。隐藏自检面板与教学引导框，只留打分面板、配体与底部按键条。
    public static bool Clean;
    static bool _parsed;

    public static void Parse()
    {
        if (_parsed) return;
        _parsed = true;
        foreach (var a in System.Environment.GetCommandLineArgs())
        {
            if (a == "-noglow") NoGlow = true;
            else if (a == "-plainmat") PlainMat = true;
            else if (a == "-noatoms") NoAtoms = true;
            else if (a == "-clean") Clean = true;
        }
        Debug.Log("FLAGS noglow=" + NoGlow + " plainmat=" + PlainMat + " noatoms=" + NoAtoms
                  + " clean=" + Clean);
    }

    /// <summary>把 -clean 要求的叠加层关掉。可反复调用（换关会重建 UI）。</summary>
    public static void ApplyClean()
    {
        if (!Clean) return;
        if (RuntimeStats.I != null) RuntimeStats.I.SetVisible(false);
        var tut = GameObject.Find("Tutorial");
        if (tut != null) tut.SetActive(false);
        // 顶部关卡标题/任务说明压在蛋白上，出图时不要
        foreach (var n in new[] { "LevelTitle", "LevelBrief", "Verdict" })
        {
            var go = GameObject.Find(n);
            if (go != null) go.SetActive(false);
        }
    }
}

using UnityEngine;

// 命令行开关，只用于出包后定位"洋红/不显示"这类只能在 player 里复现的问题。
// 例：./UnityMolVR -noglow -plainmat
public static class DebugFlags
{
    public static bool NoGlow, PlainMat, NoAtoms;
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
        }
        Debug.Log("FLAGS noglow=" + NoGlow + " plainmat=" + PlainMat + " noatoms=" + NoAtoms);
    }
}

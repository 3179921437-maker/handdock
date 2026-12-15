using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 打包前把"运行时靠 Shader.Find 按名字查找"的 shader 塞进 Always Included Shaders。
/// 不做这一步，自定义 shader 文件虽然躺在 Assets/Shaders 里，却因为没有材质资产引用它
/// 而被构建剔除 —— 编辑器里一切正常，出包进关后分子一根都画不出来（纯色背景）。
/// </summary>
public static class ShaderEnsure
{
    // 与 MoleculeRenderer / GlowPoints / VrRig 里的候选保持一致
    static readonly string[] Needed =
    {
        "MolViz/AtomInstanced",
        "MolViz/Glow",
        "Unlit/Color",
        "Hidden/Internal-Colored",
        "Standard",
        "Sprites/Default",
    };

    public static void Ensure()
    {
        var gs = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
        if (gs == null) { Debug.LogError("SHADERENSURE GraphicsSettings missing"); return; }
        var so = new SerializedObject(gs);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null) { Debug.LogError("SHADERENSURE m_AlwaysIncludedShaders missing"); return; }

        var have = new HashSet<Shader>();
        for (int i = 0; i < arr.arraySize; i++)
        {
            var o = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
            if (o != null) have.Add(o);
        }

        int added = 0, missing = 0;
        foreach (var name in Needed)
        {
            var sh = Shader.Find(name);
            if (sh == null) { Debug.LogWarning("SHADERENSURE 找不到 shader: " + name); missing++; continue; }
            if (have.Contains(sh)) continue;
            arr.InsertArrayElementAtIndex(arr.arraySize);
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            have.Add(sh);
            added++;
        }
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        Debug.Log($"SHADERENSURE added={added} missing={missing} total={arr.arraySize}");
    }
}
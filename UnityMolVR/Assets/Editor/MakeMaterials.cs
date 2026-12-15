using UnityEditor;
using UnityEngine;

// 把运行时用到的两个自定义 shader 做成材质资产放进 Resources：
// 只要有一个材质资产引用它，shader 就一定会被打进包（比 Always Included 稳，且不会触发
// OSX 打包时写 unity_builtin_extra 失败的那个断言）。
public static class MakeMaterials
{
    public static void Run()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        Make("Assets/Resources/MolVizAtom.mat", "MolViz/AtomInstanced");
        Make("Assets/Resources/MolVizGlow.mat", "MolViz/Glow");
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    static void Make(string path, string shaderName)
    {
        var sh = Shader.Find(shaderName);
        if (sh == null) { Debug.LogError("MAKEMAT 找不到 shader " + shaderName); return; }
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(sh) { enableInstancing = true };
            AssetDatabase.CreateAsset(m, path);
        }
        else { m.shader = sh; m.enableInstancing = true; }
        EditorUtility.SetDirty(m);
        Debug.Log("MAKEMAT " + path + " <- " + shaderName + " supported=" + sh.isSupported);
    }
}

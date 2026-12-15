using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 生成可运行的主场景：一个挂着 GameApp 的空物体就够，其余全部运行时自建。
// 用法：-executeMethod MakeScene.Run
public static class MakeScene
{
    const string ScenePath = "Assets/Scenes/HandDock.unity";

    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var go = new GameObject("HandDock");
        go.AddComponent<GameApp>();

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);

        // 放进 Build Settings 的第一位，免得打包出来是空场景
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        list.RemoveAll(s => s.path == ScenePath);
        list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("MAKESCENE ok " + ScenePath + " buildScenes=" + EditorBuildSettings.scenes.Length);
    }
}
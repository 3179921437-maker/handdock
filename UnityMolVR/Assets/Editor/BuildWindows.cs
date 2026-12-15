using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 出 Windows 桌面播放器：同一个工程换 BuildTarget，代码零改动。
// 产物是 exe + UnityPlayer.dll + HandDock_Data/ 三件套，必须整套拷，只给 exe 打不开。
public static class BuildWindows
{
    public static void Run()
    {
        PlayerSettings.runInBackground = true;
        if (System.IO.Directory.Exists("Builds/Windows"))
            System.IO.Directory.Delete("Builds/Windows", true);
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/HandDock.unity" },
            locationPathName = "Builds/Windows/HandDock.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        var rep = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"WINDOWS result={rep.summary.result} bytes={rep.summary.totalSize} errors={rep.summary.totalErrors} time={rep.summary.totalTime}");
    }
}

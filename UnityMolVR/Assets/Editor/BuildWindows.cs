using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 出 Windows 桌面播放器：同一个工程换 BuildTarget，代码零改动。
// 产物是 exe + UnityPlayer.dll + HandDock_Data/ 三件套，必须整套拷，只给 exe 打不开。
// 目录名带版本号，exe 名固定 HandDock.exe（改 exe 名会让 Unity 生成的 Data 目录名对不上）。
public static class BuildWindows
{
    public static void Run()
    {
        PlayerSettings.runInBackground = true;
        var dir = "Builds/Windows-" + AppVersion.Tag;
        if (System.IO.Directory.Exists(dir))
            System.IO.Directory.Delete(dir, true);
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/HandDock.unity" },
            locationPathName = dir + "/HandDock.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        var rep = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"WINDOWS result={rep.summary.result} bytes={rep.summary.totalSize} errors={rep.summary.totalErrors} time={rep.summary.totalTime} dir={dir}");
    }
}

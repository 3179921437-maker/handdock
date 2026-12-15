using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 出 macOS 桌面播放器（用来验证 player 里的运行时逻辑，例如自检面板）
public static class BuildDesktop
{
    public static void Run()
    {
        PlayerSettings.runInBackground = true;   // 窗口失去焦点也要继续跑（否则一测试就暂停）
        // 只清产品目录，PlayerDataCache 交给 Unity 自己管（手动删它会让下一次构建提前失败）
        if (System.IO.Directory.Exists("Builds/Desktop/HandDock.app"))
            System.IO.Directory.Delete("Builds/Desktop/HandDock.app", true);
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/HandDock.unity" },
            locationPathName = "Builds/Desktop/HandDock.app",
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None,
        };
        var rep = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"DESKTOP result={rep.summary.result} bytes={rep.summary.totalSize} errors={rep.summary.totalErrors} time={rep.summary.totalTime}");
    }
}

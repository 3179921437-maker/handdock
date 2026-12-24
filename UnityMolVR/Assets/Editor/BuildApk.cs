using UnityEditor;
using UnityEngine;

/// <summary>命令行出 Android APK（Quest 可直接侧载）。产物名带版本号。</summary>
public static class BuildApk
{
    public static void Run()
    {
        // 必须清掉上一次的 gradle/il2cpp 暂存目录，否则：
        // ① 包内会出现 "libil2cpp 2.so" / "global-metadata 2.dat" 三份，每打一次大 11 MB
        //   （实测 23 MB → 34 MB → 45 MB）；
        // ② 更严重时会 ld.lld 报几十个 duplicate symbol（同一份 Assembly-CSharp 被编两遍），
        //   打包直接失败。只删 Temp/il2cppOutput 不够，得连 Library/il2cppBuildCache 一起删；
        //   若删完还报 duplicate symbol，再删 Library/Bee（代价是一次 ~2 分钟全量重建）。
        // ③ 2026-12-24 追查：Library/Bee/Android/Prj/IL2CPP/Gradle 也会累积重复文件
        //   （实测 1.6 GB / 465 个 "xxx 2.so"），而且这些重复文件是 compressed,dataless
        //   （iCloud 同步），Gradle 读其中一个就卡死在 FileInputStream.readBytes（13 分钟不动）。
        //   所以整个 Gradle 暂存目录也一起删，Unity 下次构建会重新生成。
        foreach (var d in new[] { "Temp/il2cppOutput", "Temp/gradleOut", "Temp/StagingArea", "Library/il2cppBuildCache",
                                  "Library/Bee/Android/Prj/IL2CPP/Gradle" })
            if (System.IO.Directory.Exists(d)) System.IO.Directory.Delete(d, true);
        var outApk = "Builds/HandDock-" + AppVersion.Tag + ".apk";
        var scenes = new[] { "Assets/Scenes/HandDock.unity" };
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outApk,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        });
        var s = report.summary;
        Debug.Log("BUILD result=" + s.result + " bytes=" + s.totalSize + " errors=" + s.totalErrors
                  + " warnings=" + s.totalWarnings + " time=" + s.totalTime + " out=" + s.outputPath);
    }
}

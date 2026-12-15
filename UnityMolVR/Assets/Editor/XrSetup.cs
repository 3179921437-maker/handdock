using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Management;

/// <summary>
/// 用代码把 XR Plug-in Management 配起来（项目里没有手动点过的 XR 设置资产）。
/// 目标：Standalone（编辑器里跑 Device Simulator/Mock Runtime）+ Android（Quest APK）。
/// </summary>
public static class XrSetup
{
    const string LoaderType = "UnityEngine.XR.OpenXR.OpenXRLoader";

    [MenuItem("HandDock/Setup XR")]
    public static void Run()
    {
        var perTarget = GetOrCreatePerTarget();
        if (perTarget == null) { Debug.Log("XRSETUP FAIL 无法创建 XRGeneralSettingsPerBuildTarget"); return; }

        foreach (var group in new[] { BuildTargetGroup.Standalone, BuildTargetGroup.Android })
        {
            if (!perTarget.HasSettingsForBuildTarget(group))
                perTarget.CreateDefaultSettingsForBuildTarget(group);

            var settings = perTarget.SettingsForBuildTarget(group);
            if (settings == null) { Debug.Log("XRSETUP FAIL " + group + " 无 settings"); continue; }

            if (settings.Manager == null)
            {
                var mgr = ScriptableObject.CreateInstance<XRManagerSettings>();
                mgr.name = group + " Manager";
                AssetDatabase.AddObjectToAsset(mgr, AssetDatabase.GetAssetOrScenePath(perTarget));
                settings.Manager = mgr;
            }

            bool ok = XRPackageMetadataStore.AssignLoader(settings.Manager, LoaderType, group);
            var names = new List<string>();
            foreach (var l in settings.Manager.activeLoaders) names.Add(l == null ? "null" : l.GetType().Name);
            Debug.Log("XRSETUP " + group + " assign=" + ok + " loaders=[" + string.Join(",", names) + "] Manager=" + (settings.Manager != null));
        }

        EditorUtility.SetDirty(perTarget);
        AssetDatabase.SaveAssets();

        // Android 出包的最低要求（Quest 系一律 64 位 IL2CPP）
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.handdock.vr");

        // OpenXR 校验：GLES 不支持 Gamma，必须 Linear；Quest 上用 Vulkan 优先
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[]
        {
            UnityEngine.Rendering.GraphicsDeviceType.Vulkan,
            UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3,
        });

        Debug.Log("XRSETUP done colorSpace=" + PlayerSettings.colorSpace);
    }

    static XRGeneralSettingsPerBuildTarget GetOrCreatePerTarget()
    {
        var t = typeof(XRGeneralSettingsPerBuildTarget);
        var m = t.GetMethod("GetOrCreate", BindingFlags.NonPublic | BindingFlags.Static);
        if (m == null) { Debug.Log("XRSETUP 找不到 GetOrCreate"); return null; }
        return m.Invoke(null, null) as XRGeneralSettingsPerBuildTarget;
    }
}

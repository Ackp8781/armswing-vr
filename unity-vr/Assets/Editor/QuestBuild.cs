using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

// Project settings for the Quest, and the signed app.
public static class QuestBuild
{
    [MenuItem("Game/Set up project")]
    public static void Setup()
    {
        PlayerSettings.companyName = "Pokol";
        PlayerSettings.productName = "Pokol";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        var a = NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(a, "io.github.ackp8781.armswingvr"); // same as the first version, so it installs over it; that is why the old name stays in here
        PlayerSettings.SetScriptingBackend(a, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)29;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
        PlayerSettings.Android.forceInternetPermission = true; // for the update notice
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
        PlayerSettings.SetMobileMTRendering(a, true);
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.SplashScreen.show = false; // the headset shows our own picture until the loading screen is there
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.SetIcons(a, new[] { AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/icon.png") }, IconKind.Any);
        var player = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        player.FindProperty("activeInputHandler").intValue = 1; // the new Input System
        player.ApplyModifiedPropertiesWithoutUndo();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, true);
            QualitySettings.antiAliasing = 4; QualitySettings.vSyncCount = 0; QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            QualitySettings.shadows = ShadowQuality.Disable;
        }

        Directory.CreateDirectory("Assets/XR");
        AssetDatabase.Refresh();
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget per) || per == null)
        {
            per = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(per, "Assets/XR/XRGeneralSettings.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, per, true);
        }
        var group = BuildTargetGroup.Android;
        if (!per.HasSettingsForBuildTarget(group)) per.CreateDefaultSettingsForBuildTarget(group);
        if (!per.HasManagerSettingsForBuildTarget(group)) per.CreateDefaultManagerSettingsForBuildTarget(group);
        if (!XRPackageMetadataStore.AssignLoader(per.ManagerSettingsForBuildTarget(group), "UnityEngine.XR.OpenXR.OpenXRLoader", group)) Debug.LogError("[game] could not switch on OpenXR");
        FeatureHelpers.RefreshFeatures(group);
        var xr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
        xr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
        foreach (var f in xr.GetFeatures())
        {
            string n = f.GetType().Name;
            f.enabled = n is "MetaQuestFeature" or "OculusTouchControllerProfile" or "MetaQuestTouchPlusControllerProfile" or "MetaQuestTouchProControllerProfile";
            if (f.enabled) Debug.Log("[game] OpenXR feature on: " + n);
            if (f is UnityEngine.XR.OpenXR.Features.MetaQuestSupport.MetaQuestFeature quest) quest.systemSplashScreen = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/splash.png");
            EditorUtility.SetDirty(f);
        }
        EditorUtility.SetDirty(xr); EditorUtility.SetDirty(per);
        AssetDatabase.SaveAssets();
        Debug.Log("[game] project set up");
    }

    // Needs APP_CODE, APP_NAME, APP_OUT, KEY_FILE and KEY_PASS_FILE in the environment. No password is saved in the project.
    public static void Build()
    {
        string Env(string k) => Environment.GetEnvironmentVariable(k) ?? throw new Exception("missing " + k);
        int code = int.Parse(Env("APP_CODE"));
        File.WriteAllText("Assets/version_code.txt", code.ToString());
        AssetDatabase.Refresh();
        PlayerSettings.Android.bundleVersionCode = code;
        PlayerSettings.bundleVersion = Env("APP_NAME");
        string pass = File.ReadAllText(Env("KEY_PASS_FILE")).Trim();
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = Env("KEY_FILE");
        PlayerSettings.Android.keystorePass = pass;
        PlayerSettings.Android.keyaliasName = "android";
        PlayerSettings.Android.keyaliasPass = pass;
        try
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { SceneMaker.LoadingPath, SceneMaker.ScenePath }, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, locationPathName = Env("APP_OUT") });
            Debug.Log($"[game] build {report.summary.result}, {report.summary.totalErrors} errors, {report.summary.totalSize / 1e6:F1} MB, {report.summary.totalTime.TotalSeconds:F0} s");
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("build failed");
        }
        finally
        {
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.keystoreName = PlayerSettings.Android.keystorePass = PlayerSettings.Android.keyaliasName = PlayerSettings.Android.keyaliasPass = "";
            AssetDatabase.SaveAssets();
        }
    }
}

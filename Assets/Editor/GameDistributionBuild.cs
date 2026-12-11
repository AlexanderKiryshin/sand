using System;
using System.IO;
using System.Linq;
using MirraGames.SDK.Common;
using MirraGames.SDK.Editor;
using MirraGames.SDK.MirraWeb;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class GameDistributionBuild
{
    public const string GameId = "0297ed464d854e1e947dfb38a706c8d4";
    public const string Output = "Builds/GameDistribution/sand-gd-20261210-textures-1024";

    public static void Configure()
    {
        var editor = PreferencesEditor.CreateEditor();
        const string config = "MirraWebConfiguration";
        editor.SetBuildConfigurationName(config);
        editor.SetBool(config, "Framework_PropertyGroup.Override", true);
        editor.SetString(config, "Framework_PropertyGroup", JsonUtility.ToJson(new Framework_PropertyGroup { forcePlatformType = "GameDistribution" }));
        editor.SetBool(config, "GameDistribution_PropertyGroup.Override", true);
        editor.SetString(config, "GameDistribution_PropertyGroup", JsonUtility.ToJson(new GameDistribution_PropertyGroup {
            gameId = GameId, interstitialInterval = 120, adsLocale = "en", adsDebug = false, adsAutoplay = false
        }));
        string defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.WebGL);
        if (!defines.Split(';').Contains("SAND_GAMEDISTRIBUTION"))
            PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.WebGL, defines + ";SAND_GAMEDISTRIBUTION");
        PlayerSettings.WebGL.template = "PROJECT:MirraGamesTemplate-1.0.3";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.initialMemorySize = 32;
        PlayerSettings.WebGL.maximumMemorySize = 512;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);
        PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.SetTemplateCustomValue("PORTRAIT_ONLY", "true");
        PlayerSettings.SetTemplateCustomValue("LANDSCAPE_ONLY", "false");
        PlayerSettings.SetTemplateCustomValue("DESKTOP_ASPECT_RATIO", "0.5625");
        PlayerSettings.SetTemplateCustomValue("MOBILE_PORTRAIT_ASPECT_RATIO", "");
        PlayerSettings.bundleVersion = "0.1.41";
        AssetDatabase.SaveAssets();
        Debug.Log("GD_CONFIGURED " + GameId);
    }

    public static void Build()
    {
        GameDistributionOrientationChecks.Run();
        GameDistributionAdOverlayChecks.Run();
        PlayerSettings.bundleVersion = "0.1.41";
        PlayerSettings.productName = "Sand Pictures Color Sorting";
        OptimizeCosmeticTextures();
        AssetDatabase.SaveAssets();
        if (!SandPlatform.IsGameDistribution || EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            throw new InvalidOperationException("Configure GameDistribution and reload scripts with WebGL active first.");
        var reader = PreferencesReader.CreateReader();
        var framework = reader.GetPropertyGroup<Framework_PropertyGroup>("MirraWebConfiguration");
        var gd = reader.GetPropertyGroup<GameDistribution_PropertyGroup>("MirraWebConfiguration");
        if (reader.GetBuildConfigurationName() != "MirraWebConfiguration" || framework.forcePlatformType != "GameDistribution" || gd.gameId != GameId)
            throw new InvalidOperationException("GameDistribution configuration mismatch.");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            target = BuildTarget.WebGL, locationPathName = Output, options = BuildOptions.None
        });
        Directory.CreateDirectory("tasks/gamedistribution-20261209");
        File.WriteAllText("tasks/gamedistribution-20261209/build-result.txt",
            "Result: " + report.summary.result + "\nUnity: " + Application.unityVersion + "\nGame ID: " + GameId
            + "\nOutput: " + Path.GetFullPath(Output) + "\nBytes: " + report.summary.totalSize + "\nDuration: " + report.summary.totalTime);
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("GameDistribution build failed.");
        Debug.Log("GD_BUILD_PASS " + report.summary.totalSize);
    }

    private static void OptimizeCosmeticTextures()
    {
        const string previousExcluded = "Assets/GameDistributionExcluded/ThemeBackgrounds";
        if (Directory.Exists(previousExcluded))
            foreach (string path in Directory.GetFiles(previousExcluded, "*.png"))
            {
                string error = AssetDatabase.MoveAsset(path.Replace('\\', '/'), "Assets/Resources/ThemeBackgrounds/" + Path.GetFileName(path));
                if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            }
        // Keep the requested 1024 limit in both the build and texture importer.
        foreach (string path in Directory.GetFiles("Assets/Resources/ThemeBackgrounds", "background_*.png"))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
            var settings = importer.GetPlatformTextureSettings("WebGL");
            if (settings.overridden && settings.maxTextureSize == 1024) continue;
            settings.name = "WebGL"; settings.overridden = true; settings.maxTextureSize = 1024;
            importer.SetPlatformTextureSettings(settings);
            importer.SaveAndReimport();
        }
    }
}

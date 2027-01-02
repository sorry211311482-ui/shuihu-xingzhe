#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class VegetationBenchmarkBuild
{
    public static void Build()
    {
        var args = Environment.GetCommandLineArgs();
        var output = args[Array.IndexOf(args, "-vegetationPlayer") + 1];
        if (!output.EndsWith(".app", StringComparison.Ordinal) || Directory.Exists(output))
            throw new ArgumentException("Supply a new test-only .app path.");
        const string scene = "Assets/SongfengWeatherDemo.unity";
        PlayerSettings.companyName = "XingzheVegetationTest";
        PlayerSettings.productName = "SongfengVegetationBench";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "local.xingzhe.vegetationbench");
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.enableFrameTimingStats = true;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { scene },
            target = BuildTarget.StandaloneOSX,
            locationPathName = output,
            options = BuildOptions.None
        });
        Debug.Log($"Vegetation benchmark build: {report.summary.result}, {report.summary.totalErrors} errors");
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Benchmark player build did not succeed.");
    }
}
#endif

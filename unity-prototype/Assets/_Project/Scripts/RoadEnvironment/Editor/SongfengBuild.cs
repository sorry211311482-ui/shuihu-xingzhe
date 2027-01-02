#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Xingzhe.Editor;

namespace Xingzhe.RoadEnvironment
{
    public static class SongfengBuild
    {
        public const string ScenePath = "Assets/SongfengWeatherDemo.unity";

        public static void Prepare()
        {
            var shadows = QualitySettings.shadows;
            float distance = QualitySettings.shadowDistance;
            try
            {
                JingyanggangSceneBuilder.PreviewHighway();
                if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath))
                    throw new InvalidOperationException("Could not save the Songfeng Post preview.");
            }
            finally
            {
                QualitySettings.shadows = shadows;
                QualitySettings.shadowDistance = distance;
            }
        }

        public static void Build()
        {
            var args = System.Environment.GetCommandLineArgs();
            int outputIndex = Array.IndexOf(args, "-songfengOutput");
            if (outputIndex < 0 || outputIndex + 1 >= args.Length)
                throw new ArgumentException("Supply -songfengOutput with a new .app path.");
            string output = args[outputIndex + 1];
            if (Directory.Exists(output) || !output.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Choose a new macOS app bundle path.");

            // Use the saved scene also loaded by EditMode/PlayMode verification.
            if (!File.Exists(ScenePath)) Prepare();
            PlayerSettings.companyName = "XingzheDemo";
            PlayerSettings.productName = "官道 · 松风驿整合版";
            PlayerSettings.bundleVersion = "2.3.2";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.xingzhedemo.guandaointegrated");
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.enableFrameTimingStats = true;

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                target = BuildTarget.StandaloneOSX,
                locationPathName = output,
                options = BuildOptions.None
            });
            Debug.Log($"SONGFENG BUILD {report.summary.result}: {report.summary.totalErrors} errors, {report.summary.totalSize} bytes.");
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Songfeng Post Mac build failed.");
        }
    }
}
#endif

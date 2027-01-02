using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Xingzhe.Arena;
using Xingzhe.Editor;

namespace Xingzhe.GuandaoAtmosphere.Demo
{
    public static class GuandaoAtmosphereMenu
    {
        const string ProfilePath = "Assets/_Project/GuandaoAtmosphere/Config/SongfengPost.asset";
        const string BuildScene = "Assets/_Project/GuandaoAtmosphere/Demo/GuandaoAtmosphereGenerated.unity";

        [MenuItem("Xingzhe/Preview Guandao Atmosphere")]
        public static void Preview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            JingyanggangSceneBuilder.PreviewHighway();

            var driver = UnityEngine.Object.FindAnyObjectByType<JingyanggangDriver>();
            var sun = UnityEngine.Object.FindObjectsByType<Light>()
                .Single(light => light.type == LightType.Directional);
            var profile = AssetDatabase.LoadAssetAtPath<GuandaoAtmosphereProfile>(ProfilePath);
            if (!profile || !driver || !driver.TownPreview)
                throw new InvalidOperationException("The current Highway preview or Songfeng Post profile is missing.");

            var controller = driver.Route.GetComponent<GuandaoAtmosphereController>();
            if (!controller) controller = driver.Route.gameObject.AddComponent<GuandaoAtmosphereController>();
            controller.Configure(profile, sun);
            var sample = driver.gameObject.AddComponent<GuandaoAtmosphereDemo>();
            sample.driver = driver;
            sample.atmosphere = controller;
            sample.sun = sun;
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        // Unity -executeMethod Xingzhe.GuandaoAtmosphere.Demo.GuandaoAtmosphereMenu.BuildMac -guandao-app /absolute/path.app
        public static void BuildMac()
        {
            var args = System.Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-guandao-app");
            if (index < 0 || index + 1 >= args.Length || AssetDatabase.LoadMainAssetAtPath(BuildScene))
                throw new InvalidOperationException("Set -guandao-app and reserve the temporary build-scene path.");

            string destination = Path.GetFullPath(args[index + 1]);
            if (Directory.Exists(destination) || File.Exists(destination))
                throw new InvalidOperationException("Choose a fresh destination for the demo app.");

            string name = PlayerSettings.productName;
            string company = PlayerSettings.companyName;
            string identifier = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone);
            int width = PlayerSettings.defaultScreenWidth, height = PlayerSettings.defaultScreenHeight;
            var mode = PlayerSettings.fullScreenMode;
            bool timings = PlayerSettings.enableFrameTimingStats;
            bool sceneSaved = false;
            try
            {
                Preview();
                if (!UnityEngine.Object.FindAnyObjectByType<GuandaoAtmosphereDemo>())
                    throw new InvalidOperationException("Preview scene creation was cancelled.");
                sceneSaved = EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), BuildScene);
                if (!sceneSaved) throw new InvalidOperationException("Could not save the temporary atmospheric preview.");

                PlayerSettings.productName = "Guandao Atmosphere";
                PlayerSettings.companyName = "XingzheDemo";
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.xingzhedemo.guandaoatmosphere");
                PlayerSettings.defaultScreenWidth = 1280;
                PlayerSettings.defaultScreenHeight = 720;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.enableFrameTimingStats = true;

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { BuildScene },
                    locationPathName = destination,
                    target = BuildTarget.StandaloneOSX,
                    options = BuildOptions.None
                });
                Debug.Log($"GUANDAO BUILD {report.summary.result}; errors={report.summary.totalErrors}; size={report.summary.totalSize}");
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("Guandao Atmosphere native player build failed.");
            }
            finally
            {
                PlayerSettings.productName = name;
                PlayerSettings.companyName = company;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, identifier);
                PlayerSettings.defaultScreenWidth = width;
                PlayerSettings.defaultScreenHeight = height;
                PlayerSettings.fullScreenMode = mode;
                PlayerSettings.enableFrameTimingStats = timings;
                if (sceneSaved)
                {
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    AssetDatabase.DeleteAsset(BuildScene);
                }
            }
        }
    }
}

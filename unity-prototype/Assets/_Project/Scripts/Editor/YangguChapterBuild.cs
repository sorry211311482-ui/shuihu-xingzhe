#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

namespace Xingzhe.Editor
{
    public sealed partial class JingyanggangSceneBuilder
    {
        const string ChapterScene = "Assets/_Project/Scenes/YangguChapterLink.unity";

        public static void PrepareChapterLink()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                throw new InvalidOperationException("请先保存当前场景并退出 Play Mode");
            Directory.CreateDirectory(Path.GetDirectoryName(ChapterScene));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new JingyanggangSceneBuilder().Assemble();
            if (!EditorSceneManager.SaveScene(scene, ChapterScene))
                throw new InvalidOperationException("无法保存跨章入口场景");
        }

        public static void BuildChapterLinkMac()
        {
            var args = System.Environment.GetCommandLineArgs();
            var option = Array.IndexOf(args, "-yanggu-mac-output");
            if (option < 0 || option + 1 >= args.Length || !Path.IsPathRooted(args[option + 1]))
                throw new ArgumentException("请指定 -yanggu-mac-output 和新 .app 的绝对路径");
            var output = args[option + 1];
            if (Directory.Exists(output) || File.Exists(output))
                throw new IOException("Mac 包目标已存在");

            PrepareChapterLink();
            var target = NamedBuildTarget.Standalone;
            var previous = (PlayerSettings.companyName, PlayerSettings.productName,
                PlayerSettings.GetApplicationIdentifier(target), PlayerSettings.fullScreenMode,
                PlayerSettings.defaultScreenWidth, PlayerSettings.defaultScreenHeight, PlayerSettings.resizableWindow);
            try
            {
                PlayerSettings.companyName = "XingzheSandbox";
                PlayerSettings.productName = "Yanggu Chapter Link";
                PlayerSettings.SetApplicationIdentifier(target, "com.xingzhesandbox.yanggu.chapterlink");
                PlayerSettings.fullScreenMode = UnityEngine.FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 1280;
                PlayerSettings.defaultScreenHeight = 720;
                PlayerSettings.resizableWindow = true;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ChapterScene }, locationPathName = output,
                    target = BuildTarget.StandaloneOSX, options = BuildOptions.None
                });
                UnityEngine.Debug.Log($"Yanggu Chapter Link macOS {report.summary.result} · {report.summary.totalSize} bytes");
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("跨章 Mac 构建失败");
            }
            finally
            {
                (PlayerSettings.companyName, PlayerSettings.productName, _, PlayerSettings.fullScreenMode,
                    PlayerSettings.defaultScreenWidth, PlayerSettings.defaultScreenHeight, PlayerSettings.resizableWindow) = previous;
                PlayerSettings.SetApplicationIdentifier(target, previous.Item3);
            }
        }
    }
}
#endif

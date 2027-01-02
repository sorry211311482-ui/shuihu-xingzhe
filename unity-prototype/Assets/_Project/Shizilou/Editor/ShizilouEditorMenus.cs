using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Xingzhe.Shizilou.Editor
{
    /// <summary>
    /// Editor menu builders for Chapter 2 Shizilou ("狮子楼 · 血债还"):
    /// 1. Xingzhe/Preview Shizilou Duel — unsaved preview_default standalone playtest scene.
    /// 2. Xingzhe/Build Shizilou Greybox Scene — standard adaptive mainline/preview two-story greybox scene.
    /// </summary>
    public static class ShizilouEditorMenus
    {
        public const string PreviewMenuPath = "Xingzhe/Preview Shizilou Duel";
        public const string BuildGreyboxMenuPath = "Xingzhe/Build Shizilou Greybox Scene";

        [MenuItem(PreviewMenuPath, priority = 220)]
        public static void OpenPreviewDuelScene()
        {
            CreateShizilouScene(
                mode: ShizilouLaunchMode.PreviewDefault,
                rootObjectName: "狮子楼 · 血债还（独立试玩预览 preview_default）",
                promptToSaveModified: !Application.isBatchMode);
        }

        [MenuItem(PreviewMenuPath, true)]
        private static bool CanOpenPreviewDuelScene() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(BuildGreyboxMenuPath, priority = 221)]
        public static void BuildStandardGreyboxScene()
        {
            CreateShizilouScene(
                mode: ShizilouLaunchMode.Adaptive,
                rootObjectName: "狮子楼 · 血债还（双层立体场景）",
                promptToSaveModified: !Application.isBatchMode);
        }

        [MenuItem(BuildGreyboxMenuPath, true)]
        private static bool CanBuildStandardGreyboxScene() => !EditorApplication.isPlayingOrWillChangePlaymode;

        public static ShizilouDuelController CreateShizilouScene(
            ShizilouLaunchMode mode,
            string rootObjectName = "狮子楼 · 血债还",
            bool promptToSaveModified = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return null;

            if (promptToSaveModified && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return null;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject(rootObjectName);
            var controller = root.AddComponent<ShizilouDuelController>();
            controller.ConfigureAndBuildGreyboxForScene(mode, cakeDeliveredInPreview: true);

            if (!Application.isBatchMode)
            {
                Selection.activeGameObject = root;
                EditorSceneManager.MarkSceneDirty(scene);
            }

            return controller;
        }
    }
}

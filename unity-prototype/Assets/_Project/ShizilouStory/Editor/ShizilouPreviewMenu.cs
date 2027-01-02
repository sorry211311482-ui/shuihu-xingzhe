using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Xingzhe.ShizilouStory.Editor
{
    [InitializeOnLoad]
    public static class ShizilouPreviewMenu
    {
        public const string MenuPath = "Xingzhe/狮子楼 · 血债还/启动独立预览";
        const string RestoreKey = "Xingzhe.ShizilouStory.Preview.SceneSetup";

        [Serializable]
        sealed class PriorScene
        {
            public string path;
            public bool active;
            public bool loaded;
        }

        [Serializable]
        sealed class PriorSetup
        {
            public PriorScene[] scenes;
        }

        static ShizilouPreviewMenu() => EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                ReportBlocked("当前在编辑预制件。请回到普通场景再启动狮子楼独立预览。");
                return;
            }

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (!SceneManager.GetSceneAt(i).isDirty) continue;
                ReportBlocked("当前场景有未保存的修改。请先保存或在干净场景启动独立预览。");
                return;
            }

            if (EditorSceneManager.playModeStartScene != null)
            {
                ReportBlocked("当前编辑器指定了 Play Mode Start Scene。请在未指定该项的环境启动独立预览。");
                return;
            }

            var prior = new PriorSetup
            {
                scenes = EditorSceneManager.GetSceneManagerSetup()
                    .Where(item => !string.IsNullOrEmpty(item.path))
                    .Select(item => new PriorScene { path = item.path, active = item.isActive, loaded = item.isLoaded })
                    .ToArray()
            };

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetString(RestoreKey, JsonUtility.ToJson(prior));
            EditorApplication.EnterPlaymode();
        }

        [MenuItem(MenuPath, true)]
        static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;

        static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            var savedSetup = SessionState.GetString(RestoreKey, string.Empty);
            if (savedSetup.Length == 0) return;

            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                var root = new GameObject("狮子楼 · 血债还 · 独立预览");
                var preview = root.AddComponent<ShizilouPreview>();
                var assets = new ShizilouOptionalAssets
                {
                    StreetModel = AssetDatabase.LoadAssetAtPath<GameObject>(ShizilouPreview.StreetAssetPath),
                    WuSongModel = AssetDatabase.LoadAssetAtPath<GameObject>(ShizilouPreview.WuSongAssetPath),
                    ShortDaoModel = AssetDatabase.LoadAssetAtPath<GameObject>(ShizilouPreview.ShortDaoAssetPath),
                    BracerModel = AssetDatabase.LoadAssetAtPath<GameObject>(ShizilouPreview.BracerAssetPath),
                    BowlModel = AssetDatabase.LoadAssetAtPath<GameObject>(ShizilouPreview.BowlAssetPath)
                };
                preview.InitializePreview(cakeDelivered: true, optionalAssets: assets);
                if (!Application.isBatchMode)
                    EditorApplication.ExecuteMenuItem("Window/General/Game");
            }

            if (change != PlayModeStateChange.EnteredEditMode) return;

            SessionState.EraseString(RestoreKey);
            var previous = JsonUtility.FromJson<PriorSetup>(savedSetup);
            EditorApplication.delayCall += () => Restore(previous);
        }

        static void Restore(PriorSetup setup)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scenes = setup.scenes
                .Select(item => new SceneSetup { path = item.path, isActive = item.active, isLoaded = item.loaded })
                .ToArray();
            if (scenes.Length == 0)
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            else
                EditorSceneManager.RestoreSceneManagerSetup(scenes);
        }

        static void ReportBlocked(string message)
        {
            if (Application.isBatchMode) Debug.LogWarning($"[ShizilouStory] {message}");
            else EditorUtility.DisplayDialog("狮子楼 · 血债还", message, "知道了");
        }
    }
}

using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Xingzhe.ZishiCase.Editor
{
    [InitializeOnLoad]
    public static class CasePreviewMenu
    {
        public const string MenuPath = "Xingzhe/紫石街疑案/启动独立预览";
        const string RestoreKey = "Xingzhe.ZishiCase.Preview.SceneSetup";

        [Serializable]
        sealed class PriorScene
        {
            public string path;
            public bool active;
            public bool loaded;
        }

        [Serializable] sealed class PriorSetup { public PriorScene[] scenes; }

        static CasePreviewMenu() => EditorApplication.playModeStateChanged += OnPlayState;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                ReportBlocked("当前在编辑预制件。请回到普通场景启动独立预览。");
                return;
            }
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                if (!SceneManager.GetSceneAt(i).isDirty) continue;
                ReportBlocked("当前场景有未保存的修改。请在干净的场景或临时副本启动独立预览。");
                return;
            }
            if (EditorSceneManager.playModeStartScene != null)
            {
                ReportBlocked("此编辑器指定了 Play Mode Start Scene。请在无该指定的临时副本启动独立预览。");
                return;
            }
            var prior = new PriorSetup
            {
                scenes = EditorSceneManager.GetSceneManagerSetup().Where(item => !string.IsNullOrEmpty(item.path)).Select(item =>
                    new PriorScene { path = item.path, active = item.isActive, loaded = item.isLoaded }).ToArray()
            };
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetString(RestoreKey, JsonUtility.ToJson(prior));
            EditorApplication.EnterPlaymode();
        }

        [MenuItem(MenuPath, true)]
        static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;

        static void OnPlayState(PlayModeStateChange change)
        {
            var savedSetup = SessionState.GetString(RestoreKey, string.Empty);
            if (savedSetup.Length == 0) return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                var root = new GameObject("紫石街疑案 · 独立预览");
                var preview = root.AddComponent<CasePreview>();
                preview.Initialize(CaseSave.EditorProjectFile,
                    AssetDatabase.LoadAssetAtPath<GameObject>(CasePreview.StreetAsset),
                    AssetDatabase.LoadAssetAtPath<GameObject>(CasePreview.BowlAsset));
                if (!Application.isBatchMode) EditorApplication.ExecuteMenuItem("Window/General/Game");
            }
            if (change != PlayModeStateChange.EnteredEditMode) return;
            SessionState.EraseString(RestoreKey);
            var previous = JsonUtility.FromJson<PriorSetup>(savedSetup);
            EditorApplication.delayCall += () => Restore(previous);
        }

        static void Restore(PriorSetup setup)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scenes = setup.scenes.Select(item => new SceneSetup { path = item.path, isActive = item.active, isLoaded = item.loaded }).ToArray();
            if (scenes.Length == 0) EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            else EditorSceneManager.RestoreSceneManagerSetup(scenes);
        }

        static void ReportBlocked(string message)
        {
            if (Application.isBatchMode) Debug.LogWarning($"[ZishiCase] {message}");
            else EditorUtility.DisplayDialog("紫石街疑案", message, "知道了");
        }
    }
}

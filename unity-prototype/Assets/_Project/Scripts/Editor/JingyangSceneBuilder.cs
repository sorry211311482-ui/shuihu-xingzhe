#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Xingzhe.Arena;

namespace Xingzhe.Editor
{
    public static class JingyangSceneBuilder
    {
        [MenuItem("Xingzhe/Build Jingyang Greybox Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("景阳冈").AddComponent<JingyangDriver>();
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}
#endif

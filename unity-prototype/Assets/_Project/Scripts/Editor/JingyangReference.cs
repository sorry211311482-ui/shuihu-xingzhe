#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Xingzhe.Editor
{
    // Keep the art team's metre-scale survey separate from the shorter combat layout.
    public static class JingyangReference
    {
        const string Root = "Assets/_Project/Models/Jingyang/";

        [MenuItem("Xingzhe/Inspect Jingyang FBX Layout")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var terrain = AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Jingyang.fbx");
            var scale = AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Scale.fbx");
            if (terrain == null || scale == null)
            {
                Debug.LogWarning("请先检查景阳冈地景和比例参照 FBX 导入状态。");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            PrefabUtility.InstantiatePrefab(terrain);
            PrefabUtility.InstantiatePrefab(scale);
            var sun = new GameObject("夕照").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(42,-35,0);
            var camera = new GameObject("全景").AddComponent<Camera>();
            camera.transform.position = new Vector3(0,66,-24);
            camera.transform.LookAt(new Vector3(0,2,36));
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}
#endif

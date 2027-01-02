using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HighwayJarQaScene
{
    public static void Build()
    {
        Xingzhe.Editor.JingyanggangSceneBuilder.PreviewHighway();
        const string path = "Assets/HighwayJarQa.unity";
        if (!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path))
            throw new System.InvalidOperationException("Could not save the preview scene in the QA copy.");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
        Debug.Log("JAR QA: saved the production Preview Highway Ambush scene in the independent copy.");
    }
}

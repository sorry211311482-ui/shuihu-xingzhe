using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Xingzhe.GuandaoAtmosphere.Demo;

public static class JarAtmosphereQaScene
{
    public static void Prepare()
    {
        GuandaoAtmosphereMenu.Preview();

        var preview = UnityEngine.Object.FindAnyObjectByType<GuandaoAtmosphereDemo>();
        if (!preview || !preview.atmosphere ||
            !preview.driver.Route || preview.driver.Route.KnockbackJars.Length != 14 ||
            preview.driver.Route.Breakables.Length != 4)
            throw new InvalidOperationException("Preview did not include the original atmosphere and Highway jar setup.");

        const string scenePath = "Assets/JarAtmosphereQa/SongfengJarQa.unity";
        if (!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scenePath))
            throw new InvalidOperationException("Could not save the QA-only scene.");

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
        Debug.Log($"JAR ATMOSPHERE SCENE {scenePath} decorative={preview.driver.Route.KnockbackJars.Length} original={preview.driver.Route.Breakables.Length}");
    }
}

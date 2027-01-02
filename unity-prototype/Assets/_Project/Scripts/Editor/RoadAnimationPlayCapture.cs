using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using Xingzhe.Arena;
using Xingzhe.Editor;

[InitializeOnLoad]
public static class RoadAnimationPlayCapture
{
    const string Key = "RoadAnimationPlayCapture.Output";
    static RoadAnimationPlayCapture()
    {
        EditorApplication.playModeStateChanged += OnPlay;
    }

    public static void Begin() => Start("play");
    public static void BeginHighRate() => Start("play-120");

    static void Start(string folder)
    {
        string output = Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName, folder);
        Directory.CreateDirectory(output);
        SessionState.SetString(Key, output);
        JingyanggangSceneBuilder.PreviewHighway();
        EditorApplication.EnterPlaymode();
    }

    static void OnPlay(PlayModeStateChange change)
    {
        string output = SessionState.GetString(Key, "");
        if (change != PlayModeStateChange.EnteredPlayMode || output.Length == 0) return;
        SessionState.EraseString(Key);
        var capture = new GameObject("Road animation verification").AddComponent<RoadAnimationCapture>();
        capture.Output = output;
        capture.HighRate = output.EndsWith("play-120");
        EditorApplication.update += Done;

        void Done()
        {
            string verdict = Path.Combine(output, "exit-code.txt");
            if (!File.Exists(verdict)) return;
            EditorApplication.update -= Done;
            int code = int.Parse(File.ReadAllText(verdict), CultureInfo.InvariantCulture);
            EditorApplication.Exit(code);
        }
    }
}

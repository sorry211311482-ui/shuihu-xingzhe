using System.IO;
using UnityEditor;
using UnityEngine;
using Xingzhe.GuandaoAtmosphere.Demo;

[InitializeOnLoad]
public static class AtmosphereAnimationProbeEditor
{
    const string Key="GuandaoAnimationProbe.Output";
    static AtmosphereAnimationProbeEditor()
    {
        EditorApplication.playModeStateChanged += OnMode;
    }

    public static void Start()
    {
        string[] args=System.Environment.GetCommandLineArgs();
        int flag=System.Array.IndexOf(args, "-animationProbeOutput");
        if(flag<0 || flag+1>=args.Length) throw new System.ArgumentException("Supply -animationProbeOutput.");
        string output=args[flag+1];
        Directory.CreateDirectory(output);
        GuandaoAtmosphereMenu.Preview();
        SessionState.SetString(Key,output);
        EditorApplication.EnterPlaymode();
    }

    static void OnMode(PlayModeStateChange mode)
    {
        string path=SessionState.GetString(Key,"");
        if(mode!=PlayModeStateChange.EnteredPlayMode || path.Length==0) return;
        SessionState.EraseString(Key);
        var probe=new GameObject("Atmosphere animation verification").AddComponent<AtmosphereAnimationProbe>();
        probe.Output=path;
        EditorApplication.update+=FinishWhenReady;

        void FinishWhenReady()
        {
            string result=Path.Combine(path,"exit-code.txt");
            if(!File.Exists(result)) return;
            EditorApplication.update-=FinishWhenReady;
            if(int.TryParse(File.ReadAllText(result),out int code)) EditorApplication.Exit(code);
            else EditorApplication.Exit(3);
        }
    }
}

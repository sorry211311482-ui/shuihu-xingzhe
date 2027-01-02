#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Xingzhe.Arena;
namespace Xingzhe.Editor {
 [InitializeOnLoad]
 public static class RoadPlayCheck {
    const string Flag="RoadPractice.Batch";
    static RoadPlayCheck(){if(Application.isBatchMode && SessionState.GetBool(Flag,false))EditorApplication.update+=Probe;}
    public static void Run(){
        if(!Application.isBatchMode)return;
        JingyanggangSceneBuilder.BuildPractice();
        SessionState.SetBool(Flag,true);
        EditorApplication.update+=Probe;
        EditorApplication.delayCall+=()=>EditorApplication.isPlaying=true;
    }
    static void Probe(){
        if(!EditorApplication.isPlaying||Time.frameCount<5||!SessionState.GetBool(Flag,false))return;
        SessionState.SetBool(Flag,false);
        var lab=Object.FindFirstObjectByType<RoadPractice>();
        if(!lab){EditorApplication.Exit(2);return;}
        for(int i=0;i<85;i++)lab.Step(i==0||i==11||i==28,false,false,false);
        Debug.Log("Practice Play hits="+lab.drill.Hits+" damage="+lab.drill.Damage);
        if(lab.drill.Hits!=3||lab.drill.Damage!=66){EditorApplication.Exit(3);return;}
        foreach(var m in new[]{RoadMove.Dodge,RoadMove.Block,RoadMove.Hurt,RoadMove.Counter}){
            lab.drill=new RoadDrill();
            for(int i=0;i<=24;i++)lab.Step(false,m==RoadMove.Dodge&&i==18,m==RoadMove.Block||(m==RoadMove.Counter&&i>=19),i==0);
            Debug.Log("Practice Play defense="+lab.drill.Move);
            if(m!=lab.drill.Move){EditorApplication.Exit(4);return;}
        }
        EditorApplication.Exit(0);
    }
 }
}
#endif

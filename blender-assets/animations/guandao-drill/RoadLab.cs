#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Xingzhe.Arena;
using System.IO;
using System.Collections.Generic;
namespace Xingzhe.Editor {
 public sealed partial class JingyanggangSceneBuilder {
    [MenuItem("Xingzhe/Road Combat Practice")]
    public static void Practice(){
        if(EditorApplication.isPlayingOrWillChangePlaymode||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        BuildPractice(); EditorApplication.isPlaying=true;
    }
    public static RoadPractice BuildPractice(){
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var builder=new JingyanggangSceneBuilder();builder.Assemble();
        var d=builder.townDriver;d.enabled=false;
        d.Hero.GetComponent<WuSongStride>().enabled=false;
        foreach(var tr in new[]{d.Staff,d.DaoModel,d.BracerModel,d.Brother,d.Silver})if(tr)tr.gameObject.SetActive(false);
        var lab=d.gameObject.AddComponent<RoadPractice>();
        lab.hero=d.Hero;lab.rival=Object.Instantiate(d.Hero);
        lab.rival.name="陪练";
        foreach(var r in lab.rival.GetComponentsInChildren<SkinnedMeshRenderer>()){
            var ms=r.sharedMaterials;
            for(int i=0;i<ms.Length;i++)if(ms[i] && (ms[i].name.Contains("Linen")||ms[i].name.Contains("Sash"))){
                ms[i]=new Material(ms[i]);ms[i].color=new Color(.38f,.19f,.14f);
            }
            r.sharedMaterials=ms;
        }
        var fill=new GameObject("补光").AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=.58f;fill.transform.rotation=Quaternion.Euler(35,22,0);
        lab.lens=d.View.GetComponent<Camera>();
        return lab;
    }
    public static void RoadCapture(){
        var lab=BuildPractice();lab.Init();
        var skins=new Dictionary<SkinnedMeshRenderer,Mesh>();
        foreach(var root in new[]{lab.hero,lab.rival})
        foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>()){
            var proxy=new GameObject("Pose");proxy.transform.SetParent(skin.transform,false);
            var mesh=new Mesh();mesh.MarkDynamic();
            proxy.AddComponent<MeshFilter>().sharedMesh=mesh;
            proxy.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
            skins.Add(skin,mesh);skin.enabled=false;
        }
        var rt=new RenderTexture(1280,720,24);var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
        lab.lens.targetTexture=rt;Directory.CreateDirectory("../frames");
        using(var log=new StreamWriter("../pose.csv")){
            log.WriteLine("tick,move,frame,hits,enemy,stun");
            for(int i=0;i<540;i++){
                lab.Step(i==30||i==43||i==59||i==430||i==444||i==460,i==139,
                    (i>=198&&i<241)||(i>=383&&i<402),i==120||i==201||i==280||i==365);
                var s=lab.drill;
                log.WriteLine($"{i},{s.Move},{s.Frame},{s.Hits},{s.Enemy},{s.Stun}");
                if(i%2!=0)continue;
                foreach(var pair in skins){pair.Key.BakeMesh(pair.Value,true);pair.Value.RecalculateBounds();}
                lab.lens.Render();RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();
                File.WriteAllBytes("../frames/"+(i/2).ToString("D4")+".jpg",tex.EncodeToJPG(94));
            }
        }
        RenderTexture.active=null;lab.lens.targetTexture=null;rt.Release();
    }
 }
}
#endif

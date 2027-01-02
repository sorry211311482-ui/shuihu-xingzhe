#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using Xingzhe.Arena;
namespace Xingzhe.Editor {
public class CarryRender : EditorWindow {
    static JingyanggangDriver d;
    static Camera cam;
    static YokePass pass;
    static WuSongStride walk;
    static Vector3 last;
    static void Setup(){
        JingyanggangSceneBuilder.PreviewStreet();
        d=Object.FindFirstObjectByType<JingyanggangDriver>();
        cam=d.View.GetComponent<Camera>();
        cam.aspect=2.4f; cam.nearClipPlane=.04f;
        foreach(var obj in new[]{d.Staff,d.BracerModel,d.DaoModel,d.Silver})if(obj)obj.gameObject.SetActive(false);
        last=d.Hero.position=new Vector3(100,0,57);
        d.Brother.position=new Vector3(101.55f,0,58);
        walk=d.Hero.GetComponent<WuSongStride>();
        walk.SendMessage("Awake");
        pass=new YokePass(d);walk.load=d.Yoke;walk.transfer=pass;
        skins.Clear();
        foreach(var root in new[]{d.Hero,d.Brother})
        foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>()){
            var proxy=new GameObject("Pose");
            proxy.transform.SetParent(skin.transform,false);
            var m=new Mesh(); m.MarkDynamic();
            proxy.AddComponent<MeshFilter>().sharedMesh=m;
            proxy.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
            skins.Add(skin,m);skin.enabled=false;
        }
        Debug.Log("skins "+skins.Count);
    }
    static Dictionary<SkinnedMeshRenderer,Mesh> skins=new Dictionary<SkinnedMeshRenderer,Mesh>();
    static void Frame(float sec){
        pass.Sample(sec);
        if(d.Brother.GetComponent<BakerPose>().enabled)throw new System.Exception("pose conflict");
        if(d.Yoke.parent!=(sec<4?d.Brother:d.Hero))throw new System.Exception("handoff");
        walk.Pose((d.Hero.position-last).magnitude,1f/24,false);
        walk.Grip();last=d.Hero.position;
        foreach(var pair in skins){pair.Key.BakeMesh(pair.Value,true);pair.Value.RecalculateBounds();}
    }
    public static void Capture(){
        Setup();
        bool all=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-allFrames")>=0;
        var rt=new RenderTexture(1440,600,24);
        var tex=new Texture2D(1440,600,TextureFormat.RGB24,false);
        cam.targetTexture=rt;
        Directory.CreateDirectory("../Baker/frames");
        for(int i=0;i<480;i++){
            if(!all && !new List<int>{0,48,90,110,153,236,330,399,478}.Contains(i))continue;
            Frame(i/24f);if(i==0)cam.Render();
            cam.Render(); RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,1440,600),0,0);tex.Apply();
            File.WriteAllBytes("../Baker/frames/"+i.ToString("D4")+".jpg",tex.EncodeToJPG(95));
        }
        pass.Release();
        var baker=d.Brother.GetComponent<BakerPose>();
        foreach(float time in new[]{0f,3.95f,4f,10f,17f,20f}){
            if(!baker.enabled)throw new System.Exception("resume");
            var trial=new YokePass(d);trial.Sample(time);trial.Sample(20);trial.Release();
            if(!baker.enabled)throw new System.Exception("resume after skip");
        }
        Debug.Log("BakerPose restored after playback and 6 simulated exits");
        RenderTexture.active=null;cam.targetTexture=null;rt.Release();
    }
}
}
#endif

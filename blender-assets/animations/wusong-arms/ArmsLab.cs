#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Xingzhe.Arena;
using System.Collections.Generic;
using System.IO;
namespace Xingzhe.Editor {
 public static class ArmsLab {
 public static void Capture(){
    JingyanggangSceneBuilder.PreviewHighway();
    var d=Object.FindFirstObjectByType<JingyanggangDriver>();
    var root=d.Hero;var road=d.Route;road.gameObject.SetActive(true);
    foreach(var obj in new[]{d.Staff,d.DaoModel,d.BracerModel,road.Men[0],road.Men[1],road.Men[2]})if(obj)obj.gameObject.SetActive(false);
    foreach(var t in road.Weapons)t.gameObject.SetActive(false);
    var cam=d.View.GetComponent<Camera>();cam.fieldOfView=37;
    root.position=new Vector3(260,0,17);root.rotation=Quaternion.Euler(0,125,0);
    cam.transform.position=root.position+new Vector3(.7f,1.4f,-4.8f);cam.transform.LookAt(root.position+new Vector3(.26f,1.29f,0));
    var fill=new GameObject("柔光").AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=.62f;fill.transform.rotation=Quaternion.Euler(32,15,0);
    var rig=new ArmsPose(root);
    var skins=new Dictionary<SkinnedMeshRenderer,Mesh>();
    foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>()){
        var proxy=new GameObject("Pose");proxy.transform.SetParent(skin.transform,false);
        var mesh=new Mesh();mesh.MarkDynamic();
        proxy.AddComponent<MeshFilter>().sharedMesh=mesh;
        proxy.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
        skins.Add(skin,mesh);skin.enabled=false;
    }
    var rt=new RenderTexture(1280,720,24);var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
    cam.targetTexture=rt;Directory.CreateDirectory("../poses");
    bool full=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-full")>=0;
    int n=0;
    for(int id=0;id<8;id++){
        var c=ArmsPose.Get(id);
        var tool=id<4?road.Sabre:road.Drops[1];
        road.Sabre.gameObject.SetActive(id<4);road.Drops[1].gameObject.SetActive(id>=4);
        for(int f=0;f<c.frames.Length;f++,n++){
            if(!full&&f!=0&&f!=c.hit&&f!=c.hit/2&&f!=c.end+3)continue;
            rig.Play(id,f,tool);
            foreach(var pair in skins){pair.Key.BakeMesh(pair.Value,true);pair.Value.RecalculateBounds();}
            cam.Render();RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();
            File.WriteAllBytes("../poses/"+n.ToString("D4")+".jpg",tex.EncodeToJPG(94));
        }
    }
    RenderTexture.active=null;cam.targetTexture=null;rt.Release();
 }
 }
}
#endif

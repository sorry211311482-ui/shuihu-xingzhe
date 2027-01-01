#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using System.Collections.Generic;
namespace Xingzhe.Editor {
 public sealed partial class JingyanggangSceneBuilder {
  const string RoadPath="Assets/_Project/Models/Guandao/";
  public static Transform RoadPiece(Transform root,string id,float x,float y,float z,float yaw=0){
   var o=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RoadPath+id+".fbx"),root,false).transform;
   o.name=id;o.localPosition=new Vector3(x,y,z);o.localRotation=Quaternion.Euler(0,yaw,0);
   return o;
  }
  static void Ink(Transform root,string text,Vector3 at,float yaw,float size,Color tone){
   var fare=root.Find("Fare");if(fare)fare.gameObject.SetActive(false);
   var m=new GameObject("题字").AddComponent<TextMesh>();m.transform.SetParent(root,false);
   m.transform.localPosition=at;m.transform.localRotation=Quaternion.Euler(0,yaw,0);
   m.font=Font.CreateDynamicFontFromOSFont(new[]{"PingFang SC","Heiti SC","Arial Unicode MS"},64);
   m.GetComponent<Renderer>().sharedMaterial=m.font.material;
   m.fontSize=64;m.characterSize=size/6.4f;m.text=text;m.color=tone;m.anchor=TextAnchor.MiddleCenter;m.alignment=TextAlignment.Center;m.lineSpacing=.87f;
  }
  public static Transform RoadScenery(Transform root){
   var land=new GameObject("官道 · 松风驿").transform;land.SetParent(root,false);
   var forest=RoadPiece(land,"Forest",0,0,0);
   var trail=forest.GetComponentsInChildren<Renderer>().First(r=>r.name.StartsWith("Trail"));
   if(land.InverseTransformPoint(trail.bounds.center).z<0)forest.localRotation=Quaternion.Euler(0,180,0);
   var road=new GameObject("辙").transform;road.SetParent(land,false);
   var mesh=new Mesh();
   mesh.vertices=new[]{new Vector3(-20,0,-10),new Vector3(-20,0,94),new Vector3(20,0,94),new Vector3(20,0,-10)};
   mesh.uv=new[]{new Vector2(-.75f,0),new Vector2(-.75f,3.25f),new Vector2(1.75f,3.25f),new Vector2(1.75f,0)};
   mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();mesh.RecalculateTangents();
   road.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
   var ground=new Material(trail.sharedMaterial){color=Color.white,mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(RoadPath+"Ruts.jpg")};
   ground.SetFloat("_Glossiness",.06f);
   ground.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Models/Yanggu/GneissNormal.png"));
   ground.EnableKeyword("_NORMALMAP");ground.SetTextureScale("_BumpMap",new Vector2(10,26));
   road.gameObject.AddComponent<MeshRenderer>().sharedMaterial=ground;
   var post=RoadPiece(land,"Post",-8.54f,0,38,90);
   Ink(post,"松  風  驛",new Vector3(0,2.89f,2.055f),180,.367f,new Color(1,.81f,.48f));
   RoadPiece(land,"Ledger",-5.39f,0,36.7f,90);
   RoadPiece(land,"Cart",5.72f,0,14,178);
   var sign=RoadPiece(land,"Toll",5.21f,1.54f,10, 19);
   foreach(int side in new[]{-1,1}){
    foreach(float z in new[]{17,26,50,63,75})RoadPiece(land,"Fence",side*6.62f,0,z,side*78);
    for(int j=0;j<4;j++){
     RoadPiece(land,"Crate",side*5.76f,j==3?.712f:0,54+j%3*.84f,side*(j*7+4));
     RoadPiece(land,"Jar",side*5.35f,0,56.8f+j*.57f);
    }
    for(int j=0;j<3;j++)RoadPiece(land,"Jar",side*5.57f,0,18+j*.62f);
   }
   var cache=new Dictionary<Material,Material>();
   foreach(var r in land.GetComponentsInChildren<MeshRenderer>()){
    if(r.transform==road || r.GetComponent<TextMesh>())continue;
    var slots=r.sharedMaterials;
    for(int i=0;i<slots.Length;i++){
     var src=slots[i];if(!src)continue;
     if(!cache.TryGetValue(src,out var mat)){
      mat=new Material(src);mat.SetFloat("_Glossiness",.075f);
      mat.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Models/Yanggu/Gneiss.png");
      mat.color=mat.color*1.46f;cache.Add(src,mat);
     }
     slots[i]=mat;
    }
    r.sharedMaterials=slots;
   }
   return land;
  }
  public static Transform RoadFighter(Transform root,int kind){
   var o=RoadPiece(root,"Raider",0,.023f,.12f);o.localScale=kind==2?new Vector3(1.15f,1.075f,1.15f):Vector3.one;
   Dress(o);
   foreach(var r in o.GetComponentsInChildren<Renderer>()){
    if(r.name.StartsWith("Hat"))r.enabled=kind==1;
    if(r.name.StartsWith("Mask"))r.enabled=kind!=2;
    if(r.name.StartsWith("Mantle"))r.enabled=kind==2;
    foreach(var m in r.sharedMaterials){
     if(m.name.Contains("Linen"))m.color=kind==0?new Color(.64f,.255f,.15f):kind==1?new Color(.28f,.37f,.34f):new Color(.27f,.245f,.26f);
     if(m.name.Contains("Sash"))m.color=new Color(.44f,.26f,.14f);
    }
   }
   return o;
  }
 }
}
#endif

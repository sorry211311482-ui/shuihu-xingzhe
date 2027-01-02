using UnityEngine;
using UnityEditor;
using Xingzhe.Arena;
using System.Linq;
public static class ProfileGait{
 public static void Run(){
 Xingzhe.Editor.JingyanggangSceneBuilder.PreviewStreet();
 var g=Object.FindFirstObjectByType<WuSongStride>();
 g.SendMessage("Awake");var root=g.transform;
 var c=Camera.main;c.fieldOfView=52;
 var shoes=root.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>r.name.Contains("Stacked sole")).ToArray();
 var m=new Mesh();
 for(int n=0;n<60;n++){
 float dist=(n<30?2.15f:5.35f)/30;
 root.position=new Vector3(100,0,50+n*.01f);g.Pose(dist,1f/30,false);
 c.transform.position=root.position+new Vector3(2.39f,1.06f,.04f);
 c.transform.LookAt(root.position+Vector3.up*.965f);
 var rt=RenderTexture.GetTemporary(512,512,24);c.targetTexture=rt;c.Render();RenderTexture.active=rt;
 var tex=new Texture2D(512,512,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,512,512),0,0);tex.Apply();
 System.IO.File.WriteAllBytes("../side/f"+n+".jpg",tex.EncodeToJPG(90));Object.DestroyImmediate(tex);RenderTexture.active=null;c.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
 foreach(var r in shoes){r.BakeMesh(m,true);Debug.Log("SHOE "+n+" "+r.name+" "+m.vertices.Min(p=>r.transform.TransformPoint(p).y));}
 }
 }
}

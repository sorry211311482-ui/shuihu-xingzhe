using UnityEngine;
using UnityEditor;
using Xingzhe.Arena;
public class StreetCheck {
 public static void Run(){
 Xingzhe.Editor.JingyanggangSceneBuilder.PreviewStreet();
 var d=Object.FindFirstObjectByType<JingyanggangDriver>();
 void Invoke(object obj,string key) => obj.GetType().GetMethod(key,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(obj,null);
 Invoke(d,"Start");
 var c=d.View.GetComponent<Camera>();
 foreach(var id in new[]{"Street","WuSong"}){
 var o=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Yanggu/"+id+".fbx");
 if(!o)continue;
 var tmp=Object.Instantiate(o);
 foreach(var r in tmp.GetComponentsInChildren<Renderer>())Debug.Log("MODEL "+r.name+" "+r.bounds+" "+r.sharedMaterial.name+" "+r.sharedMaterial.mainTexture);
 foreach(var t in tmp.GetComponentsInChildren<Transform>())if(t.name.Contains("Left")||t.name.Contains("Hips"))Debug.Log("JOINT "+t.name+" "+t.position+" "+t.rotation);
 Object.DestroyImmediate(tmp);
 }
 foreach(int z in new[]{0,48,55,68,56,57}){
 d.Hero.position=new Vector3(100,0,z);Invoke(d,"Follow");var g=d.Hero.GetComponent<WuSongStride>();Invoke(g,"Awake");g.Pose(0,1,false);if(z>=56 && z<58) for(int i=0;i<11;i++)g.Pose((z==56?2.15f:5.35f)/60,1f/60,false);
 var rt=RenderTexture.GetTemporary(1280,720,24);c.targetTexture=rt;c.Render();RenderTexture.active=rt;
 var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();
 System.IO.File.WriteAllBytes("../testframes/street"+z+".jpg",tex.EncodeToJPG(94));RenderTexture.active=null;c.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
 }
 if(!d.Hero.GetComponentInChildren<Xingzhe.Arena.JingyanggangDriver>() && !GameObject.Find("紫石街"))throw new System.Exception("Street missing");
 }
}

using UnityEngine;
using UnityEditor;
using System.Reflection;
using Xingzhe.Arena;
using Xingzhe.Progression;
[InitializeOnLoad]
public static class SmashPlay{
 static SmashPlay(){EditorApplication.update+=Step;}
 public static void Run(){
 Xingzhe.Editor.JingyanggangSceneBuilder.PreviewHighway();
 SessionState.SetBool("test.road",true); EditorApplication.isPlaying=true;
 }
 static int n,pause,done;static bool equipped,cart,ledger,rope;
 static void Step(){
 if(!SessionState.GetBool("test.road",false)||!EditorApplication.isPlaying||Time.frameCount<8)return;
 try{
 Time.captureFramerate=24;
 var d=Object.FindFirstObjectByType<JingyanggangDriver>();
 var flags=BindingFlags.Instance|BindingFlags.NonPublic;
 object Get(string key)=>d.GetType().GetField(key,flags).GetValue(d);
 void Set(string key,object val)=>d.GetType().GetField(key,flags).SetValue(d,val);
 void Call(string key,params object[] args)=>d.GetType().GetMethod(key,flags).Invoke(d,args);
 var h=(Highway)Get("highway");
 var j=h.Journey;
 d.enabled=false;
 int k=n/116,t=n%116;
 var obj=d.Route.Breakables[k];
 if(t==0){
   if(k==1)j.Secure(0);
   if(k==2)j.Secure(1);
   h.Retry(); h.X=obj.localPosition.x-.65f;h.Z=obj.localPosition.z-1.31f;
   h.Hp=j.MaxHp-30; h.FaceZ=-1;h.FaceX=0;
   d.Route.ResetActors();
 }
 if(t==16 && (!obj.gameObject.activeSelf||h.Hp!=j.MaxHp-30))throw new System.Exception("back hit");
 if(t==17){h.FaceZ=.91f;h.FaceX=.42f;}
 Set("attack",t==1||t==24);
 Call("DriveHighway",Vector3.zero,false,false,false,false,1f/24);
 var g=System.Array.Find(d.Route.GetComponentsInChildren<Transform>(),a=>a.name.Contains("Bits(Clone)"));
 if(t==33 && (obj.gameObject.activeSelf||h.Hp!=j.MaxHp-12||!g))throw new System.Exception("strike "+k+" "+h.Hp);
 if(t>=18 && t<87 && k<2)Capture(d.View.GetComponent<Camera>(),k*69+t-18);
 if(t==115){
   foreach(Transform child in d.Route.transform)if(child.name.Contains("Bits(")&&child.gameObject.activeSelf)throw new System.Exception("cleanup");
   Debug.Log("BREAK PASS "+k+" "+obj.name);
   if(k==3){
    d.PreviewHighway();
    foreach(var b in d.Route.Breakables)if(!b.gameObject.activeSelf)throw new System.Exception("restart");
    Debug.Log("RESTART PASS");SessionState.SetBool("test.road",false);EditorApplication.Exit(0);
   }
 }
 n++;
 }catch(System.Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
 }
 static void Capture(Camera c,int z){

 var rt=RenderTexture.GetTemporary(1280,720,24);c.targetTexture=rt;c.Render();RenderTexture.active=rt;
 var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();
 System.IO.File.WriteAllBytes("../smash/frames/frame"+z+".jpg",tex.EncodeToJPG(94));RenderTexture.active=null;c.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.Destroy(tex);
}}

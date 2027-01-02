using UnityEngine;
using UnityEditor;
using System.Reflection;
using Xingzhe.Arena;
using Xingzhe.Progression;
[InitializeOnLoad]
public static class StatePlay{
 static StatePlay(){EditorApplication.update+=Step;}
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
 if(n==0){
   j.Secure(0);h.Retry();h.Wave=2;h.Active=true;h.Z=55;
   h.Foes.Clear();
   h.Foes.Add(new Highway.Foe(2,.85f,57));
   h.Foes.Add(new Highway.Foe(0,-2,56));
   h.Foes.Add(new Highway.Foe(1,2.9f,55.8f));
   d.Route.ResetActors();
 }
 var f=h.Foes[0];
 int Count(string key){
   int c=0;
   foreach(Transform a in d.Route.transform)
    if(a.name=="Ink."+key && a.GetComponent<MeshRenderer>().enabled)c++;
   return c;
 }
 void Check(string key,int expected){
   if(Count(key)!=expected)throw new System.Exception(key+" at "+n+" count="+Count(key));
 }
 if(n>1){
   int t=n-1;
   Check("Fire",t>=50 && t<169?1:0);
   Check("Break",t>=95 && t<116?2:0);
   Check("Answer",t>=95 && t<116?1:0);
   Check("Pulse",t>=118 && t<170?1:0);
   Check("Breath",t>=138 && t<170?1:0);
   if(n>=21 && n<169)Capture(d.View.GetComponent<Camera>(),n-21);
 }
 if(n==180){
   Debug.Log("STATE PASS half hp, simultaneous stun, guard, hp, energy, death, reset");
   SessionState.SetBool("test.road",false);EditorApplication.Exit(0);return;
 }
 if(n==50)f.Hp=260;
 if(n==49)f.Hp=261;
 f.Tell=n>=81&&n<95?95-n:0;
 f.Stun=h.Foes[1].Stun=n>=95 && n<116?31-(n-95):0;
 h.Counter=n>=95 && n<120?32-(n-95):0;h.Hurt=n>=116 && n<120?3:0;
 if(n==118)h.Hp=j.MaxHp/4;
 if(n==138)h.Energy=22;
 if(n==169)f.Hp=0;
 if(n==170){h.Retry();d.Route.ResetActors();}
 n++;
 }catch(System.Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
 }
 static void Capture(Camera c,int z){

 var rt=RenderTexture.GetTemporary(1280,720,24);c.targetTexture=rt;c.Render();RenderTexture.active=rt;
 var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();
 System.IO.File.WriteAllBytes("../frames/frame"+z+".jpg",tex.EncodeToJPG(94));RenderTexture.active=null;c.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.Destroy(tex);
}}

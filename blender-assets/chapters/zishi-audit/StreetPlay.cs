using UnityEngine;
using UnityEditor;
using Xingzhe.Arena;
using System.Reflection;
[InitializeOnLoad]
public static class StreetPlay{
 static StreetPlay(){EditorApplication.update+=Step;}
 public static void Run(){
 Xingzhe.Editor.JingyanggangSceneBuilder.PreviewStreet();
 SessionState.SetBool("check.street",true);
 EditorApplication.isPlaying=true;
 }
 static int n; static Vector3 foot;
 static void Step(){
 if(!SessionState.GetBool("check.street",false)||!EditorApplication.isPlaying||Time.frameCount<5)return;
 try{
 Time.captureFramerate=30;
 var d=Object.FindFirstObjectByType<JingyanggangDriver>();
 var t=d.GetType();
 var flags=BindingFlags.Instance|BindingFlags.NonPublic;
 var g=d.Hero.GetComponent<WuSongStride>();
 Transform ankle=System.Array.Find(g.GetComponentsInChildren<Transform>(),x=>x.name.EndsWith("LeftFoot"));
 if(n++==0)foot=d.Hero.InverseTransformPoint(ankle.position);
 if(n<=165){
 var cam=d.View.GetComponent<Camera>();Capture(cam,n,false);
 var here=cam.transform.position;var facing=cam.transform.rotation;
 cam.transform.position=d.Hero.position+new Vector3(2.02f,1.1f,.17f);
 cam.transform.LookAt(d.Hero.position+Vector3.up*.965f);
 cam.fieldOfView=59; Capture(cam,n,true);
 cam.fieldOfView=51;cam.transform.SetPositionAndRotation(here,facing);
 }
 if(n==1 || n==44 || n==116 || n==165)Debug.Log("MOVIE "+n+" "+d.Hero.position);
 if(n<166){
 if(d.Hero.GetComponent<ReunionLook>()!=null){
    Debug.Log("REUNION ENTERED");
    t.GetMethod("TickReunion",flags).Invoke(d,new object[]{.033f,true});
 }
 t.GetField("running",flags).SetValue(d,n>42 && n<114);
 t.GetMethod("StreetFrame",flags).Invoke(d,new object[]{Vector3.forward,false});
 if(n%10==0) Debug.Log("STRIDE "+n+" "+d.Hero.position+" ankle "+d.Hero.InverseTransformPoint(ankle.position));
 if(n==41 && (foot-d.Hero.InverseTransformPoint(ankle.position)).magnitude<.01f)throw new System.Exception("Static foot");
 }else if(n==166){
 foreach(float z in new[]{48f,56f,57f,60f,64f,71f,72f}){
 d.Hero.position=new Vector3(100,0,z);
 t.GetMethod("StreetFrame",flags).Invoke(d,new object[]{Vector3.zero,z!=48 && z!=56});
 Debug.Log("PLAY "+z+" "+t.GetMethod("StreetPrompt",flags).Invoke(d,null));
 if(z==57 && d.Yoke.parent!=d.Hero)throw new System.Exception("No carry");
 }
 if(d.Hero.position.x!=130)throw new System.Exception("No kitchen");
 }else if(n>175){Debug.Log("STREET PLAY PASS");EditorApplication.Exit(0);}
 }catch(System.Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
 }

 static void Capture(Camera c,int z,bool side){

 var rt=RenderTexture.GetTemporary(1280,720,24);c.targetTexture=rt;c.Render();RenderTexture.active=rt;
 var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();
 System.IO.File.WriteAllBytes((side?"../side/view":"../movie/frame")+z+".jpg",tex.EncodeToJPG(94));Object.DestroyImmediate(tex);RenderTexture.active=null;c.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
}}

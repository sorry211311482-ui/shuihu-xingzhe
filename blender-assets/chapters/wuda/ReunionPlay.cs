using UnityEngine;
using UnityEditor;
using Xingzhe.Arena;
using System.Reflection;
[InitializeOnLoad]
public static class ReunionPlay{
 static ReunionPlay(){EditorApplication.update+=Step;}
 public static void Run(){
 Xingzhe.Editor.JingyanggangSceneBuilder.PreviewStreet();
 SessionState.SetBool("check.reunion",true);
 EditorApplication.isPlaying=true;
 }
 static int n;
 static void Step(){
 if(!SessionState.GetBool("check.reunion",false)||!EditorApplication.isPlaying||Time.frameCount<5)return;
 try{
 Time.captureFramerate=24;
 var d=Object.FindFirstObjectByType<JingyanggangDriver>();
 var t=d.GetType();
 if(n==1){foreach(var j in d.Brother.GetComponentsInChildren<Transform>())if(j.name.EndsWith(":Head")||j.name.EndsWith(":RightHand"))Debug.Log("WD "+j.name+" "+d.Brother.InverseTransformPoint(j.position));}
 var flags=BindingFlags.Instance|BindingFlags.NonPublic;
 void Call(string name,params object[] args)=>t.GetMethod(name,flags).Invoke(d,args);
 void Walk(float z,bool use=false){d.Hero.position=new Vector3(100,0,z);Call("StreetFrame",Vector3.zero,use);}
 var r=(Xingzhe.Progression.Reunion)t.GetField("reunion",flags).GetValue(d);
 if(n==0){Walk(47.95f);Call("Follow");}
 if(n==4){Walk(48);if(!r.Playing)throw new System.Exception("no start");}
 if(n>4 && n<=844){
 if(n%24==0)Debug.Log("REC "+n+" "+r.Time+" "+r.Subtitle);
 Capture(d.View.GetComponent<Camera>(),n-4);
 }
 if(n==532){var actor=d.Brother.GetComponent<BakerPose>();if(!actor || !actor.actor || !actor.cue || actor.cue.parent.name!="抬眼")throw new System.Exception("Baker cue");foreach(var mesh in actor.actor.GetComponentsInChildren<SkinnedMeshRenderer>())if(mesh.sharedMesh.blendShapeCount>0)Debug.Log("BAKER "+mesh.name+" "+mesh.sharedMesh.GetBlendShapeName(0)+" "+mesh.GetBlendShapeWeight(0));}
 if(n==860){
 if(r.Playing||d.Yoke.parent==d.Hero||d.Hero.position.z!=57) throw new System.Exception("end");
 Walk(57,true);if(d.Yoke.parent!=d.Hero)throw new System.Exception("handoff");
 var finger=System.Array.Find(d.Hero.GetComponentsInChildren<Transform>(),bone=>bone.name.EndsWith(":LeftHandIndex2"));
 var bind=finger.localRotation;
 foreach(float point in new[]{.1f,13f,24.5f,28.6f,30.6f,34.9f}){
 t.GetField("journey",flags).SetValue(d,Xingzhe.Progression.YangguJourney.Load("1|51"));
 Call("EnterStreet");Walk(48);Call("TickReunion",point,false);
 if(point==30.6f && Quaternion.Angle(bind,finger.localRotation)<30)throw new System.Exception("no grip");
 Call("TickReunion",0f,true);
 if(r.Playing||d.Yoke.parent!=d.Brother||d.Hero.position.z!=57 || !d.Hero.GetComponent<WuSongStride>().enabled ||
 Quaternion.Angle(bind,finger.localRotation)>.1f || !d.Brother.Find("布衫/嘴") || d.Yoke.localPosition!=new Vector3(0,1,-.28f) ||
 Mathf.Abs(d.View.GetComponent<Camera>().fieldOfView-51)>.01f)throw new System.Exception("skip "+point);
 Debug.Log("SKIP OK "+point);
 }
 Walk(57,true);Walk(60,true);Walk(64,true);Walk(71);Walk(72,true);
 if(d.Hero.position.x!=130) throw new System.Exception("kitchen");
 Debug.Log("REUNION PASS");EditorApplication.Exit(0);
 }
 n++;
 }catch(System.Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
 }
 static void Capture(Camera c,int z){

 var rt=RenderTexture.GetTemporary(1280,720,24);c.targetTexture=rt;c.Render();RenderTexture.active=rt;
 var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();
 System.IO.File.WriteAllBytes("../brother/frame"+z+".jpg",tex.EncodeToJPG(94));RenderTexture.active=null;c.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.Destroy(tex);
}}

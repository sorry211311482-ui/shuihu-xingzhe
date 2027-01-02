using UnityEngine;
using UnityEditor;
using System.Reflection;
using Xingzhe.Arena;
using Xingzhe.Progression;
[InitializeOnLoad]
public static class ArmsPlay{
 static ArmsPlay(){EditorApplication.update+=Step;}
 public static void Run(){
 Xingzhe.Editor.JingyanggangSceneBuilder.PreviewHighway();
 if(!Application.isBatchMode)return; SessionState.SetBool("test.arms",true); EditorApplication.delayCall+=()=>EditorApplication.isPlaying=true;
 }
 static int n,pause,done;static bool equipped,cart,ledger,rope;
 static void Step(){
 if(!SessionState.GetBool("test.arms",false)||!EditorApplication.isPlaying||Time.frameCount<8)return;
 try{
 Time.captureFramerate=24;
 var d=Object.FindFirstObjectByType<JingyanggangDriver>();
 var flags=BindingFlags.Instance|BindingFlags.NonPublic;
 object Get(string key)=>d.GetType().GetField(key,flags).GetValue(d);
 void Set(string key,object val)=>d.GetType().GetField(key,flags).SetValue(d,val);
 void Call(string key,params object[] args)=>d.GetType().GetMethod(key,flags).Invoke(d,args);
 var h=(Highway)Get("highway");
 var j=h.Journey;
 if(n++==0){
 d.enabled=false;
 if(!j.Departed || !d.TownPreview)throw new System.Exception("preview");
 d.Route.Leave();
 j=YangguJourney.Load("1|3707");
 Set("journey",j);Call("EnterStreet");d.Hero.position=new Vector3(100,0,12);
 Call("StreetFrame",Vector3.zero,true);
 if(j.StreetStep!=Street.Warrant)throw new System.Exception("warrant");
 Call("StreetFrame",Vector3.zero,true);
 if(Get("road").ToString()!="Highway")throw new System.Exception("entry");
 h=(Highway)Get("highway");
 for(int i=0;i<850 && h.Hp>0;i++)Call("DriveHighway",h.Active?Vector3.zero:Vector3.forward,false,false,false,false,.1f);
 if(h.Hp!=0)throw new System.Exception("death");
 Call("DriveHighway",Vector3.zero,false,false,true,false,.1f);
 if(h.Hp!=j.MaxHp || h.Z!=0 || j.Posts!=0)throw new System.Exception("retry");
 Debug.Log("ENTRY AND RETRY PASS "+j.Save());
 }
 if(n>3600||h.Hp==0)throw new System.Exception("stuck "+h.Z+" "+j.Save());
 if(n%30==0)Debug.Log("TEST "+n+" z="+h.Z+" hp="+h.Hp+" posts="+j.Posts+" first="+h.Nearest()?.Hp);
 if(n<300 || (n>870 && n<1020)) Capture(d.View.GetComponent<Camera>(),n);
 bool use=false,more=false,attack=false,guard=false;
 Vector3 move=Vector3.zero;
 if(j.Finished){
 if(++done>20){
 if(!j.Saber||j.Xp!=300||j.Available(1)||!YangguJourney.Load(j.Save()).Finished)throw new System.Exception("reward");
 Call("DriveHighway",Vector3.zero,false,false,true,false,.04f);
 var replay=(Highway)Get("highway");
 for(int i=0;i<850 && replay.Hp>0;i++)Call("DriveHighway",replay.Active?Vector3.zero:Vector3.forward,false,false,false,false,.1f);
 Call("DriveHighway",Vector3.zero,true,false,false,false,.04f);
 if(!((YangguJourney)Get("journey")).Finished || Get("road").ToString()!="Kit")throw new System.Exception("replay save");
 Debug.Log("HIGHWAY PASS "+j.Save()+" frames="+n);EditorApplication.Exit(0);return;
 }
 }else if(pause>0)pause--;
 else if(h.Active){
 var foe=h.Nearest();
 guard=h.Foes.Exists(x=>x.Tell<=10 && x.Tell>0);
 if(h.Distance(foe)>j.Reach*.77f)move=new Vector3(foe.X-h.X,0,foe.Z-h.Z).normalized;
 attack=(!guard && h.Distance(foe)<j.Reach && h.Swing<=7 && !h.Foes.Exists(x=>x.Tell>0))||h.Counter>0;
 }else if(!equipped){j.EquipStaff();equipped=true;Debug.Log("STAFF ACTIVE "+j.Staff);}
 else {
 float z= !cart?11:j.Posts==0?19:j.Available(0)?26:!ledger?37:j.Posts==1?57:j.Available(1)?65:!rope?72:78;
 float x= !cart?3.8f:z==37?-4:z==72?3:0;
 var target=new Vector3(x-h.X,0,z-h.Z);
 if(target.magnitude>.23f)move=target.normalized;
 else{
 use=true;pause=18;
 if(!cart)cart=true;else if(z==37)ledger=true;else if(z==72)rope=true;
 }
 }
 Set("attack",attack);
 Call("DriveHighway",move,use,more,false,guard,1f/24);
 }catch(System.Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
 }
 static void Capture(Camera c,int z){

 var rt=RenderTexture.GetTemporary(1280,720,24);c.targetTexture=rt;c.Render();RenderTexture.active=rt;
 var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();
 System.IO.File.WriteAllBytes("../staff/frame"+z+".jpg",tex.EncodeToJPG(94));RenderTexture.active=null;c.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.Destroy(tex);
}}

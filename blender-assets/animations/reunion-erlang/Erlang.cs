#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using Xingzhe.Arena;
namespace Xingzhe.Editor {
public class Erlang : EditorWindow {
    static JingyanggangDriver d;
    static Camera cam;
    static Vector3 origin=new Vector3(99.4f,0,56);
    class Rig {
        public Transform root;
        Dictionary<string,Transform> bones=new Dictionary<string,Transform>();
        Dictionary<string,Quaternion> rest=new Dictionary<string,Quaternion>();
        public Rig(Transform r){
            root=r;
            foreach(var tr in r.GetComponentsInChildren<Transform>()){
                var key=tr.name.Substring(tr.name.LastIndexOf(':')+1);
                bones[key]=tr; rest[key]=tr.localRotation;
            }
        }
        public void Palm(float reach,float flip,float grip){
            var h=bones["LeftHand"];
            h.localRotation=rest["LeftHand"];
            var dir=bones["LeftHandMiddle1"].position-h.position;
            var across=bones["LeftHandIndex1"].position-bones["LeftHandPinky1"].position;
            var basis=Quaternion.LookRotation(dir,across);
            var aim=Quaternion.LookRotation(new Vector3(1,.08f,0),Vector3.Lerp(Vector3.up,Vector3.forward,flip));
            h.rotation=Quaternion.Slerp(Quaternion.identity,aim*Quaternion.Inverse(basis),reach)*h.rotation;
            foreach(string finger in new[]{"Index","Middle","Ring","Pinky"})
                for(int j=1;j<=3;j++){
                    string k="LeftHand"+finger+j;
                    var b=bones[k];b.localRotation=rest[k];
                    b.rotation=Quaternion.AngleAxis((j==2?68:46)*grip,Vector3.forward)*b.rotation;
                }
        }
        public void Turn(string k,float x,float y,float z=0){
            if(!bones.TryGetValue(k,out var b))return;
            b.localRotation=rest[k];
            var q=root.rotation;
            b.rotation=q*Quaternion.Euler(x,y,z)*Quaternion.Inverse(q)*b.rotation;
        }
    }
    static Rig actor;
    static void Setup(){
        JingyanggangSceneBuilder.PreviewStreet();
        d=Object.FindFirstObjectByType<JingyanggangDriver>();
        cam=d.View.GetComponent<Camera>();
        cam.aspect=2.4f; cam.nearClipPlane=.04f;
        foreach(var obj in new[]{d.Staff,d.BracerModel,d.DaoModel,d.Silver})if(obj)obj.gameObject.SetActive(false);
        actor=new Rig(d.Hero);
        d.Brother.position=origin+new Vector3(2,0,0);
        d.Brother.rotation=Quaternion.Euler(0,-90,0);
        var body=d.Brother.Find("布衫");
        head=new GameObject("抬眼").transform;
        head.SetParent(body,false);head.localPosition=Vector3.up*1.45f;
        mouth=body.Find("嘴");
        foreach(var b in body.GetComponentsInChildren<Transform>())
            if(b!=head && b.parent==body && b.localPosition.y>1.43f)b.SetParent(head,true);
        d.Yoke.localPosition=new Vector3(.19f,1.062f,.02f);
        foreach(var b in body.GetComponentsInChildren<Transform>()){
            if(b.localPosition.x<=0)continue;
            if(b.name=="手")b.localPosition=new Vector3(.21f,1.35f,.32f);
            if(b.name=="袖"){
                b.localPosition=new Vector3(.235f,1.24f,.17f);
                b.localRotation=Quaternion.Euler(68,0,0);
            }
        }
        skins.Clear();
        foreach(var skin in d.Hero.GetComponentsInChildren<SkinnedMeshRenderer>()){
            var proxy=new GameObject("Pose");
            proxy.transform.SetParent(skin.transform,false);
            var m=new Mesh(); m.MarkDynamic();
            proxy.AddComponent<MeshFilter>().sharedMesh=m;
            proxy.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
            skins.Add(skin,m);skin.enabled=false;
        }
        Debug.Log("skins "+skins.Count);
    }
    static Transform head,mouth;
    static Dictionary<SkinnedMeshRenderer,Mesh> skins=new Dictionary<SkinnedMeshRenderer,Mesh>();
    static float t;
    static float S(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
    static void Shot(float x,float y,float z,float u,float h,float v,float f){
        cam.transform.position=origin+new Vector3(x,y,z);
        cam.transform.LookAt(origin+new Vector3(u,h,v));
        cam.fieldOfView=f;
    }
    static void Frame(float sec){
        t=sec;
        float wave=S(1.5f,2.4f)-S(9.6f,10.4f),stop=S(8,9.6f),turn=S(10,11.35f),near=S(16,17.4f);
        float breath=Sin(t*2.3f), nod=S(30.6f,31)-S(31,31.7f);
        float step=Min(t,8)+.8f*(1-Pow(1-InverseLerp(8,9.6f,t),2));
        float stride=Sin(step*5)* (1-stop)+.48f*Sin(near*2*PI);
        float reach=S(23,24.3f)-.18f*S(24.4f,25.2f)+.18f*S(27,28)-.43f*S(32,33.5f);
        float flip=S(27,28.6f),grip=S(30,30.55f)-S(30.8f,31.45f);
        float check=S(26,27.5f)-S(30,31.6f);
        d.Hero.position=origin+new Vector3(.83f*near,.035f*Abs(stride),1.12f*(step-8.8f));
        d.Hero.rotation=Quaternion.Euler(0,80*turn+10*near,0);
        actor.Turn("Spine",1+breath*.65f+6*near-3*S(18,20),6*stride+14*(S(9.75f,10.2f)-turn));
        actor.Turn("Head",7*nod+7*turn+4*near+15*check,-15*wave+29*S(5.2f,6)-29*S(9.6f,10)+48*(S(9.6f,10)-turn)+9*(turn-near),-4*(S(13,14)-near));
        for(int i=-1;i<=1;i+=2){
            string side=i==1?"Right":"Left";
            float w=i<0?wave:0,r=i<0?reach:0;
            actor.Turn(side+"Arm",i*stride*17-52*w-38*r,0,-i*(32-29*w));
            actor.Turn(side+"ForeArm",17-68*w-20*r,0,i*8);
            actor.Turn(side+"UpLeg",-i*stride*24,0,-i*3);
            actor.Turn(side+"Leg",Max(0,-i*Cos(step*5))*32*(1-stop),0);
        }
        actor.Palm(reach,flip,grip);
        float back=S(23.8f,24.9f)-S(32.2f,33.8f);
        d.Brother.position=origin+new Vector3(2+.13f*back-.07f*S(32.4f,34),0,0);
        d.Brother.localScale=Vector3.one+Vector3.up*(.006f*Sin(t*3)+.018f*(S(20,21)-S(21,23)));
        d.Yoke.localRotation=Quaternion.Euler(0,90+9*back,1.3f*Sin(t*2)+8*(S(13,13.6f)-S(13.6f,14.5f))-4*S(32.5f,34));
        float speak=(S(5,5.2f)-S(6,6.2f))+(S(21,21.2f)-S(23.5f,23.8f))+(S(25.5f,25.7f)-S(27,27.4f));
        head.localRotation=Quaternion.Euler(-10-4*near+breath*2+speak*3*Sin(13*t)+24*(S(24,25)-S(31,32)),-12*(1-stop),5*(S(21,22)-S(24,25)));
        mouth.localScale=new Vector3(.076f,.012f+speak*.028f*Abs(Sin(12*t)),.015f);
        foreach(var pair in skins){pair.Key.BakeMesh(pair.Value,true);pair.Value.RecalculateBounds();}
        var p=d.Hero.position-origin;
        if(t<4)Shot(.5f,1.6f,p.z-2.2f,.35f,1.36f,p.z+1,33);
        else if(t<8)Shot(-.55f,1.55f,p.z+2.65f-.18f*(t-4),.15f,1.48f,p.z,28);
        else if(t<12)Shot(1.25f,1.57f,p.z+1.2f,0,1.6f,p.z,21);
        else if(t<16)Shot(-.64f,1.6f,.48f,1.62f,1.28f,0,32-S(12,16)*5);
        else if(t<20)Shot(1.6f,1.35f,2.9f-S(16,20)*.5f,1.26f,1.29f,0,31);
        else if(t<25)Shot(.58f,1.5f,.65f,1.96f,1.2f,0,25);
        else if(t<30)Shot(1.85f,1.55f,1.12f,1.19f,1.39f-.23f*S(26,29),.1f,35-13*S(26,29));
        else {float a=S(31,34.4f); Shot(1.45f-2.6f*a,1.4f+.71f*a,.94f+.51f*a,1.29f,1.2f-.15f*a,.1f,31+11*a);}
    }
    double last;
    bool play;
    RenderTexture screen;
    [MenuItem("Xingzhe/Two Calls - Shot Preview")]
    static void Open(){
        if(EditorApplication.isPlayingOrWillChangePlaymode ||
           !UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        Setup();t=0;
        var w=GetWindow<Erlang>("两声二郎");
        w.play=true;w.last=EditorApplication.timeSinceStartup;
    }
    void Update(){
        if(!play||!d||EditorApplication.isPlaying)return;
        double n=EditorApplication.timeSinceStartup;
        t=Min(35,t+(float)(n-last));last=n;
        if(t>=35)play=false;
        Repaint();
    }
    void OnGUI(){
        if(!cam||!d||EditorApplication.isPlaying){GUILayout.Label("请从 Xingzhe 菜单重新打开预演");return;}
        GUILayout.BeginHorizontal();
        if(GUILayout.Button(play?"暂停":"播放",GUILayout.Width(70))){
            if(t>=35)t=0;
            play=!play;last=EditorApplication.timeSinceStartup;
        }
        t=GUILayout.HorizontalSlider(t,0,35);
        GUILayout.Label(t.ToString("F2")+" / 35 s",GUILayout.Width(100));
        GUILayout.EndHorizontal();
        if(Event.current.type!=EventType.Repaint)return;
        if(!screen)screen=new RenderTexture(1440,600,24);
        Frame(t);
        cam.targetTexture=screen;cam.Render();cam.targetTexture=null;
        GUI.DrawTexture(new Rect(0,30,position.width,Max(1,position.height-30)),screen,ScaleMode.ScaleToFit);
    }
    void OnDisable(){if(screen)DestroyImmediate(screen);}
    public static void Capture(){
        Setup();
        bool all=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-allFrames")>=0;
        var rt=new RenderTexture(1440,600,24);
        var tex=new Texture2D(1440,600,TextureFormat.RGB24,false);
        cam.targetTexture=rt;
        Directory.CreateDirectory("../frames");
        for(int i=0;i<840;i++){
            if(!all && !new List<int>{0,40,78,132,258,324,445,530,700,731,830}.Contains(i))continue;
            Frame(i/24f);if(i==0)cam.Render();
            cam.Render(); RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,1440,600),0,0);tex.Apply();
            File.WriteAllBytes("../frames/"+i.ToString("D4")+".jpg",tex.EncodeToJPG(95));
        }
        RenderTexture.active=null;cam.targetTexture=null;rt.Release();
    }
}
}
#endif

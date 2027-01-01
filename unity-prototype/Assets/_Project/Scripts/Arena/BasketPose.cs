#if UNITY_5_3_OR_NEWER
using UnityEngine;
using static UnityEngine.Mathf;
namespace Xingzhe.Arena {
 [DefaultExecutionOrder(700)]
 public sealed class BasketPose : MonoBehaviour {
    readonly System.Collections.Generic.Dictionary<string,Transform> joints=new System.Collections.Generic.Dictionary<string,Transform>();
    Quaternion wrist;
    public float grip;
    void Awake(){
        foreach(var bone in GetComponentsInChildren<Transform>())
            joints[bone.name.Substring(bone.name.LastIndexOf(':')+1)]=bone;
        if(joints.TryGetValue("RightHand",out var hand)) wrist=hand.localRotation;
    }
    void Bend(string name,float pitch,float roll,float yaw){
        if(!joints.TryGetValue(name,out var bone))return;
        var basis=transform.rotation;
        bone.rotation=basis*Quaternion.Euler(pitch*grip,yaw*grip,roll*grip)*Quaternion.Inverse(basis)*bone.rotation;
    }
    Transform upper,forearm,palmBone;
    public void BindBaker(Transform brother){
        foreach(var t in brother.GetComponentsInChildren<Transform>()){
            if(t.name.EndsWith(":LeftArm")) upper=t;
            if(t.name.EndsWith(":LeftForeArm")) forearm=t;
            if(t.name.EndsWith(":LeftHand")) palmBone=t;
        }
    }
    void Reach(){
        float t=transfer.Time;
        float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
        float brace=E(8,9.45f)-E(11.35f,12.68f);
        float w=1-E(4,5.12f)+brace;
        if(w<=0)return;
        var target=load.position+Vector3.Lerp(new Vector3(0,.045f,.21f),new Vector3(-.04f,-.04f,.02f),brace);
        var axis=(target-upper.position).normalized;
        float x=Vector3.Distance(upper.position,forearm.position),y=Vector3.Distance(forearm.position,palmBone.position);
        float dist=Clamp((target-upper.position).magnitude,Abs(x-y)+.001f,x+y-.001f);
        float along=(dist*dist+x*x-y*y)/(2*dist);
        var bend=axis*along+Vector3.ProjectOnPlane(Vector3.down+Vector3.forward*.4f,axis).normalized*Sqrt(Max(0,x*x-along*along));
        var a=upper.localRotation;
        var b=forearm.localRotation;
        upper.rotation=Quaternion.FromToRotation(forearm.position-upper.position,bend)*upper.rotation;
        forearm.rotation=Quaternion.FromToRotation(palmBone.position-forearm.position,axis*dist-bend)*forearm.rotation;
        upper.localRotation=Quaternion.Slerp(a,upper.localRotation,w);
        forearm.localRotation=Quaternion.Slerp(b,forearm.localRotation,w);
    }
    void LateUpdate(){
        if(transfer!=null && upper && forearm && palmBone) Reach();
        if(!joints.TryGetValue("RightHand",out var hand))return;
        if(grip>0 && joints.ContainsKey("RightArm") && joints.ContainsKey("RightForeArm") && joints.ContainsKey("RightHandMiddle1")){
            hand.localRotation=wrist;
            Grip();
        }
    }
    public void Release(){
        if(joints.TryGetValue("RightHand",out var hand))hand.localRotation=wrist;
        grip=0;
    }
    public Transform load,guard;
    public YokePass transfer;
    void Grip(){
        if(!load)return;
        float t=transfer==null?20:transfer.Time;
        float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
        float turn=E(6,8)-E(17.7f,20), dip=E(1,2)-E(3.1f,4.7f);
        Bend("Spine",dip*11+3,4*dip,turn*9);
        Bend("Head",dip*12+turn*15+7*(E(16.4f,16.9f)-E(17,17.65f)),0,turn*49);
        var a=joints["RightArm"];var b=joints["RightForeArm"];var h=joints["RightHand"];
        var goal=load.position-load.right*(.12f+.132f*E(2.7f,4.4f))+load.forward*.062f-Vector3.up*.111f;
        goal=Vector3.Lerp(h.position,goal,grip*E(.64f,1.8f));
        float x=Vector3.Distance(a.position,b.position),y=Vector3.Distance(b.position,h.position);
        var dir=(goal-a.position).normalized;
        float dist=Clamp((goal-a.position).magnitude,Abs(x-y)+.001f,x+y-.001f);
        float along=(dist*dist+x*x-y*y)/(2*dist);
        var elbow=a.position+dir*along+Vector3.ProjectOnPlane(Vector3.down+Vector3.right*.58f,dir).normalized*Sqrt(Max(0,x*x-along*along));
        a.rotation=Quaternion.FromToRotation(b.position-a.position,elbow-a.position)*a.rotation;
        b.rotation=Quaternion.FromToRotation(h.position-b.position,a.position+dir*dist-b.position)*b.rotation;
        if(guard)guard.position=Vector3.Lerp(h.position,b.position,.34f);
        var palm=joints["RightHandMiddle1"].position-h.position;
        h.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(palm,(-load.forward*.85f+Vector3.up*.64f-load.right*.12f)),grip*E(.8f,2))*h.rotation;

    }
 }
}
#endif

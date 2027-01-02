#if UNITY_5_3_OR_NEWER
using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
#endif
namespace Xingzhe.Arena {
 public enum RoadMove { Ready, Jab, Cross, Hook, Dodge, Guard, Block, Counter, Hurt, Windup }
#if UNITY_5_3_OR_NEWER
 // Bind before locomotion starts. Sample after locomotion while in a planted stance.
 public sealed class RoadPose {
    readonly Transform root;
    readonly Dictionary<string,Transform> joint=new Dictionary<string,Transform>();
    readonly Dictionary<string,Quaternion> bind=new Dictionary<string,Quaternion>();
    readonly Vector3 hips;
    readonly Vector3[] ankles=new Vector3[2];
    readonly Quaternion[] shoes=new Quaternion[2];
    public RoadPose(Transform actor){
        root=actor;
        foreach(var tr in actor.GetComponentsInChildren<Transform>()){
            var key=tr.name.Substring(tr.name.LastIndexOf(':')+1);
            if(key=="Hips"||key=="Head"||key=="Spine"||key.StartsWith("Left")||key.StartsWith("Right")){
                joint[key]=tr;bind[key]=tr.localRotation;
            }
        }
        hips=joint["Hips"].localPosition;
        for(int i=0;i<2;i++){
            var foot=joint[i==0?"LeftFoot":"RightFoot"];
            ankles[i]=root.InverseTransformPoint(foot.position);
            shoes[i]=Quaternion.Inverse(root.rotation)*foot.rotation;
        }
    }
    public void RestoreWrists(){
        joint["LeftHand"].localRotation=bind["LeftHand"];
        joint["RightHand"].localRotation=bind["RightHand"];
    }
    public void Reset(){
        foreach(var pair in joint)pair.Value.localRotation=bind[pair.Key];
        joint["Hips"].localPosition=hips;
    }
    void Rotate(string key,float x,float y,float z){
        var tr=joint[key];var q=root.rotation;
        tr.rotation=q*Quaternion.Euler(x,y,z)*Quaternion.Inverse(q)*tr.rotation;
    }
    void Solve(string one,string two,string tip,Vector3 goal,Vector3 plane){
        var a=joint[one];var b=joint[two];var c=joint[tip];
        float x=(b.position-a.position).magnitude,y=(c.position-b.position).magnitude;
        var v=root.TransformPoint(goal)-a.position;
        float d=Clamp(v.magnitude,Abs(x-y)+.002f,x+y-.002f);
        float u=(d*d+x*x-y*y)/(2*d);
        var n=v.normalized;
        var bend=Vector3.ProjectOnPlane(root.TransformDirection(plane),n).normalized;
        var mid=n*u+bend*Sqrt(Max(0,x*x-u*u));
        a.rotation=Quaternion.FromToRotation(b.position-a.position,mid)*a.rotation;
        b.rotation=Quaternion.FromToRotation(c.position-b.position,a.position+n*d-b.position)*b.rotation;
    }
    Xingzhe.Progression.Highway.Foe stunnedFoe;
    int stunStart,lastStun,lastStunHp;
    float stunClock;
    public void SampleFoe(Xingzhe.Progression.Highway.Foe foe,bool walking,float clock){
        int stun=foe.Stun;
        if(stun>0){
            // A new hit can replace a longer stun with a shorter one.
            bool impact=stunnedFoe!=foe || stun>lastStun || foe.Hp<lastStunHp;
            if(impact){
                stunnedFoe=foe;
                stunStart=stun;
            }
            // Keep the pose still whenever the combat countdown is held.
            if(impact || stun!=lastStun)stunClock=clock;
            lastStun=stun;
            lastStunHp=foe.Hp;
            float recovery=InverseLerp(stunStart,1,stun);
            Sample(RoadMove.Hurt,Lerp(5,22,recovery),stunClock);
            return;
        }
        stunnedFoe=null;
        bool striking=foe.Tell>0 || foe.Strike>0;
        if(walking && !striking){
            RestoreWrists();
            // WuSongStride rebuilds the walking pose before this pass.
            if(foe.Furious){
                Rotate("Spine",12,0,-4);
                Rotate("Head",-8,0,0);
            }
            return;
        }
        float frame=foe.Tell>0?24*(1-foe.Tell/(float)foe.Windup):36-foe.Strike;
        if(foe.Kind==2 && foe.Tell>0){
            // Hold the loaded shoulder until the weapon starts its six-tick arc.
            float load=SmoothStep(0,1,InverseLerp(foe.Windup,12,foe.Tell));
            frame=foe.Tell>6?12*load:12+12*(1-foe.Tell/6f);
        }
        SampleCore(striking?RoadMove.Windup:RoadMove.Ready,frame,clock,foe.Kind==2,foe.Furious);
    }
    public void Sample(RoadMove move,float f,float clock)=>SampleCore(move,f,clock,false,false);
    void SampleCore(RoadMove move,float f,float clock,bool boss,bool furious){
        Reset();
        float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,f));
        bool hook=move==RoadMove.Hook, right=move==RoadMove.Cross||move==RoadMove.Counter||move==RoadMove.Windup;
        float peak=hook?10:move==RoadMove.Cross?8:move==RoadMove.Windup?24:7;
        float blow=right||hook||move==RoadMove.Jab?E(peak*.42f,peak)-E(peak+1,peak+(hook?16:12)):0;
        float wind=right||hook||move==RoadMove.Jab?E(0,peak*.5f)-E(peak*.5f,peak):0;
        float hurt=move==RoadMove.Hurt?E(0,4)-E(5,22):0;
        float slip=move==RoadMove.Dodge?E(0,8)-E(12,26):0;
        float guard=move==RoadMove.Guard?E(0,4):move==RoadMove.Block?1-E(7,12):0;
        float recoil=move==RoadMove.Block?E(0,2)-E(3,10):0;
        float twist=(right?-1:1)*(blow*(hook?49:32)-wind*18);
        var offset=new Vector3(.27f*slip+.04f*Sin(clock*3),-.071f-.12f*slip-.04f*wind+.009f*Sin(clock*4),.11f*blow-.07f*wind-.14f*hurt-.07f*recoil);
        float crouch=furious?1-blow:0;
        float load=boss?wind:0;
        if(boss){
            offset+=new Vector3(.026f*load,-.056f*crouch-.022f*load,.048f*crouch);
            twist+=13*load;
        }
        joint["Hips"].position+=root.TransformVector(offset);
        Rotate("Hips",0,15+.48f*twist,0);
        Rotate("Spine",9+11*crouch+5*load+9*blow-26*hurt+10*slip-9*recoil,6+.52f*twist,-21*slip+9*hurt-12*load);
        Rotate("Head",2-8*crouch-4*load-12*hurt,-19-.82f*twist,11*slip);
        for(int k=0;k<2;k++){
            int sign=k*2-1;string side=k==0?"Left":"Right";
            var foot=ankles[k]+new Vector3(sign*.087f,0,-sign*.19f);
            Solve(side+"UpLeg",side+"Leg",side+"Foot",foot,new Vector3(sign*.43f,0,1));
            joint[side+"Foot"].rotation=root.rotation*Quaternion.Euler(0,sign*12,0)*shoes[k];
            bool active=right==(k==1);
            var hand=offset+new Vector3(sign*(.195f-.08f*guard),1.414f+.088f*guard-.31f*hurt,.29f-.05f*sign-.08f*recoil);
            if(boss)hand+=k==1?new Vector3(.04f,-.085f,-.05f)*load:
                new Vector3(-.045f,.05f,.12f)*load;
            if(active){
                hand+=new Vector3(sign*.13f,-.09f,-.18f)*wind;
                hand=Vector3.Lerp(hand,new Vector3(hook?.11f:.025f,hook?1.43f:1.38f,hook?.72f:.88f),blow);
                if(hook)hand.x-=.32f*Sin(PI*blow);
            }
            Solve(side+"Arm",side+"ForeArm",side+"Hand",hand,new Vector3(sign*(.55f+(hook&&active?blow*2:0)),-1,-.38f));
            var wrist=joint[side+"Hand"];
            var dir=joint[side+"HandMiddle1"].position-wrist.position;
            var aim=Vector3.Lerp(new Vector3(-sign*.26f,1,.38f),new Vector3(hook?.55f:0,.05f,1),active?blow:0);
            wrist.rotation=Quaternion.FromToRotation(dir,root.TransformDirection(aim))*wrist.rotation;
            var shadow=root.Find(side+"Contact");
            if(shadow){
                shadow.localPosition=new Vector3(foot.x,.008f,foot.z+.05f);
                shadow.localScale=new Vector3(.38f,.58f,1);
            }
            foreach(var finger in digits)for(int j=1;j<=3;j++){
                var tr=joint[side+"Hand"+finger+j];
                var axis=Vector3.Cross((joint[side+"HandMiddle1"].position-wrist.position).normalized,root.right*(-sign)).normalized;
                tr.rotation=Quaternion.AngleAxis(j==2?79:54,axis)*tr.rotation;
            }
        }
    }
    static readonly string[] digits={"Index","Middle","Ring","Pinky"};
 }
#endif
}

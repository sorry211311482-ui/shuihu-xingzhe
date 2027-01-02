#if UNITY_5_3_OR_NEWER
using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
namespace Xingzhe.Arena {
 sealed class BakerHands {
    readonly BakerPose driver;
    readonly bool active;
    readonly Transform root;
    readonly Dictionary<string,Transform> bones=new Dictionary<string,Transform>();
    readonly Dictionary<string,Quaternion> rest=new Dictionary<string,Quaternion>();
    readonly SkinnedMeshRenderer mouth;
    readonly float oldWeight;
    public BakerHands(BakerPose pose){
        driver=pose;active=driver.enabled;root=pose.transform;
        foreach(var skin in pose.actor.GetComponentsInChildren<SkinnedMeshRenderer>())
            if(skin.sharedMesh.blendShapeCount>0){mouth=skin;oldWeight=skin.GetBlendShapeWeight(0);break;}
        driver.enabled=false;
        driver.ResetForPass();
        foreach(var b in pose.actor.GetComponentsInChildren<Transform>()){
            string k=b.name.Substring(b.name.LastIndexOf(':')+1);
            bones[k]=b;rest[k]=b.localRotation;
        }
    }
    public void Restore(){
        foreach(var b in bones)b.Value.localRotation=rest[b.Key];
        if(mouth)mouth.SetBlendShapeWeight(0,oldWeight);
        driver.ResetForPass();driver.enabled=active;
    }
    void Turn(string k,float x,float y,float z){
        var b=bones[k];b.localRotation=rest[k];
        b.rotation=root.rotation*Quaternion.Euler(x,y,z)*Quaternion.Inverse(root.rotation)*b.rotation;
    }
    public void Sample(float t,Vector3 pole,float tuck){
        float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
        float hold=1-E(4,5),look=E(2,4)-E(17,19);
        float talk=E(1,1.2f)-E(2.7f,3)+E(12.7f,13)-E(14.8f,15);
        if(mouth)mouth.SetBlendShapeWeight(0,talk*(18+54*Abs(Sin(11*t))));
        Turn("Spine",3+5*hold-5*tuck+.8f*Sin(t*2),0,4*hold);
        Turn("Head",4-27*look+8*tuck+talk*2*Sin(t*6),-33*(1-E(4,8)),3*tuck);
        float step=Sin(4*PI*E(17.6f,20))*12;
        foreach(int i in new[]{-1,1}){
            string side=i<0?"Left":"Right";
            Turn(side+"Arm",-i*step-5,0,-i*34);
            Turn(side+"ForeArm",2,0,i*7);
            Turn(side+"UpLeg",i*step,0,-i*4);
            Turn(side+"Leg",Max(0,-i*step),0,0);
            Turn(side+"Foot",15*tuck,0,0);
        }
        var a=bones["LeftArm"];var b=bones["LeftForeArm"];var h=bones["LeftHand"];
        h.localRotation=rest["LeftHand"];
        float w=hold+tuck;
        Vector3 goal=Vector3.Lerp(pole+new Vector3(-.045f,-.062f,.23f),pole+new Vector3(.012f,-.112f,.155f-.085f*E(9.5f,11)),tuck);
        var v=Vector3.Lerp(h.position,goal,w)-a.position;
        float x=(b.position-a.position).magnitude,y=(h.position-b.position).magnitude;
        float d=Clamp(v.magnitude,Abs(x-y)+.001f,x+y-.001f),along=(x*x-y*y+d*d)/(2*d);
        var n=v.normalized;
        var mid=n*along+Vector3.ProjectOnPlane(Vector3.down-root.right*.6f,n).normalized*Sqrt(Max(0,x*x-along*along));
        a.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(b.position-a.position,mid),w)*a.rotation;
        b.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(h.position-b.position,a.position+n*d-b.position),w)*b.rotation;
        var dir=bones["LeftHandMiddle1"].position-h.position;
        h.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(dir,Vector3.Lerp(new Vector3(.6f,.78f,0),new Vector3(-1,.34f,0),tuck)),w)*h.rotation;
    }
 }
}
#endif

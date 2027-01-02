#if UNITY_5_3_OR_NEWER
using UnityEngine;
using static UnityEngine.Mathf;
namespace Xingzhe.Arena {
 public sealed partial class WuSongStride {
    public Transform load;
    public YokePass transfer;
    public void Grip(){
        if(!load)return;
        float t=transfer==null?20:transfer.Time;
        float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
        float turn=E(6,8)-E(17.7f,20), dip=E(1,2)-E(3.1f,4.7f);
        Bend("Spine",dip*11+3,4*dip,turn*9);
        Bend("Head",dip*12+turn*15+7*(E(16.4f,16.9f)-E(17,17.65f)),0,turn*49);
        var a=joints["RightArm"];var b=joints["RightForeArm"];var h=joints["RightHand"];
        var goal=load.position-load.right*(.12f+.132f*E(2.7f,4.4f))+load.forward*.062f-Vector3.up*.111f;
        goal=Vector3.Lerp(h.position,goal,E(.64f,1.8f));
        float x=Vector3.Distance(a.position,b.position),y=Vector3.Distance(b.position,h.position);
        var dir=(goal-a.position).normalized;
        float dist=Clamp((goal-a.position).magnitude,Abs(x-y)+.001f,x+y-.001f);
        float along=(dist*dist+x*x-y*y)/(2*dist);
        var elbow=a.position+dir*along+Vector3.ProjectOnPlane(Vector3.down+Vector3.right*.58f,dir).normalized*Sqrt(Max(0,x*x-along*along));
        a.rotation=Quaternion.FromToRotation(b.position-a.position,elbow-a.position)*a.rotation;
        b.rotation=Quaternion.FromToRotation(h.position-b.position,a.position+dir*dist-b.position)*b.rotation;
        var palm=joints["RightHandMiddle1"].position-h.position;
        h.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(palm,(-load.forward*.85f+Vector3.up*.64f-load.right*.12f)),E(.8f,2))*h.rotation;
        if(guard)guard.position=Vector3.Lerp(h.position,b.position,.34f);
    }
 }
}
#endif

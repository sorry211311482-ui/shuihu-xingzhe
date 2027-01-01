#if UNITY_5_3_OR_NEWER
using UnityEngine;
using static UnityEngine.Mathf;
namespace Xingzhe.Arena {
 public sealed class YokePass {
    public const float Duration=20;
    public static readonly Vector3 Loaded=new Vector3(.196f,1.49f,-.09f);
    public static readonly Vector3 Offered=new Vector3(-.204f,1.178f,0);
    public static readonly Quaternion Along=Quaternion.Euler(0,90,0);
    readonly JingyanggangDriver d;
    readonly Camera lens;
    readonly Vector3 start;
    readonly Quaternion facing;
    readonly float fov,clip;
    readonly Transform hand,sleeve;
    readonly Vector3 h0,s0;
    readonly Quaternion q0;
    public float Time {get; private set;}
    public YokePass(JingyanggangDriver driver){
        d=driver; lens=d.View.GetComponent<Camera>();fov=lens.fieldOfView;clip=lens.nearClipPlane;lens.nearClipPlane=.04f;
        start=d.Hero.position;facing=d.Hero.rotation;
        var body=d.Brother.Find("布衫");
        if(!body)return;
        foreach(Transform tr in body){
            if(tr.localPosition.x>=0)continue;
            if(tr.name=="手"){hand=tr;h0=tr.localPosition;}
            if(tr.name=="袖"){sleeve=tr;s0=tr.localPosition;q0=tr.localRotation;}
        }
    }
    float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,Time));
    public void Sample(float seconds){
        Time=Clamp(seconds,0,Duration);
        float close=E(0,1.55f),take=E(2.7f,4.4f),lift=E(2.58f,4),settle=E(4,4.8f);
        float brace=E(8,9.45f)-E(11.35f,12.68f);
        var basePos=new Vector3(100,0,57);
        var p=Vector3.Lerp(start,basePos+new Vector3(.84f+.125f*(1-take),0,1.04f-.14f*take),close);
        d.Hero.position=Vector3.Lerp(p,basePos,E(17.6f,20));
        d.Hero.rotation=Quaternion.Slerp(facing,Quaternion.Euler(0,26,0),E(0,1))*Quaternion.Euler(0,-26*take,0);
        d.Brother.position=basePos+Vector3.Lerp(new Vector3(1.55f,0,1),new Vector3(1.62f,0,-.55f),E(17.6f,20));
        d.Brother.rotation=Quaternion.Euler(0,-78*E(5,8)+78*E(17.6f,20),0);
        d.Brother.position+=new Vector3(-.19f*brace,.095f*brace-.045f*(E(1,2)-E(3,4)),-.01f*brace);
        var owner=Time>=4?d.Hero:d.Brother;
        if(d.Yoke.parent!=owner)d.Yoke.SetParent(owner,true);
        var load=d.Hero.position+Loaded+Vector3.right*.032f*(E(10,11)-E(12,14));
        var point=Vector3.Lerp(basePos+new Vector3(1.55f,0,1)+Offered,load,take);
        point.y=Offered.y+(Loaded.y+.073f-Offered.y)*lift-.073f*settle-.032f*(E(4.42f,4.8f)-E(4.8f,5.38f));
        float wobble=Sin((Time-4.1f)*8)*E(4,4.5f)*Exp(-Max(0,Time-4.5f)*.86f);
        d.Yoke.SetPositionAndRotation(point,Quaternion.Euler(0,90,4*wobble-3*(lift-settle)));
        if(hand && sleeve){
            float hold=1-E(4,5.12f);
            var goal=Vector3.Lerp(point+Vector3.back*.142f,point+new Vector3(-.075f,-.025f,-.085f+.12f*E(9.6f,10.85f)),brace);
            Vector3 top=sleeve.parent.TransformPoint(new Vector3(-.23f,1.38f,0));
            var reach=top+Vector3.ClampMagnitude(goal-top,.53f);
            float k=hold+brace;
            hand.position=Vector3.Lerp(hand.parent.TransformPoint(h0),reach,k);
            sleeve.position=Vector3.Lerp(sleeve.parent.TransformPoint(s0),(top+reach)*.5f,k);
            sleeve.localRotation=q0;
            sleeve.rotation=Quaternion.Slerp(sleeve.rotation,Quaternion.FromToRotation(Vector3.up,top-reach),k);
        }
        Vector3 eye,target;
        if(Time<4){
            eye=basePos+new Vector3(2.63f,1.78f,3.16f-close*.68f);
            target=point+new Vector3(-.18f,.06f,.12f);lens.fieldOfView=33;
        }else if(Time<8){
            eye=basePos+new Vector3(-.43f,.52f,2.83f);
            target=point+new Vector3(.03f,-.72f+.45f*E(4.9f,7.9f),.45f);lens.fieldOfView=39;
        }else if(Time<12){
            eye=basePos+new Vector3(1.24f,2.28f,2.19f);
            target=point+new Vector3(.03f,-.036f,0);lens.fieldOfView=23+6*E(10,12);
        }else if(Time<16){
            eye=basePos+new Vector3(1.25f,1.89f,3.28f-.44f*E(12,16));
            target=point+new Vector3(.16f,-.09f,0);lens.fieldOfView=29;
        }else{
            float a=E(17.35f,20);
            eye=Vector3.Lerp(new Vector3(101.44f,2.14f,55.89f),basePos+new Vector3(.68f,1.82f,-3.95f),a);
            target=Vector3.Lerp(point+Vector3.down*.15f,eye+4*new Vector3(-.025f,-.168f,1),a);
            lens.fieldOfView=Lerp(33,fov,a);
        }
        float fit=Lerp(Clamp(2.4f/lens.aspect,1,1.65f),1,E(17.35f,20));
        lens.fieldOfView=2*Rad2Deg*Atan(Tan(lens.fieldOfView*Deg2Rad*.5f)*fit);
        d.View.position=eye;d.View.LookAt(target);
    }
    public void Release(){
        lens.nearClipPlane=clip; lens.fieldOfView=fov;
        if(hand)hand.localPosition=h0;
        if(sleeve){sleeve.localPosition=s0;sleeve.localRotation=q0;}
    }
 }
}
#endif

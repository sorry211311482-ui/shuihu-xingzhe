#if UNITY_5_3_OR_NEWER
using UnityEngine;
using System.Collections.Generic;
namespace Xingzhe.Arena
{
    [DefaultExecutionOrder(600)]
    public sealed class BakerPose:MonoBehaviour
    {
        public Transform actor,cue;
        readonly Dictionary<string,Transform> rig=new Dictionary<string,Transform>();
        readonly Dictionary<string,Quaternion> bind=new Dictionary<string,Quaternion>();
        SkinnedMeshRenderer face;
        Transform yoke;
        Vector3 previous;
        float phase,weight;
        void Start()
        {
            foreach(var t in actor.GetComponentsInChildren<Transform>()){
                string key=t.name.Substring(t.name.LastIndexOf(':')+1);
                rig[key]=t;bind[key]=t.localRotation;
            }
            foreach(var r in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
                if(r.sharedMesh.blendShapeCount>0){face=r;break;}
            yoke=transform.Find("炊饼担");
            previous=transform.position;
        }
        void Bend(string key,float pitch,float roll=0)
        {
            var b=rig[key];b.localRotation=bind[key];
            b.rotation=transform.rotation*Quaternion.Euler(pitch,0,roll)*Quaternion.Inverse(transform.rotation)*b.rotation;
        }
        void LateUpdate()
        {
            bool shot=cue.parent.name=="抬眼";
            bool laden=yoke && yoke.parent==transform;
            float distance=Vector3.Distance(previous,transform.position);
            previous=transform.position;
            if(distance>.3f || shot)distance=0;
            phase+=distance*5.06f;
            weight=Mathf.MoveTowards(weight,distance>.001f?1:0,Time.deltaTime*9);
            float wave=weight*Mathf.Sin(phase);
            Bend("Spine",laden?6:2,laden?-4:0);
            var head=rig["Head"];
            head.localRotation=bind["Head"];
            Quaternion aim=shot?cue.parent.localRotation:Quaternion.Euler(-5,0,0);
            head.rotation=transform.rotation*aim*Quaternion.Inverse(transform.rotation)*head.rotation;
            if(face)face.SetBlendShapeWeight(0,Mathf.Clamp01((cue.localScale.y-.012f)/.028f)*100);
            for(int i=-1;i<=1;i+=2){
                string side=i<0?"Left":"Right";
                Bend(side+"Arm",-wave*i*17,-i*34);
                Bend(side+"ForeArm",8,i*7);
                float lift=Mathf.Max(0,-i*Mathf.Cos(phase))*weight;
                Bend(side+"UpLeg",i*wave*23-lift*17,-i*4);
                Bend(side+"Leg",lift*39);
                Bend(side+"Foot",-i*wave*18-lift*12);
            }
            if(laden && shot) Grip();
            else rig["RightHand"].localRotation=bind["RightHand"];
            foreach(string digit in digits)
                for(int n=1;n<=3;n++){
                    var key="RightHand"+digit+n;
                    var joint=rig[key];
                    joint.localRotation=bind[key];
                    if(laden && shot){
                        var axis=Vector3.Cross(-transform.right,-transform.up);
                        joint.rotation=Quaternion.AngleAxis(n==1?12:32,axis)*joint.rotation;
                    }
                }
        }
        static readonly string[] digits={"Index","Middle","Ring","Pinky"};
        void Grip(){
            Transform upper=rig["RightArm"],elbow=rig["RightForeArm"],hand=rig["RightHand"];
            var goal=yoke.position-yoke.right*.27f+transform.up*.082f+transform.right*.085f;
            var dir=(goal-upper.position).normalized;
            float a=Vector3.Distance(elbow.position,upper.position),b=Vector3.Distance(hand.position,elbow.position);
            float d=Mathf.Clamp(Vector3.Distance(goal,upper.position),Mathf.Abs(a-b)+.002f,a+b-.001f);
            float x=(a*a-b*b+d*d)/(2*d);
            var normal=Vector3.ProjectOnPlane(-transform.up+transform.right*.26f,dir).normalized;
            var mid=dir*x+normal*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
            upper.rotation=Quaternion.FromToRotation(elbow.position-upper.position,mid)*upper.rotation;
            elbow.rotation=Quaternion.FromToRotation(hand.position-elbow.position,goal-elbow.position)*elbow.rotation;
            hand.localRotation=bind["RightHand"];
            var fingers=rig["RightHandMiddle1"].position-hand.position;
            var across=rig["RightHandIndex1"].position-rig["RightHandPinky1"].position;
            hand.rotation=Quaternion.LookRotation(-transform.right-transform.up*.09f,-transform.forward)*Quaternion.Inverse(Quaternion.LookRotation(fingers,across))*hand.rotation;
        }
    }
}
#endif

#if UNITY_5_3_OR_NEWER
using UnityEngine;
using System.Collections.Generic;
namespace Xingzhe.Arena
{
    // Apply offsets in character space, independent of the FBX joint roll.
    public sealed class WuSongStride : MonoBehaviour
    {
        public Transform strike, weapon, guard, pole;
        readonly Dictionary<string,Transform> joints=new Dictionary<string,Transform>();
        readonly Dictionary<string,Quaternion> rest=new Dictionary<string,Quaternion>();
        Vector3 previous, hipsRest;
        float ankleHeight;
        float phase, weight, sprint;
        void Awake()
        {
            foreach(var t in GetComponentsInChildren<Transform>())
            {
                string key=t.name.Substring(t.name.LastIndexOf(':')+1);
                joints[key]=t;
                rest[key]=t.localRotation;
            }
            hipsRest=joints["Hips"].localPosition;
            ankleHeight=transform.InverseTransformPoint(joints["LeftFoot"].position).y;
            previous=transform.position;
        }
        void Bend(string key,float pitch,float roll=0,float yaw=0)
        {
            if(!joints.TryGetValue(key,out var t)) return;
            t.localRotation=rest[key];
            var basis=transform.rotation;
            t.rotation=basis*Quaternion.Euler(pitch,yaw,roll)*Quaternion.Inverse(basis)*t.rotation;
        }
        void LateUpdate()
        {
            Vector3 delta=transform.position-previous;
            previous=transform.position;
            Pose(delta.magnitude,Time.deltaTime,Vector3.Dot(delta,transform.forward)<0);
        }
        public void Pose(float distance,float dt,bool reverse)
        {
            float speed=dt>0 && distance<1 ? distance/dt : 0;
            weight=Mathf.MoveTowards(weight,Mathf.Clamp01(speed),dt*9);
            sprint=Mathf.MoveTowards(sprint,Mathf.InverseLerp(2.4f,4.8f,speed),dt*6);
            phase+=speed*dt*(reverse?-1:1)*Mathf.Lerp(4.1f,2.35f,sprint);
            float swing=Mathf.Sin(phase)*weight;
            float punch=strike ? Mathf.Clamp01((strike.localPosition.z-.3f)*2) : 0;
            Bend("Spine",sprint*8+1.1f*Mathf.Sin(Time.time*2),0,swing*6-punch*14);
            Bend("Head",-4*sprint,0,-swing*4);
            Limb("Left",-1,swing,0);
            Limb("Right",1,-swing,punch);
            var hips=joints["Hips"];
            hips.localPosition=hipsRest;
            float sole=Mathf.Min(joints["LeftFoot"].position.y,joints["RightFoot"].position.y);
            hips.position+=Vector3.up*Mathf.Clamp(ankleHeight+transform.position.y-sole,-.135f,.05f);
            if(joints.TryGetValue("RightHand",out var hand))
            {
                if(weapon) weapon.position=hand.position+transform.forward*.065f;
                if(pole) pole.position=hand.position+transform.forward*.09f;
                if(guard && joints.TryGetValue("RightForeArm",out var elbow))
                    guard.position=Vector3.Lerp(hand.position,elbow.position,.34f);
            }
        }
        void Limb(string side,int sign,float wave,float punch)
        {
            float lift=Mathf.Max(0,-sign*Mathf.Cos(phase))*weight;
            Bend(side+"UpLeg",-wave*(23+14*sprint)-lift*16,-sign*3);
            Bend(side+"Leg",lift*(35+30*sprint));
            Bend(side+"Foot",wave*15-lift*17);
            Bend(side+"Arm",wave*(15+11*sprint)-punch*75,-sign*28);
            Bend(side+"ForeArm",12-sprint*28-punch*9,sign*9);
        }
    }
}
#endif

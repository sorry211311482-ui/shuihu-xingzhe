#if UNITY_5_3_OR_NEWER
using UnityEngine;
using System.Collections.Generic;
namespace Xingzhe.Arena
{
    // Apply offsets in character space, independent of the FBX joint roll.
    public sealed class WuSongStride : MonoBehaviour
    {
        public Transform strike, weapon, guard, pole;
        internal RoadCharacterAnimation RoadAnimation { get; set; }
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
            leftShoe=Quaternion.Inverse(transform.rotation)*joints["LeftFoot"].rotation;
            rightShoe=Quaternion.Inverse(transform.rotation)*joints["RightFoot"].rotation;
            // Close fingers toward the palm in bind space. Thumb stays free.
            foreach(string side in new[]{"Left","Right"})
            foreach(string digit in new[]{"Index","Middle","Ring","Pinky"})
            for(int n=1;n<=3;n++){
                string key=side+"Hand"+digit+n;
                if(!joints.TryGetValue(key,out var finger))continue;
                Vector3 inward=transform.right*(side=="Left"?1:-1);
                var axis=Vector3.Cross(finger.up,inward).normalized;
                curls.Add((finger,finger.localRotation,finger.InverseTransformDirection(axis),n==2?26f:14f));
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
        public Transform leftContact,rightContact;
        readonly List<(Transform bone,Quaternion bind,Vector3 axis,float angle)> curls=new List<(Transform,Quaternion,Vector3,float)>();
        Quaternion leftShoe, rightShoe;

        public void Pose(float distance,float dt,bool reverse)
        {
            float speed=dt>0 && distance<1 ? distance/dt : 0;
            float gaitSpeed=RoadAnimation?RoadAnimation.SampleGaitSpeed(speed,dt):speed;
            weight=Mathf.MoveTowards(weight,Mathf.Clamp01(gaitSpeed),dt*8);
            sprint=Mathf.MoveTowards(sprint,Mathf.InverseLerp(2.4f,5.35f,gaitSpeed),dt*4);
            // Advance by travel, not time. Stance covers the same distance at both gaits.
            float stride=Mathf.Lerp(1.52f,3.10f,sprint);
            phase=Mathf.Repeat(phase+speed*dt*(reverse?-1:1)/stride,1);
            float angle=phase*2*Mathf.PI;
            float swing=Mathf.Cos(angle-.28f)*weight;
            float punch=strike ? Mathf.Clamp01((strike.localPosition.z-.3f)*2) : 0;
            var hips=joints["Hips"];
            hips.localPosition=hipsRest;
            float bounce=Mathf.Cos(2*angle);
            float drop=Mathf.Lerp(.042f+.047f*bounce,.065f+.048f*Mathf.Sin(2*angle),sprint);
            float sway=-Mathf.Sin(angle)*.027f*weight;
            hips.position+=transform.right*sway+Vector3.up*(.01f-weight*(drop+.01f));
            Bend("Hips",0,swing*1.7f,-swing*4);
            Bend("Spine",sprint*11+1.1f*Mathf.Sin(Time.time*2),-swing*2,swing*9-punch*14);
            Bend("Head",-6*sprint,0,-swing*4);
            Limb("Left",-1,phase,swing,0,leftShoe,stride);
            Limb("Right",1,Mathf.Repeat(phase+.5f,1),-swing,punch,rightShoe,stride);
            foreach(var joint in curls)
                joint.bone.localRotation=joint.bind*Quaternion.AngleAxis(joint.angle*(.76f+1.1f*sprint),joint.axis);
            if(joints.TryGetValue("RightHand",out var hand))
            {
                if(weapon) weapon.position=hand.position+transform.forward*.065f;
                if(pole) pole.position=hand.position+transform.forward*.09f;
                if(guard && joints.TryGetValue("RightForeArm",out var elbow))
                    guard.position=Vector3.Lerp(hand.position,elbow.position,.34f);
            }
        }
        void Limb(string side,int sign,float cycle,float wave,float punch,Quaternion shoe,float stride)
        {
            var thigh=joints[side+"UpLeg"];
            var shin=joints[side+"Leg"];
            var ankle=joints[side+"Foot"];
            thigh.localRotation=rest[side+"UpLeg"];
            shin.localRotation=rest[side+"Leg"];
            float stance=.76f/stride;
            float u=Mathf.Clamp01((cycle-stance)/(1-stance));
            float arc=Mathf.Sin(Mathf.PI*u);
            // Hermite swing with entry and exit velocities equal to minus root speed.
            float fwd=.38f-cycle*stride+stride*u*u*(3-2*u);
            float lift=arc*arc*Mathf.Lerp(.138f,.43f,sprint)*(1+.47f*Mathf.Cos(u*Mathf.PI));
            float pitch=arc*arc*(20+47*sprint)*Mathf.Cos(u*2.5f);
            // Roll the heel up at release and return through a heel-first landing.
            float release=Mathf.SmoothStep(0,1,Mathf.InverseLerp(stance*.76f,stance,cycle))
                          *(1-Mathf.SmoothStep(0,1,u*3.7f));
            float heel=release*(11+12*sprint);
            pitch+=heel;
            lift+=.18f*Mathf.Sin(heel*Mathf.Deg2Rad);
            fwd+=.06f*Mathf.Sin(heel*Mathf.Deg2Rad);
            var goal=transform.TransformPoint(sign*(.132f-.036f*weight),ankleHeight+.025f+weight*lift,-.146f+fwd*weight);
            // Two bone IK, with pole in character space to preserve the FBX bone roll.
            float a=Vector3.Distance(thigh.position,shin.position);
            float b=Vector3.Distance(shin.position,ankle.position);
            Vector3 axis=(goal-thigh.position).normalized;
            float reach=Mathf.Clamp(Vector3.Distance(goal,thigh.position),Mathf.Abs(a-b)+.001f,a+b-.001f);
            float along=(reach*reach+a*a-b*b)/(2*reach);
            var poleDir=Vector3.ProjectOnPlane(transform.forward+transform.right*(sign*.085f),axis).normalized;
            var knee=thigh.position+along*axis+poleDir*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            thigh.rotation=Quaternion.FromToRotation(shin.position-thigh.position,knee-thigh.position)*thigh.rotation;
            shin.rotation=Quaternion.FromToRotation(ankle.position-shin.position,axis*reach+thigh.position-shin.position)*shin.rotation;
            ankle.rotation=transform.rotation*Quaternion.Euler(weight*pitch,0,0)*shoe;
            var shade=sign<0?leftContact:rightContact;
            if(shade){
                var contact=transform.InverseTransformPoint(ankle.position);
                float amount=Mathf.Clamp01(1-(contact.y-ankleHeight-.025f)*5);
                shade.localPosition=new Vector3(contact.x,.007f,contact.z+.056f);
                shade.localScale=new Vector3(.39f,.57f,1)*amount;
                shade.gameObject.SetActive(transform.position.x>90 && transform.position.x<110 && transform.position.z>36 && amount>.05f);
            }
            Bend(side+"Arm",wave*(20+15*sprint)-punch*75,-sign*34);
            Bend(side+"ForeArm",12-sprint*49-punch*9,sign*5);
        }
    }
}
#endif

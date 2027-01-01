#if UNITY_5_3_OR_NEWER
using UnityEngine;
namespace Xingzhe.Arena
{
    // Apply the shot's gaze after locomotion. Restore bind offsets before the next pose.
    [DefaultExecutionOrder(500)]
    public sealed class ReunionLook : MonoBehaviour
    {
        Transform head,spine;
        Quaternion neckBase,backBase;
        bool applied;
        public float Seconds;

        public void Bind(Transform actor)
        {
            foreach(var bone in actor.GetComponentsInChildren<Transform>())
            {
                if(bone.name.EndsWith(":Head"))head=bone;
                if(bone.name.EndsWith(":Spine"))spine=bone;
            }
        }

        void Update() => Restore();
        void OnDisable() => Restore();
        void Restore()
        {
            if(!applied) return;
            if(head) head.localRotation=neckBase;
            if(spine) spine.localRotation=backBase;
            applied=false;
        }

        void LateUpdate()
        {
            if(!head || !spine) return;
            neckBase=head.localRotation;
            backBase=spine.localRotation;
            applied=true;
            float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,Seconds));
            float turn=Ease(3,4)*11+Ease(5.4f,5.76f)*20-Ease(5.76f,6.32f)*31;
            float lean=Ease(7.8f,8.9f)-Ease(9.3f,10.8f);
            float nod=Ease(17.8f,18.18f)-Ease(18.18f,18.8f);
            float low=Ease(5.8f,7)-Ease(18.6f,19.8f);
            spine.rotation=Quaternion.AngleAxis(lean*8,transform.right)*spine.rotation;
            head.rotation=Quaternion.AngleAxis(turn,Vector3.up)*
                Quaternion.AngleAxis(low*12+nod*9,transform.right)*head.rotation;
        }
    }
}
#endif

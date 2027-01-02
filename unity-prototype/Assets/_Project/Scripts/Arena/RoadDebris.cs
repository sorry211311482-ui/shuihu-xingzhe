#if UNITY_5_3_OR_NEWER
using UnityEngine;
namespace Xingzhe.Arena {
 internal sealed class RoadDebris {
    sealed class Part {
        public Transform node;
        public Vector3 velocity,axis,scale,origin; public Quaternion orientation;
        public Bounds bounds;
        public float spin;
        public bool asleep;
    }
    readonly Part[] parts;
    readonly Transform group;
    readonly bool pottery;
    float floor,age;
    public RoadDebris(Transform source){
        pottery=source.name.StartsWith("Jar");
        var prefab=Resources.Load<GameObject>(pottery?"Wuxia/JarBits":"Wuxia/CrateBits");
        group=Object.Instantiate(prefab,source.parent,false).transform;
        parts=System.Array.ConvertAll(group.GetComponentsInChildren<MeshFilter>(),m=>new Part{
            node=m.transform,origin=m.transform.localPosition,orientation=m.transform.localRotation,scale=m.transform.localScale,bounds=m.sharedMesh.bounds
        });
        Clear();
    }
    public void Clear(){group.gameObject.SetActive(false);}
    public void Burst(Transform source,Vector3 forward){
        group.SetPositionAndRotation(source.position,source.rotation);
        group.localScale=source.localScale;
        group.gameObject.SetActive(true);
        floor=source.position.y+.008f;age=0;
        var rng=new System.Random(pottery?591:127);
        float Next()=> (float)rng.NextDouble();
        foreach(var p in parts){
            p.node.SetLocalPositionAndRotation(p.origin,p.orientation);
            p.node.localScale=p.scale;p.asleep=false;
            var radial=Vector3.ProjectOnPlane(p.node.position-source.position,Vector3.up).normalized;
            p.velocity=forward*(.72f+Next()*1.55f)+radial*(.65f+Next()*1.95f)
                +Vector3.up*(1.25f+Next()*(pottery?3.1f:2.45f));
            p.axis=new Vector3(Next()-.5f,Next()-.5f,Next()-.5f).normalized;
            p.spin=310+Next()*580;
        }
    }
    // Integrate in short steps. Only the road supports fragments, never the player.
    public void Step(float dt){
        if(!group.gameObject.activeSelf)return;
        age+=dt;
        if(age>=3.4f){Clear();return;}
        float size=1-Mathf.SmoothStep(0,1,(age-2.65f)/.75f);
        foreach(var p in parts){
            var t=p.node;
            t.localScale=p.scale*size;
            for(float left=Mathf.Min(dt,.1f);left>0;left-=1f/90){
                float step=Mathf.Min(left,1f/90);
                if(!p.asleep){
                    p.velocity.y-=9.81f*step;
                    t.position+=p.velocity*step;
                    t.Rotate(p.axis,p.spin*step,Space.World);
                }
                var e=p.bounds.extents;
                if(p.asleep){
                    // Tip over onto the broad face, preserving the in-plane heading.
                    var normal=e.x<=e.y && e.x<=e.z?t.right:e.y<=e.z?t.up:t.forward;
                    if(normal.y<0)normal=-normal;
                    var flat=Quaternion.FromToRotation(normal,Vector3.up)*t.rotation;
                    t.rotation=Quaternion.RotateTowards(t.rotation,flat,step*335);
                }
                float bottom=t.TransformPoint(p.bounds.center).y
                    -Mathf.Abs(t.TransformVector(Vector3.right*e.x).y)
                    -Mathf.Abs(t.TransformVector(Vector3.up*e.y).y)
                    -Mathf.Abs(t.TransformVector(Vector3.forward*e.z).y);
                if(bottom>floor && !p.asleep)continue;
                t.position+=Vector3.up*(floor-bottom);
                if(p.asleep||p.velocity.y>=0)continue;
                p.velocity*=.55f;
                p.velocity.y*=(pottery?-.68f:-.44f);
                p.spin*=.46f;
                p.asleep=p.velocity.y<.38f;
                if(p.asleep)break;
            }
        }
    }
 }
}
#endif

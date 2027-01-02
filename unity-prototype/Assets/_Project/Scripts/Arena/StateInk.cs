#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.Rendering;
using Xingzhe.Progression;
namespace Xingzhe.Arena {
 internal sealed class StateInk {
    readonly HighwayView view;
    readonly MeshRenderer pulse,breath,answer;
    readonly MeshRenderer[] fire, broken, breakEdge;
    readonly Transform[] heads;
    readonly Material material, breakEdgeMaterial;
    readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
    // The road reuses the leader, swordsman and hatted cudgel models in these slots.
    static readonly float[] BreakLift = { .27f, .34f, .44f };
    // The shallow profile fits between the crown and the status caption in the road camera.
    static readonly Quaternion BreakTilt = Quaternion.Euler(12, 0, 0);
    static readonly Color BreakGold = new Color(1f, .75f, .18f);
    static readonly Color BreakInk = new Color(.13f, .06f, .024f);
    float time;
    Transform hand,owner;
    public StateInk(Transform root){
        view=root.GetComponent<HighwayView>();
        var art=Resources.Load<GameObject>("Wuxia/StateInk");
        material=new Material(Resources.Load<Shader>("Wuxia/StateWash"));
        breakEdgeMaterial = new Material(material) { renderQueue = material.renderQueue - 1 };
        MeshRenderer Make(string key, string name = null, Material paint = null){
            var node=new GameObject("Ink."+(name ?? key));
            node.transform.SetParent(root,false);
            node.AddComponent<MeshFilter>().sharedMesh=art.transform.Find(key).GetComponent<MeshFilter>().sharedMesh;
            var r=node.AddComponent<MeshRenderer>();
            r.sharedMaterial=paint ?? material;r.enabled=false;r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return r;
        }
        pulse=Make("Pulse");breath=Make("Breath");answer=Make("Answer");
        fire=new MeshRenderer[view.Men.Length];broken=new MeshRenderer[fire.Length];
        breakEdge = new MeshRenderer[fire.Length];
        heads = new Transform[fire.Length];
        for (int i=0; i<fire.Length; i++) {
            fire[i]=Make("Fire");broken[i]=Make("Break");
            breakEdge[i]=Make("Break", "BreakEdge", breakEdgeMaterial);
            foreach (var bone in view.Men[i].GetComponentsInChildren<Transform>(true)) {
                if (bone.name != "Head" && !bone.name.EndsWith(":Head", System.StringComparison.Ordinal)) continue;
                heads[i]=bone;
                break;
            }
        }
    }
    public void Clear(){
        time=0;pulse.enabled=breath.enabled=answer.enabled=false;
        for(int i=0;i<fire.Length;i++)fire[i].enabled=broken[i].enabled=breakEdge[i].enabled=false;
    }
    public void Dispose(){
        Object.Destroy(material);
        Object.Destroy(breakEdgeMaterial);
    }
    void Draw(MeshRenderer r,bool show,Vector3 pos,float speed,float scale,Color color,bool flames=false){
        r.enabled=show;
        if(!show)return;
        Paint(r,pos,Quaternion.Euler(0,time*speed,0),scale,color,flames);
    }
    void Paint(MeshRenderer r, Vector3 pos, Quaternion rotation, float scale, Color color, bool flames = false){
        r.transform.SetPositionAndRotation(pos,rotation);
        r.transform.localScale=Vector3.one*scale;
        props.SetColor("_Tone",color);props.SetFloat("_Clock",time);props.SetFloat("_Fire",flames?1:0);
        r.SetPropertyBlock(props);
    }
    void DrawBreak(int slot, Transform actor, bool show){
        var ring = broken[slot];
        var edge = breakEdge[slot];
        ring.enabled = edge.enabled = show;
        if (!show) return;

        var head = heads[slot];
        float lift = head ? BreakLift[slot] : 1.84f;
        Vector3 anchor = (head ? head.position : actor.position) + Vector3.up * (lift * actor.lossyScale.y);
        var rotation = BreakTilt * Quaternion.Euler(0, -195 * time, 0);
        Paint(edge, anchor, rotation, .78f, BreakInk);
        Paint(ring, anchor, rotation, .70f, BreakGold);
    }
    public void Frame(Highway h,Transform hero,float dt){
        if(h.Hp<=0 || h.Journey.Finished){Clear();return;}
        if(!view.BagOpen && h.Freeze==0)time+=dt;
        float beat=Mathf.Pow(.5f+.5f*Mathf.Cos(8*time),3);
        Draw(pulse,h.Hp*4<=h.Journey.MaxHp,hero.position,33,1+.14f*beat,new Color(.91f,.027f,.012f,.54f+.44f*beat));
        Draw(breath,h.Energy<23,hero.position,-54,1,new Color(.15f,.95f,.83f,.92f));
        if(owner!=hero){
            owner=hero;hand=null;
            foreach(var bone in hero.GetComponentsInChildren<Transform>(true))
                if(bone.name.EndsWith(":RightHand")){hand=bone;break;}
        }
        Draw(answer,h.CounterFrames()>0,hand?hand.position:hero.position+Vector3.up*.87f+hero.right*.43f,260,1.08f,new Color(1,.76f,.16f,1));
        for(int i=0;i<fire.Length;i++){
            int n=i-fire.Length+h.Foes.Count;
            if(!h.Active || n<0 || h.Foes[n].Hp<=0 || !view.Men[i].gameObject.activeSelf){
                fire[i].enabled=broken[i].enabled=breakEdge[i].enabled=false;continue;
            }
            var foe=h.Foes[n];var actor=view.Men[i];
            Draw(fire[i],foe.Furious,actor.position,64,1,new Color(.77f,.019f,.006f,foe.Tell>0?.53f:.91f),true);
            DrawBreak(i,actor,foe.Stun>10);
        }
    }
 }
}
#endif

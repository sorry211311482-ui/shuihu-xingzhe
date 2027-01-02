#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using Xingzhe.Progression;
using static UnityEngine.Mathf;
using Impact=Xingzhe.Progression.Highway.Impact;

namespace Xingzhe.Arena {
 // World-space, pooled brush meshes. Contacts come only from resolved combat ticks.
 internal sealed class HighwayEffects {
    sealed class Stroke {
        public MeshFilter filter;
        public MeshRenderer renderer;
        public Transform node;
        public Vector3 size,velocity,start;
        public Quaternion rotation;
        public Color tint;
        public float duration,age,mode,spin,growth;
    }
    readonly Stroke[] pool=new Stroke[64];
    readonly Dictionary<string,Mesh> meshes=new Dictionary<string,Mesh>();
    readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
    readonly StateInk ink;
    readonly Transform root;
    readonly Camera camera;
    readonly Material material;
    Highway model;
    int cursor,prevSwing,prevDodge,sequence;
    Vector3 previous;
    float kick;
    static readonly Color Gold=new Color(1,.53f,.105f),Ice=new Color(.32f,.85f,1),Fire=new Color(1,.205f,.037f),
        Clay=new Color(.71f,.53f,.34f),Pearl=new Color(1,.92f,.67f);
    public HighwayEffects(Transform parent,Camera lens){
        root=parent;camera=lens;ink=new StateInk(parent);
        var source=Resources.Load<GameObject>("Wuxia/Brush");
        foreach(var m in source.GetComponentsInChildren<MeshFilter>())meshes[m.name]=m.sharedMesh;
        material=new Material(Resources.Load<Shader>("Wuxia/BrushFX"));
        for(int i=0;i<pool.Length;i++){
            var go=new GameObject("笔触");
            go.transform.SetParent(parent,false);
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;r.enabled=false;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            pool[i]=new Stroke{node=go.transform,renderer=r,filter=go.AddComponent<MeshFilter>()};
        }
    }
    public void Bind(Highway h){
        if(model!=null)model.Contact-=Contact;
        model=h;if(h!=null)h.Contact+=Contact;
        Clear();
    }
    public void Clear(){
        ink.Clear();
        foreach(var s in pool)s.renderer.enabled=false;
        System.Array.Clear(attackers,0,attackers.Length);
        pending=false;kick=0;prevSwing=prevDodge=0;previous=Vector3.zero;
    }
    public void Dispose(){Bind(null);ink.Dispose();Object.Destroy(material);}
    void Paint(string mesh,Vector3 p,Quaternion rot,float radius,Color c,float opacity,float seconds,
        float mode,float growth=0,float spin=0,Vector3 drift=default,float flip=1){
        var s=pool[cursor++%pool.Length];
        s.filter.sharedMesh=meshes[mesh];s.start=p;s.rotation=rot;
        s.size=new Vector3(flip,1,1)*radius;
        s.mode=mode;s.growth=growth;s.spin=spin;s.velocity=drift;
        s.age=0;s.duration=seconds;c.a=opacity;s.tint=c;s.renderer.enabled=true;
    }
    Quaternion Face(float a)=>camera.transform.rotation*Quaternion.Euler(0,0,a);
    void Dust(Vector3 p,float size,Vector3 drift){
        Paint("Dust",p+Vector3.up*.13f,Face(0),size,Clay,.31f,.44f,3,.71f,6,drift+Vector3.up*.47f);
    }
    public void Shatter(Vector3 p){
        Dust(p,.87f,Vector3.up*.82f);
        Paint("Sparks",p+Vector3.up*.42f,Face(21),.92f,Clay,.95f,.28f,1,.86f,5);
    }
    bool pending;
    Impact blocked;
    Vector4 guardEvent;
    void Contact(Impact kind,float x,float z,float dx,float dz){
        if(kind==Impact.Parry||kind==Impact.Guard){
            pending=true;blocked=kind;guardEvent=new Vector4(x,z,dx,dz);return;
        }
        Emit(kind,x,z,dx,dz,null);
    }
    public void ResolveGuard(Transform tool,Transform[] opponents){
        if(!pending)return;
        pending=false;
        var v=guardEvent;
        Vector3? anchor=null;
        if(tool){
            var origin=root.position+new Vector3(v.x,1.25f,v.y);
            var direction=new Vector3(v.z,0,v.w).normalized;
            float best=float.PositiveInfinity;
            float lo=model.Journey.Staff?-.62f:.05f;
            float hi=model.Journey.Staff?1.24f:model.Journey.Saber?.94f:.55f;
            foreach(var other in opponents){
                if(!other.gameObject.activeInHierarchy)continue;
                var axis=other.up;
                float limit=other.name.StartsWith("Cudgel")?1.27f:.98f;
                float side=1-Vector3.Dot((other.position-origin).normalized,direction);
                for(int i=0;i<=32;i++){
                    var p=tool.position+tool.up*Lerp(lo,hi,i/32f);
                    var q=other.position+axis*Clamp(Vector3.Dot(p-other.position,axis),0,limit);
                    float score=(p-q).sqrMagnitude+side*2;
                    if(score<best){anchor=p;best=score;}
                }
            }
        }
        Emit(blocked,v.x,v.y,v.z,v.w,anchor);
    }
    void Emit(Impact kind,float x,float z,float dx,float dz,Vector3? anchor){
        bool block=kind==Impact.Parry||kind==Impact.Guard;
        bool heavy=kind==Impact.Heavy||kind==Impact.Counter;
        bool hurt=kind==Impact.Hurt;
        var dir=new Vector3(dx,0,dz).normalized;
        var p=root.position+new Vector3(x,block?1.27f:1.08f,z)+dir*(block?.52f:hurt?.16f:-.19f);
        if(anchor.HasValue)p=anchor.Value;else p-=camera.transform.forward*.26f;
        var tone=kind==Impact.Parry?Ice:hurt?Fire:kind==Impact.Counter?Pearl:Gold;
        float size=heavy?1.31f:kind==Impact.Parry?1.17f:block?.96f:.81f;
        float angle=(++sequence*137)%360;
        kick=Max(kick,heavy?.071f:block?.04f:.023f);
        Paint("Flare",p,Face(0),size*.79f,tone,.86f,.155f,2,.21f);
        Paint("Flash",p,Face(angle),size*.63f,tone,.96f,.115f,1,.53f,8);
        Paint("Streak",p,Face(block?16:angle%84-42),size*.93f,Pearl,.83f,.127f,1,.41f);
        Paint("Sparks",p,Face(angle),size*1.34f,tone,1,.32f,1,.87f,7,dir*.85f+Vector3.down*.61f);
        if(block||heavy){
            Paint("Sparks",p,Face(angle+45),size*.96f,Pearl,.95f,.225f,1,.77f,-6);
            Paint("Halo",p,Face(angle),size*.72f,tone,.8f,.205f,1,.8f,21);
        }
        if(!block)Dust(new Vector3(p.x,root.position.y,p.z),heavy?.84f:.43f,dir*1.43f);
    }
    readonly Highway.Foe[] attackers=new Highway.Foe[3];
    public void Opponent(int slot,Highway.Foe foe,Transform man,Transform weapon,Transform wrist){
        float warn=foe.Tell>0?SmoothStep(0,1,1-foe.Tell/(float)foe.Windup):0;
        float cut=foe.Strike>0?1-foe.Strike/12f:0;
        float reach=foe.Kind==1?1.89f:foe.Kind==2?1.65f:1.47f;
        bool release=foe.Tell>0 && foe.Tell<=5;
        if(release && attackers[slot]!=foe){
            attackers[slot]=foe;
            Paint("Sweep",man.position+Vector3.up*1.17f+man.forward*.12f,
                man.rotation*Quaternion.Euler(0,0,-23),reach,Fire,.71f,.19f,0,.1f);
        }
        if(foe.Tell==0 || foe.Tell>5)attackers[slot]=null;
        float drive=release?SmoothStep(0,1,1-foe.Tell/6f):0;
        float yaw=foe.Strike>0?54*Sin(PI*cut):-61*warn*(1-drive);
        float pitch=foe.Strike>0?Lerp(92,32,SmoothStep(0,1,cut)):Lerp(32-47*warn,92,drive);
        weapon.SetPositionAndRotation(wrist.position,man.rotation*Quaternion.Euler(0,yaw,0)*Quaternion.Euler(pitch,0,0));
    }
    public void Frame(Transform hero,float dt){
        ink.Frame(model,hero,dt);
        var h=model;
        if(h.Swing>0 && h.Phase>=h.Move.Impact-5 && (prevSwing>h.Move.Duration-h.Move.Impact+5 || prevSwing<h.Swing || prevSwing==0)){
            bool blade=h.Journey.Blade,staff=h.Journey.Staff;
            float side=h.Combo==2?-1:1;
            var rot=hero.rotation*Quaternion.Euler(0,0,side*(h.Combo==3?24:-13));
            float size=staff?1.78f:blade?1.47f:.91f;
            var p=hero.position+Vector3.up*1.08f+hero.forward*.16f;
            Paint("Sweep",p,rot,size,blade?Ice:staff?Gold:Pearl,blade?.87f:staff?.69f:.41f,.245f,0,.11f,0,hero.forward*.38f,side);
            if(h.Combo==3||h.Riposte)Dust(hero.position,.55f,-hero.forward);
        }
        if(h.Evade>0 && (prevDodge==0||h.Evade>prevDodge))Dust(hero.position,.82f,-hero.forward*.66f);
        if(h.Evade>0 && Vector3.Distance(previous,hero.position)>.58f){
            previous=hero.position;Dust(previous,.43f,Vector3.zero);
        }
        prevSwing=h.Swing;prevDodge=h.Evade;
        if(Abs(kick)>.001f){
            camera.transform.position+=camera.transform.right*kick+camera.transform.up*Abs(kick)*.54f;
            kick*=-Exp(-20*dt);
        }
        foreach(var s in pool){
            if(!s.renderer.enabled)continue;
            float t=s.age/s.duration;
            if(t>=1){s.renderer.enabled=false;continue;}
            s.node.SetPositionAndRotation(s.start+s.velocity*s.age-(s.filter.sharedMesh==meshes["Sparks"]?Vector3.up*(3.9f*s.age*s.age):Vector3.zero),s.rotation*Quaternion.Euler(0,0,s.spin*t));
            s.node.localScale=s.size*(1-s.growth*(1-t)*(1-t));
            var c=s.tint;c.a*=1-SmoothStep(0,1,InverseLerp(s.mode==0?.56f:.11f,1,t));
            props.SetColor("_Tone",c);props.SetFloat("_Mode",s.mode);props.SetFloat("_Life",t);
            s.renderer.SetPropertyBlock(props);
            s.age+=dt;
        }
    }
 }
}
#endif

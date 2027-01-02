#if UNITY_5_3_OR_NEWER
using UnityEngine;
using Xingzhe.Progression;
namespace Xingzhe.Arena
{
    // Short non-musical transients generated once. No streaming or external assets.
    public sealed class ImpactAudio:MonoBehaviour
    {
        AudioSource source;
        readonly AudioClip[] clips=new AudioClip[6];
        Highway model;
        public void Bind(Highway next){
            if(model!=null)model.Contact-=Play;
            model=next;
            if(next==null)return;
            if(!source){
                source=gameObject.AddComponent<AudioSource>();source.playOnAwake=false;
                for(int i=0;i<clips.Length;i++)clips[i]=Make(i);
            }
            model.Contact+=Play;
        }
        static AudioClip Make(int kind){
            const int rate=24000;
            var samples=new float[8400];
            var random=new System.Random(83+kind);
            float low=0;
            for(int i=0;i<samples.Length;i++){
                float t=(float)i/rate;
                float noise=(float)random.NextDouble()*2-1;
                low+=.24f*(noise-low);
                float bass=Mathf.Sin(6.283f*t*(76+89*Mathf.Exp(-35*t)));
                float ring=Mathf.Sin(t*9571)+.55f*Mathf.Sin(t*17037);
                float body=(bass*.48f+low)*Mathf.Exp(-28*t);
                float edge=(noise-low)*Mathf.Exp(-64*t);
                float steel=ring*Mathf.Exp(-17*t);
                float value=kind==0?body+.4f*edge:kind==1?.52f*body+.68f*edge+.24f*steel:
                    kind==2?.75f*body+.55f*Mathf.Sin(t*2450)*Mathf.Exp(-48*t):
                    kind==3?.53f*steel+.54f*edge:kind==4?.84f*body+.23f*steel:body+.5f*edge;
                samples[i]=Mathf.Clamp(value,-1,1)*Mathf.Min(1,t*1600);
            }
            var clip=AudioClip.Create("交锋"+kind,samples.Length,1,rate,false);
            clip.SetData(samples,0);return clip;
        }
        void Play(Highway.Impact kind,float x,float z,float dx,float dz){
            int index=kind==Highway.Impact.Parry?3:kind==Highway.Impact.Guard?4:kind==Highway.Impact.Hurt?5:model.Journey.Slot;
            source.pitch=kind==Highway.Impact.Heavy?.79f:kind==Highway.Impact.Counter?.86f:1;
            source.PlayOneShot(clips[index],.53f);
        }
        void OnDestroy(){Bind(null);foreach(var clip in clips)if(clip)Destroy(clip);}
    }
}
#endif

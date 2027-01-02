#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.UI;
using Xingzhe.Progression;
namespace Xingzhe.Arena
{
    public sealed partial class HighwayView
    {
        static readonly Color Gilt=new Color(.95f,.78f,.48f);
        static readonly Color Ink=new Color(.055f,.034f,.024f,.8f);
        static readonly Color Red=new Color(.79f,.16f,.105f);
        static readonly Color Fire=new Color(1,.35f,.12f);
        static readonly Color PostureGold=new Color(.99f,.72f,.31f);
        static readonly Color BrokenBlue=new Color(.58f,.9f,1);
        static readonly Color PostureEdge=new Color(.49f,.36f,.23f,.88f);
        class Gauge
        {
            public Image fill,scar;
            public object owner;
            public void Show(object actor,float fraction,Color tint){
                var line=fill.rectTransform;
                var trail=scar.rectTransform;
                float previous=ReferenceEquals(actor,owner)?trail.localScale.x:fraction;
                owner=actor;
                fill.color=tint;
                line.localScale=new Vector3(fraction,1,1);
                trail.localScale=new Vector3(Mathf.MoveTowards(Mathf.Max(previous,fraction),fraction,Time.deltaTime*.36f),1,1);
            }
        }
        class Tag
        {
            public RectTransform root;
            public Text caption;
            public Gauge hp;
            public RectTransform track;
        }
        Tag[] tags=new Tag[3];
        RectTransform bossPlate;
        Text bossName,bossAction,bossHp,heroName,heroAction,heroHp,heroEnergy;
        Gauge bossGauge,heroGauge,stamina;
        Text bossPostureLabel;
        Image bossPostureTrack,bossPostureFill;
        Image Paint(Transform parent,float x,float y,float w,float height,Color color){
            var r=Box("纹",new Vector2(.5f,.5f),new Vector2(w,height),parent);
            r.anchoredPosition=new Vector2(x,y);
            var img=r.gameObject.AddComponent<Image>();img.color=color;img.raycastTarget=false;
            return img;
        }
        Text Caption(Transform parent,float x,float y,float width,int size,TextAnchor align=TextAnchor.MiddleCenter){
            var t=Label(.5f,.5f,size,width);t.transform.SetParent(parent,false);
            t.rectTransform.anchoredPosition=new Vector2(x,y);
            t.rectTransform.sizeDelta=new Vector2(width,size+12);
            t.alignment=align;return t;
        }
        Gauge Meter(Transform parent,float x,float y,float w,float height,bool ornate=false){
            Paint(parent,x,y,w+4,height+4,new Color(.68f,.53f,.33f,.92f));
            Paint(parent,x,y,w+2,height+2,Ink);
            Image Line(Color color){
                var img=Paint(parent,x-w/2,y,w,height,color);
                img.rectTransform.pivot=new Vector2(0,.5f);
                return img;
            }
            var g=new Gauge{scar=Line(Gilt),fill=Line(Red)};
            if(ornate){
                Paint(parent,x,y+height/2-1,w,2,new Color(1,.88f,.62f,.28f));
                for(int i=-1;i<=1;i++)Paint(parent,x+w*.25f*i,y,1,height,new Color(.16f,.06f,.02f,.65f));
                foreach(int side in new[]{-1,1}){
                    float end=x+side*(w/2+7);
                    Paint(parent,end,y,12,12,Gilt).rectTransform.localRotation=Quaternion.Euler(0,0,45);
                    Paint(parent,end,y,8,8,Ink).rectTransform.localRotation=Quaternion.Euler(0,0,45);
                    Paint(parent,end+side*17,y,19,1,Gilt);
                }
            }
            return g;
        }
        void BuildVitals(){
            var hero=Box("武松",new Vector2(.137f,.91f),new Vector2(282,94));
            Paint(hero,0,0,282,94,Ink);
            Paint(hero,-140,0,2,94,Gilt);
            heroName=Caption(hero,-34,27,190,15,TextAnchor.MiddleLeft);
            heroAction=Caption(hero,87,27,80,16,TextAnchor.MiddleRight);
            heroHp=Caption(hero,-85,0,85,14,TextAnchor.MiddleLeft);
            heroEnergy=Caption(hero,-85,-24,85,14,TextAnchor.MiddleLeft);
            heroGauge=Meter(hero,41,0,169,8);
            stamina=Meter(hero,41,-24,169,5);
            bossPlate=Box("头目",new Vector2(.5f,.89f),new Vector2(532,86));
            Paint(bossPlate,0,3,530,76,new Color(.055f,.027f,.016f,.68f));
            bossName=Caption(bossPlate,0,21,230,24);
            bossHp=Caption(bossPlate,177,21,128,17,TextAnchor.MiddleRight);
            bossAction=Caption(bossPlate,-177,21,128,17,TextAnchor.MiddleLeft);
            bossGauge=Meter(bossPlate,0,-6,476,11,true);
            bossGauge.fill.name="石横血量填充";
            bossPostureLabel=Caption(bossPlate,-195,-23,90,13,TextAnchor.MiddleLeft);
            bossPostureTrack=Paint(bossPlate,46,-23,386,7,PostureEdge);
            bossPostureTrack.name="石横架势条";
            Paint(bossPostureTrack.transform,0,0,382,3,Ink);
            bossPostureFill=Paint(bossPostureTrack.transform,-191,0,382,3,PostureGold);
            bossPostureFill.name="石横架势填充";
            bossPostureFill.rectTransform.pivot=new Vector2(0,.5f);
            bossPlate.gameObject.SetActive(false);
            for(int i=0;i<tags.Length;i++){
                var tag=tags[i]=new Tag();
                tag.root=Box("敌情",Vector2.zero,new Vector2(146,36));
                Paint(tag.root,0,3,146,30,new Color(.05f,.03f,.02f,.7f));
                tag.caption=Caption(tag.root,0,5,146,15);
                tag.track=Box("血线",new Vector2(.5f,.5f),new Vector2(146,36),tag.root);
                tag.hp=Meter(tag.track,0,-11,134,4);
                tag.root.gameObject.SetActive(false);
            }
        }
        static Color Hint(Highway.Foe f)=>f.Tell>0?(f.Tell<=12?Color.yellow:new Color(1,.56f,.36f)):
            f.Stun>0?BrokenBlue:Gilt;
        void DrawVitals(){
            var j=h.Journey;var self=RoadStatus.Hero(h);
            heroName.text=$"武松 Lv.{j.Level}  {j.Weapon(j.Slot)}  阅历{j.Xp}";
            heroAction.text=self.Action;
            heroAction.color=h.Hurt>0?Fire:h.CounterFrames()>0?Color.yellow:Gilt;
            heroHp.text=$"血  {self.Hp}/{self.Max}";
            heroEnergy.text=$"力  {h.Energy}/100";
            heroGauge.Show(h,self.Fraction,self.Fraction<.25f?Fire:Red);
            stamina.Show(h,h.Energy/100f,h.Energy<23?Fire:Gilt);
            var b=RoadStatus.Boss(h);
            bossPlate.gameObject.SetActive(b!=null);
            if(b!=null){
                var state=RoadStatus.Enemy(b);
                bossName.text=state.Rage?"拦路虎 · 石横  狂怒":"拦路虎 · 石横";
                bossName.color=state.Rage?Fire:Gilt;
                bossAction.text=state.Action;bossAction.color=Hint(b);
                bossHp.text=$"{state.Hp} / {state.Max}";
                bossGauge.Show(b,state.Fraction,state.Rage?Fire:Red);
                bossPostureFill.rectTransform.localScale=new Vector3(b.Posture/b.MaxPosture,1,1);
                bossPostureTrack.color=b.PostureBroken?BrokenBlue:PostureEdge;
                bossPostureLabel.color=b.PostureBroken?BrokenBlue:b.CanBreakPosture?PostureGold:Gilt;
                bossPostureLabel.text=b.PostureBroken?"架势已破":b.CanBreakPosture?"架势":"架势待恢复";
                title.text=$"驿院   {h.Wave+1} / {h.Waves}";
            }
            title.rectTransform.anchorMax=title.rectTransform.anchorMin=b!=null?new Vector2(.89f,.93f):new Vector2(.55f,.93f);
            float aspect=Mathf.Max(.1f,lens.aspect);
            float width=Mathf.Max(1280,720*aspect),height=width/aspect;
            layout.Begin(width,height,146,36);
            for(int i=0;i<tags.Length;i++){
                int k=i-(3-h.Foes.Count);
                if(!h.Active||h.Hp<=0||k<0||h.Foes[k].Hp<=0)tags[i].root.gameObject.SetActive(false);
            }
            if(!h.Active||h.Hp<=0)return;
            for(int order=0;order<3;order++)
            for(int i=0;i<tags.Length;i++){
                int index=i-(3-h.Foes.Count);
                if(index<0)continue;
                var tag=tags[i];
                var f=h.Foes[index];if(f.Hp<=0)continue;
                bool boss=f.Kind==2,locked=h.Locked==f;
                if(order!=(locked?0:f.Tell>0?1:2))continue;
                if(boss&&!locked&&f.Tell==0){tag.root.gameObject.SetActive(false);continue;}
                var pos=lens.WorldToViewportPoint(Men[i].position+Vector3.up*2.22f);
                if(!layout.Place(pos.x,pos.y,pos.z,out float x,out float y)){tag.root.gameObject.SetActive(false);continue;}
                tag.root.anchorMin=tag.root.anchorMax=new Vector2(x/width,y/height);
                tag.root.anchoredPosition=Vector2.zero;
                tag.root.gameObject.SetActive(true);
                tag.track.gameObject.SetActive(!boss);
                var foe=RoadStatus.Enemy(f);
                string who=boss?"石横":f.Kind==1?"棍手":"刀客";
                tag.caption.text=(locked?"◆ ":"")+who+"  "+foe.Action;
                tag.caption.color=f.Tell>0||f.Stun>0||locked?Hint(f):Color.white;

                tag.hp.Show(f,foe.Fraction,locked?Fire:Red);
            }
        }
        readonly BadgeLayout layout=new BadgeLayout();
    }
}
#endif

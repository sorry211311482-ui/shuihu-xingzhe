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
        const float BadgeWidth = 146;
        const float BadgeHeight = 36;
        Tag[] tags=new Tag[BadgeLayout.Capacity];
        RectTransform bossPlate;
        Text bossName,bossAction,bossHp,heroName,heroAction,heroHp,heroEnergy;
        Gauge bossGauge,heroGauge,stamina;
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
            Paint(bossPlate,0,12,530,58,new Color(.055f,.027f,.016f,.68f));
            bossName=Caption(bossPlate,0,21,230,24);
            bossHp=Caption(bossPlate,177,21,128,17,TextAnchor.MiddleRight);
            bossAction=Caption(bossPlate,-177,21,128,17,TextAnchor.MiddleLeft);
            bossGauge=Meter(bossPlate,0,-6,476,11,true);
            bossPlate.gameObject.SetActive(false);
            for(int i=0;i<tags.Length;i++){
                var tag=tags[i]=new Tag();
                tag.root=Box("敌情",Vector2.zero,new Vector2(BadgeWidth,BadgeHeight));
                Paint(tag.root,0,3,BadgeWidth,30,new Color(.05f,.03f,.02f,.7f));
                tag.caption=Caption(tag.root,0,5,BadgeWidth,15);
                tag.track=Box("血线",new Vector2(.5f,.5f),new Vector2(BadgeWidth,BadgeHeight),tag.root);
                tag.hp=Meter(tag.track,0,-11,134,4);
                tag.root.gameObject.SetActive(false);
            }
        }
        static Color Hint(Highway.Foe f)=>f.Tell>0?(f.Tell<=12?Color.yellow:new Color(1,.56f,.36f)):
            f.Stun>0?new Color(.58f,.9f,1):Gilt;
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
                title.text=$"驿院   {h.Wave+1} / {h.Waves}";
            }
            title.rectTransform.anchorMax=title.rectTransform.anchorMin=b!=null?new Vector2(.89f,.93f):new Vector2(.55f,.93f);
            DrawBadges();
        }

        void DrawBadges()
        {
            float aspect = Mathf.Max(.1f, lens.aspect);
            float width = Mathf.Max(1280, 720 * aspect);
            float height = width / aspect;
            layout.Begin(width, height, BadgeWidth, BadgeHeight, Time.deltaTime);

            int first = tags.Length - h.Foes.Count;
            if (h.Active && h.Hp > 0)
            {
                for (int slot = Mathf.Max(0, first); slot < tags.Length; slot++)
                {
                    var foe = h.Foes[slot - first];
                    bool locked = h.Locked == foe;
                    if (foe.Hp <= 0 || (foe.Kind == 2 && !locked && foe.Tell == 0))
                        continue;

                    var head = lens.WorldToViewportPoint(Men[slot].position + Vector3.up * 2.22f);
                    if (!ClampVisibleBadge(Men[slot], ref head)) continue;
                    var priority = locked ? BadgeLayout.Priority.Locked :
                        foe.Tell > 0 ? BadgeLayout.Priority.Attacking : BadgeLayout.Priority.Normal;
                    layout.Submit(slot, foe, head.x, head.y, head.z, priority);
                }
            }

            layout.Resolve();
            for (int slot = 0; slot < tags.Length; slot++)
            {
                var tag = tags[slot];
                bool visible = layout.TryGetPosition(slot, out float x, out float y);
                if (tag.root.gameObject.activeSelf != visible)
                    tag.root.gameObject.SetActive(visible);
                if (!visible)
                    continue;

                var foe = h.Foes[slot - first];
                bool boss = foe.Kind == 2;
                bool locked = h.Locked == foe;
                tag.root.anchorMin = tag.root.anchorMax = new Vector2(x / width, y / height);
                tag.root.anchoredPosition = Vector2.zero;
                tag.track.gameObject.SetActive(!boss);
                var status = RoadStatus.Enemy(foe);
                string who = boss ? "石横" : foe.Kind == 1 ? "棍手" : "刀客";
                tag.caption.text = (locked ? "◆ " : "") + who + "  " + status.Action;
                tag.caption.color = foe.Tell > 0 || foe.Stun > 0 || locked ? Hint(foe) : Color.white;
                tag.hp.Show(foe, status.Fraction, locked ? Fire : Red);
            }
        }

        bool ClampVisibleBadge(Transform actor, ref Vector3 head)
        {
            if (head.z <= lens.nearClipPlane) return false;
            if (head.x >= 0 && head.x <= 1 && head.y >= 0 && head.y <= 1) return true;

            // An offscreen head can still belong to a fighter whose body crosses the edge.
            var middle = actor.position + Vector3.up * 1.18f;
            var lower = middle - Vector3.up * .96f;
            var upper = middle + Vector3.up * .96f;
            var shoulder = lens.transform.right * .48f;
            var a = lens.WorldToViewportPoint(lower - shoulder);
            var b = lens.WorldToViewportPoint(lower + shoulder);
            var c = lens.WorldToViewportPoint(upper - shoulder);
            var d = lens.WorldToViewportPoint(upper + shoulder);
            if (Mathf.Min(Mathf.Min(a.z, b.z), Mathf.Min(c.z, d.z)) <= lens.nearClipPlane) return false;

            float minX = Mathf.Min(Mathf.Min(a.x, b.x), Mathf.Min(c.x, d.x));
            float maxX = Mathf.Max(Mathf.Max(a.x, b.x), Mathf.Max(c.x, d.x));
            float minY = Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y));
            float maxY = Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y));
            if (maxX <= 0 || minX >= 1 || maxY <= 0 || minY >= 1) return false;

            head.x = Mathf.Clamp01(head.x);
            head.y = Mathf.Clamp01(head.y);
            return true;
        }

        void ResetBadgeLayout()
        {
            layout.Reset();
            foreach (var tag in tags)
            {
                if (tag == null)
                    continue;
                tag.root.gameObject.SetActive(false);
                tag.hp.owner = null;
            }
        }

        readonly BadgeLayout layout=new BadgeLayout();
    }
}
#endif

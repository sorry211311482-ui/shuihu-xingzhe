#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.UI;
using Xingzhe.Progression;
namespace Xingzhe.Arena
{
    [DefaultExecutionOrder(900)]
    public sealed partial class HighwayView:MonoBehaviour
    {
        public Transform[] Men, Weapons, Drops, Gates, Breakables;
        public Transform[] KnockbackJars=System.Array.Empty<Transform>();
        public Transform Sign,Rope,Sabre;
        public bool SaveWarning;
        JingyanggangDriver d;
        Highway h;
        RoadPose player;
        ArmsPose arms;
        Transform longPole;
        RoadPose[] poses;
        Transform[] hands;
        Transform hand;
        Text title,tip,feedback,keys,speech;
        RoadDebris[] fragments;
        SceneryJar[] jars;
        // Include shoulder contact with jars just outside the enemy movement boundary.
        const float FoeImpactRadius=.6f;
        sealed class SceneryJar
        {
            public readonly Transform Prop;
            public readonly Vector2 Center;
            public readonly float Radius;
            public RoadDebris Debris;

            public SceneryJar(Transform prop)
            {
                Prop=prop;
                var bounds=new Bounds(prop.position,Vector3.zero);
                foreach(var renderer in prop.GetComponentsInChildren<MeshRenderer>())bounds.Encapsulate(renderer.bounds);
                Center=new Vector2(bounds.center.x,bounds.center.z);
                Radius=Mathf.Max(bounds.extents.x,bounds.extents.z)+FoeImpactRadius;
            }
        }
        HighwayEffects fx;
        ImpactAudio sounds;
        int contacts;
        void OnDisable(){StopSpeech();ResetCharacterAnimation();}
        void OnDestroy()
        {
            if(h!=null)h.FoeKnockedBack-=ShatterJar;
            fx?.Dispose();
            ReleaseCharacterAnimation();
        }
        Camera lens;
        Font font;
        Transform panel;
        string message;
        float expiry,clock;
        bool cart,ledger,loose;
        Vector3 cameraAt,last;
        Quaternion cameraRot;
        public Vector3 World(float x,float z)=>transform.position+new Vector3(x,0,z);
        static Transform Wrist(Transform root)
        {
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
                if(t.name.EndsWith(":RightHand"))return t;
            return null;
        }
        public void Begin(JingyanggangDriver driver,Highway game,Font type)
        {
            if(h!=null)h.FoeKnockedBack-=ShatterJar;
            d=driver;h=game;font=type;lens=d.View.GetComponent<Camera>();
            var atmosphere = GetComponent<Xingzhe.GuandaoAtmosphere.GuandaoAtmosphereController>();
            if (atmosphere)
                atmosphere.Bind(lens, () => h.Active && h.Hp > 0, () =>
                {
                    var weather = CharacterEnvironment?.ReadWeather();
                    if (!weather.HasValue) return null;
                    return (weather.Value.Rain, weather.Value.Wetness, weather.Value.Wind);
                });
            h.FoeKnockedBack+=ShatterJar;
            if(fx==null)fx=new HighwayEffects(transform,lens);
            fx.Bind(game);
            if(!lens.GetComponent<AudioListener>())lens.gameObject.AddComponent<AudioListener>();
            if(!sounds)sounds=gameObject.AddComponent<ImpactAudio>();
            sounds.Bind(game);
            fragments ??= System.Array.ConvertAll(Breakables,b=>new RoadDebris(b));
            jars ??= System.Array.ConvertAll(KnockbackJars,jar=>new SceneryJar(jar));
            contacts=0;
            if(panel==null){
                player=new RoadPose(d.Hero);
                arms=new ArmsPose(d.Hero);
                longPole=Instantiate(Drops[1],transform);
                longPole.name="PlayerPole";
                hand=Wrist(d.Hero);
                poses=System.Array.ConvertAll(Men,t=>new RoadPose(t));
                hands=System.Array.ConvertAll(Men,Wrist);
                BindCharacterAnimation();
                BuildHud();BuildBag();
                BuildSpeechAudio();
            }
            bag.gameObject.SetActive(false);
            cart=ledger=loose=false;
            message="";expiry=clock;
            Sign.localRotation=Quaternion.Euler(0,19,0);
            foreach(var b in Breakables)b.gameObject.SetActive(true);
            ResetActors(restoreJars:true);
            Say("武松   赶在天黑前过了这站。");
        }
        public void Leave()
        {
            RenderSettings.fogDensity=.026f;
            h.FoeKnockedBack-=ShatterJar;
            fx?.Bind(null);sounds.Bind(null);
            arms.Reset();player.Reset();
            d.Hero.rotation=Quaternion.identity;
            d.Staff.localRotation=Quaternion.identity;
            if(d.DaoModel)d.DaoModel.localRotation=Quaternion.identity;
            gameObject.SetActive(false);
        }
        public void ResetActors(bool restoreJars=false)
        {
            StopSpeech();
            fx?.Clear();
            foreach(var piece in fragments)piece.Clear();
            if(restoreJars)foreach(var jar in jars){
                jar.Debris?.Clear();
                jar.Prop.gameObject.SetActive(true);
            }
            last=d.Hero.position=World(h.X,h.Z);
            d.Hero.forward=Vector3.forward;
            cameraAt=last+new Vector3(.65f,2.55f,-4.25f);
            cameraRot=Quaternion.Euler(16,0,0);
            SpawnWave();
            ResetCharacterAnimation();
        }
        void ShatterJar(float fromX,float fromZ,float toX,float toZ)
        {
            var worldStart=World(fromX,fromZ);
            var start=new Vector2(worldStart.x,worldStart.z);
            var travel=new Vector2(toX-fromX,toZ-fromZ);
            float first=travel.magnitude,nearest=float.PositiveInfinity;
            var direction=travel/first;
            var normal=new Vector2(-direction.y,direction.x);
            SceneryJar best=null;
            foreach(var jar in jars){
                if(!jar.Prop.gameObject.activeInHierarchy)continue;
                var offset=jar.Center-start;
                float along=Vector2.Dot(offset,direction);
                if(along<=0)continue;
                float lateral=Vector2.Dot(offset,normal);
                float reach=jar.Radius*jar.Radius-lateral*lateral;
                if(reach<0)continue;
                // The leading edge can make contact even when the center lies beyond the endpoint.
                float entry=Mathf.Max(0,along-Mathf.Sqrt(reach)),distance=offset.sqrMagnitude;
                if(entry>first || (entry==first && distance>=nearest))continue;
                first=entry;nearest=distance;best=jar;
            }
            if(best==null)return;
            var prop=best.Prop;
            best.Debris ??= new RoadDebris(prop);
            best.Debris.Burst(prop,new Vector3(direction.x,0,direction.y));
            fx.Shatter(prop.position+Vector3.up*.22f);
            prop.gameObject.SetActive(false);
        }
        public void SpawnWave()
        {
            for(int i=0;i<Men.Length;i++){
                int index=i-(3-h.Foes.Count);
                bool show=index>=0;
                Men[i].gameObject.SetActive(show);Weapons[i].gameObject.SetActive(show);
                if(show){
                    Men[i].position=World(h.Foes[index].X,h.Foes[index].Z);
                    opponentAnimation?[i]?.ResetMotion();
                }
            }
            for(int i=0;i<2;i++)Gates[i].gameObject.SetActive(h.Journey.Posts<=i);
        }
        void Say(string line){message=line;expiry=clock+2.65f;}
        bool Near(float x,float z,float range=2.4f)=>Highway.Length(h.X-x,h.Z-z)<range;
        int Spot(){
            if(h.Active)return -1;
            if(h.Journey.Available(0)&&Near(0,26,3))return 0;
            if(h.Journey.Available(1)&&Near(0,65,3))return 1;
            if(Near(5.1f,12,3.6f))return 2;
            if(Near(-5.39f,36.7f,3))return 3;
            if(!loose&&Near(3.65f,72,3))return 4;
            if(h.Z>=76)return 5;
            return -1;
        }
        static readonly string[] prompts={"拾取雁翎刀 · 替换猎刀","拾取长棍 · 纳入哨棒栏","查看车辕","翻阅账簿","松绳放行","继续赶赴东京"};
        public bool Interact()
        {
            int spot=Spot();
            switch(spot){
                case 0:case 1:
                    if(!h.Journey.Collect(spot))return false;
                    if(spot==0 && !h.Journey.Blade)h.Journey.EquipBlade();
                    if(spot==1 && !h.Journey.Staff)h.Journey.EquipStaff();
                    Say(spot==0?"已装备雁翎刀":"已装备长棍");return true;
                case 2:cart=true;Say("武松   背面还写着官驿……林子里那根棍子露出来了。");break;
                case 3:ledger=true;Say(cart?"账簿   一声报客，一声接应。独行公人一名，钱未收。":"账簿   倒车处敲梆，林中回梆。独行公人一名，钱未收。");break;
                case 4:loose=true;Sign.Rotate(0,180,0);Say("赶车人   官爷，前头还收钱么？    武松   走你的。往后也不收。");break;
            }
            return false;
        }
        RectTransform Box(string label,Vector2 at,Vector2 size,Transform parent=null)
        {
            var rect=new GameObject(label,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent?parent:panel,false);rect.anchorMin=rect.anchorMax=at;
            rect.sizeDelta=size;rect.anchoredPosition=Vector2.zero;
            return rect;
        }
        Text Label(float x,float y,int size,float width=900)
        {
            var t=Box("字",new Vector2(x,y),new Vector2(width,78)).gameObject.AddComponent<Text>();
            t.font=font;t.fontSize=size;t.alignment=TextAnchor.MiddleCenter;
            t.color=new Color(1,.94f,.78f);t.raycastTarget=false;
            var outline=t.gameObject.AddComponent<Outline>();outline.effectColor=new Color(.07f,.03f,.01f,.95f);
            outline.effectDistance=new Vector2(1.3f,-1.3f);return t;
        }
        void BuildHud()
        {
            var canvas=new GameObject("官道",typeof(RectTransform)).AddComponent<Canvas>();
            panel=canvas.transform;panel.SetParent(transform,false);
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=lens;canvas.planeDistance=lens.nearClipPlane+.14f;
            var scale=canvas.gameObject.AddComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1280,720);
            scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            BuildVitals();
            Box("键位",new Vector2(.5f,.058f),new Vector2(758,34)).gameObject.AddComponent<Image>().color=new Color(.08f,.056f,.042f,.68f);
            title=Label(.52f,.924f,23,560);feedback=Label(.5f,.305f,23);
            speech=Label(.5f,.218f,23,660);
            speech.color=new Color(1f,.84f,.51f);
            tip=Label(.5f,.139f,22);keys=Label(.5f,.058f,16,1210);
        }
        void RefreshHud()
        {
            var j=h.Journey;
            title.text=h.Active?(j.Posts==0?"官道  ·  击退拦路人":h.Wave<2?"驿院  ·  击退守卫":h.Foes[0].Hp>0?"驿院  ·  击败头目与随从":"驿院  ·  清掉余贼"):
                j.Posts==0?"官道  ·  查探翻车处":j.Posts==1?"前往驿院  ·  左侧驿站可查账":"沿官道出站  ·  赴东京";
            if(h.Active)title.text+=$"    {h.Wave+1} / {h.Waves}";
            int spot=Spot();
            tip.text=spot>=0?"E / A    "+prompts[spot]+(clock<expiry?"\n"+message:""):clock<expiry?message:
                h.Active?"见红字防守，金字时格挡可反击":j.Points>0?"按 B 打开行囊，可强化武器":j.Posts==1&&h.Z<25?"前方路中有雁翎刀，可直接赶路":"";
            RefreshSpeech();
            feedback.text=SaveWarning?"保存失败":h.Flash>0?h.Feedback:h.Swing>0?h.Move.Name:"";
            keys.text="左键 连击    右键 格挡    空格 闪避    Q 锁定    Tab 换目标    C 换武器    B 行囊    E 互动";
            if(h.Hp<=0||j.Finished){
                title.text=j.Finished?"官道已通  ·  赴京途中":"负伤倒地";
                tip.text=j.Finished?"Enter  重练（不存档）      E  整备":"Enter  从检查点再战      E  整备";
                keys.text="";feedback.text=SaveWarning?"保存失败":"";
            }
        }
        void LateUpdate()
        {
            if(h==null)return;
            if(!BagOpen && h.Freeze==0)clock+=Time.deltaTime;
            if(h.Z>64)RenderSettings.fogDensity=Mathf.Lerp(.026f,.074f,Mathf.InverseLerp(64,79,h.Z));
            else RenderSettings.fogDensity=.026f;
            var hero=d.Hero;
            var j=h.Journey;
            bool moving=Vector3.Distance(last,hero.position)>.001f;
            if(last.z<8 && h.Z>=8)Say("梆子响了一声。林子里也响了一声。");
            if(last.z<16 && h.Z>=16 && j.Posts==0)Say("刀客   过路钱，三十文。");
            if(last.z<54 && h.Z>=54 && j.Posts==1)Say("头目   一个人，你们也收不来？");
            if(ledger && j.Posts==2){Say("武松   这笔账，给你勾了。");ledger=false;}
            last=hero.position;
            var move=h.Hurt>0||h.Hp<=0?RoadMove.Hurt:h.Evade>0?RoadMove.Dodge:
                h.Swing>0?(h.Riposte?RoadMove.Counter:h.Combo==1?RoadMove.Jab:h.Combo==2?RoadMove.Cross:RoadMove.Hook):
                h.Blocking?RoadMove.Guard:RoadMove.Ready;
            float f=move==RoadMove.Hurt?19-h.Hurt:move==RoadMove.Dodge?(17-h.Evade)*1.5f:
                h.Swing>0?h.Phase*(h.Riposte?7f:h.Combo==3?10f:h.Combo==2?8f:7f)/h.Move.Impact:8;
            if(move!=RoadMove.Ready || (h.Active&&!moving))player.Sample(move,f,clock);
            else player.RestoreWrists();
            Sabre.gameObject.SetActive(j.Blade&&j.Saber);
            if(d.DaoModel)d.DaoModel.gameObject.SetActive(j.Blade&&!j.Saber);
            longPole.gameObject.SetActive(j.Staff);
            d.Staff.gameObject.SetActive(false);
            Transform tool=j.Staff?longPole:j.Saber?Sabre:d.DaoModel;
            if(tool && (j.Blade||j.Staff)){
                if(move==RoadMove.Dodge||move==RoadMove.Hurt)
                    tool.SetPositionAndRotation(hand.position,hero.rotation*Quaternion.Euler(34,0,0));
                else {
                    int id=(j.Staff?4:0)+(h.Blocking||h.Swing>0&&h.Riposte?3:h.Swing>0?h.Combo-1:0);
                    float frame=h.Swing>0?h.Phase:h.Blocking?Mathf.Min(ArmsPose.Get(id).hit,h.GuardAge):0;
                    arms.Play(id,frame,tool,moving&&h.Swing==0);
                }
            }
            SampleHeroEnvironment(move);
            if(d.BracerModel)d.BracerModel.position=Vector3.Lerp(hand.position,hand.parent.position,.34f);
            bool impact=h.Contacts!=contacts;contacts=h.Contacts;
            for(int k=0;k<Breakables.Length;k++){
                var obj=Breakables[k];
                fragments[k].Step(Time.deltaTime);
                var delta=obj.position-hero.position;
                if(h.Hp>0 && impact && obj.gameObject.activeSelf &&
                   delta.magnitude<j.Reach+.3f && Vector3.Dot(hero.forward,delta.normalized)>h.Move.Cone){
                    fragments[k].Burst(obj,hero.forward);
                    fx.Shatter(obj.position+Vector3.up*.22f);
                    obj.gameObject.SetActive(false);h.Hp=Mathf.Min(j.MaxHp,h.Hp+18);Say("找到干粮   恢复气血");
                }
            }
            foreach(var jar in jars)jar.Debris?.Step(Time.deltaTime);
            for(int i=0;i<2;i++){
                Drops[i].gameObject.SetActive(j.Available(i));
                Drops[i].localRotation=Quaternion.Euler(0,clock*65,65);
            }
            float blend=1-Mathf.Exp(-9*Time.deltaTime);
            Track(hero,blend);
            for(int i=0;i<3;i++){
                int index=i-(3-h.Foes.Count);
                if(index<0||h.Foes[index].Hp==0){
                    Men[i].gameObject.SetActive(false);Weapons[i].gameObject.SetActive(false);continue;
                }
                var foe=h.Foes[index];var man=Men[i];
                var next=World(foe.X,foe.Z);
                bool walking=Vector3.Distance(next,man.position)>.001f;
                man.position=next;
                if((hero.position-next).sqrMagnitude>.001f)man.forward=hero.position-next;
                poses[i].SampleFoe(foe,walking,clock+i);
                SampleFoeEnvironment(i,foe);
                fx.Opponent(i,foe,man,Weapons[i],hands[i]);
            }
            fx.ResolveGuard(j.Staff||j.Blade?tool:null,Weapons);
            fx.Frame(hero,Time.deltaTime);
            footfalls.Advance(animationSeconds);
            RefreshHud();DrawVitals();
            if(BagOpen){tip.text=feedback.text="";}
        }
    }
}
#endif

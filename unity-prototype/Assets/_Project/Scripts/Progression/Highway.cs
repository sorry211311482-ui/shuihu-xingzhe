using System;
using System.Collections.Generic;

namespace Xingzhe.Progression
{
    // Deterministic 60 Hz combat. Distances in metres relative to the road entrance.
    public sealed class Highway
    {
        public const int Count=2;
        public const float First=18,Second=56,Exit=78;
        const string BreakFeedback = "破招";
        public sealed class Foe
        {
            public int Kind,Hp,Max,Tell,Stun,Recover,Strike;
            public float X,Z;
            readonly ShiHengPosture posture;
            public float Posture => posture?.Remaining ?? 0f;
            public float MaxPosture => posture == null ? 0f : ShiHengPosture.Capacity;
            public bool PostureBroken => Hp > 0 && posture?.Broken == true;
            public bool CanBreakPosture => Hp > 0 && posture?.CanBreak == true;
            internal bool StaggerProtected => posture?.StaggerProtected == true;
            public float Reach=>Kind==1 ? 2.9f : Kind==2 ? 2.55f : 2.05f;
            public bool Furious=>Kind==2 && Hp<=Max/2;
            public int Windup=>Kind==2 ? (Furious?34:51) : Kind==1 ? 38 : 32;
            public Foe(int kind,float x,float z)
            {
                Kind=kind; X=x; Z=z;
                Max=Hp=kind==2 ? 520 : kind==1 ? 205 : 165;
                if (kind == 2) posture = new ShiHengPosture();
            }

            internal void DamagePosture(float amount)
            {
                if (Hp <= 0 || posture?.Hit(amount) != true) return;
                Tell = Strike = Recover = 0;
                Stun = ShiHengPosture.BreakTicks;
            }

            internal void StepPosture(float distance) => posture?.Step(Stun > 0,
                distance > ShiHengPosture.DisengageDistance && Tell == 0 && Strike == 0);
        }
        public readonly List<Foe> Foes=new List<Foe>();
        public readonly YangguJourney Journey;
        public int Wave,Freeze;
        public int Waves=>Journey.Posts==0?2:3;
        public int Hp,Energy,Counter,Combo,Swing,Evade,Hurt,Flash,Parry;
        public bool Blocking,Active,Riposte;
        public float X,Z,FaceX,FaceZ;
        public string Feedback => feedback == BreakFeedback && this.CounterFrames() > 0
            ? BreakFeedback + " · 趁势反击"
            : feedback;
        string feedback;
        int lastSlot;
        int turn,gap,chain,buffer,rollLock,regen;
        float rollX,rollZ;
        bool held;
        public Highway(YangguJourney journey)
        {
            if(!journey.Departed)throw new ArgumentException("先领差上路");
            Journey=journey;
            Retry();
        }
        public static float Length(float a,float b)=>(float)Math.Sqrt(a*a+b*b);
        public float Distance(Foe f)=>Length(f.X-X,f.Z-Z);
        public readonly ShiHengSpeech Speech=new ShiHengSpeech();
        public void Retry()
        {
            Speech.Clear();
            X=FaceX=0; FaceZ=1;
            Z=Journey.Posts==0 ? 0 : Journey.Posts==1 ? 37 : 66;
            Hp=Journey.MaxHp; Energy=100; feedback="";
            held=Blocking=Active=Riposte=false;
            GuardAge=0;
            Counter=Combo=Swing=Evade=Hurt=Flash=Parry=turn=chain=buffer=rollLock=regen=0;
            Wave=Freeze=0;
            Locked=null;Foes.Clear();
            if(Journey.Posts==0){
                Foes.Add(new Foe(0,.6f,First+3));
                Foes.Add(new Foe(1,-4.3f,First+4));
            }else if(Journey.Posts==1){
                Foes.Add(new Foe(0,0,Second+5));
                Foes.Add(new Foe(0,3.6f,Second+2));
                Foes.Add(new Foe(1,-4,Second+4));
            }
            gap=42;
        }
        // Isolated preview only. The normal route reaches this spawn after four waves.
        internal void StartShiHengDuel()
        {
            Z = Second;
            Wave = Waves - 2;
            Active = true;
            Reinforce();
            // Keep the actor slots so the view still uses Shi Heng's rig.
            for (int i = 1; i < Foes.Count; i++) Foes[i].Hp = 0;
            Foes[0].Z = Z + 3.2f;
        }
        void Reinforce()
        {
            Wave++;turn=0;gap=60;
            Locked=null;Foes.Clear();
            float z=Math.Min(Z+6,(Journey.Posts==0?First:Second)+8);
            if(Journey.Posts==1 && Wave==2)Foes.Add(new Foe(2,0,z+1));
            Foes.Add(new Foe(0,X>0?-3.9f:3.9f,z));
            Foes.Add(new Foe(1,X>0?4.5f:-4.5f,Math.Max(Z-2,z-5)));
            Hp=Math.Min(Journey.MaxHp,Hp+18);
            Energy=100;
            FeedbackFor(Wave==2?"头目现身":"林中增援");
        }
        public Foe Locked {get; private set;}
        public TechniqueData Move {get; private set;}
        internal int NextCombo=>chain==0 || lastSlot!=Journey.Slot?1:Combo%3+1;
        public int Phase=>Move.Duration-Swing;
        public int GuardAge {get;private set;}
        public int Contacts {get; private set;}
        public void ToggleLock()=>Locked=Active && Locked==null?Nearest():null;
        public void NextTarget(){
            if(!Active)return;
            if(Locked==null){ToggleLock();return;}
            int index=Foes.IndexOf(Locked);
            for(int i=1;i<=Foes.Count;i++){
                var f=Foes[(index+i)%Foes.Count];
                if(f.Hp>0){Locked=f;return;}
            }
            Locked=null;
        }
        public Foe Nearest()
        {
            Foe best=null;float d=float.MaxValue;
            foreach(var f in Foes)if(f.Hp>0 && Distance(f)<d){best=f;d=Distance(f);}
            return best;
        }
        void FeedbackFor(string text){feedback=text;Flash=32;}
        void Spend(int cost){Energy-=cost;regen=34;}
        public enum Impact { Hit, Heavy, Counter, Guard, Parry, Hurt }
        public event Action<Impact,float,float,float,float> Contact;
        internal event Action<float,float,float,float> FoeKnockedBack;
        void Hit()
        {
            bool counter=Riposte;
            Counter=0;
            float center=Journey.Posts==0?First:Second;
            float ClampX(float x)=>Math.Max(-4.8f,Math.Min(4.8f,x));
            float ClampZ(float z)=>Math.Max(center-7.5f,Math.Min(center+8.5f,z));
            foreach(var f in Foes){
                float d=Distance(f);
                if(f.Hp<=0 || d>Journey.Reach+(counter?.8f:.15f) ||
                    (f.X-X)*FaceX+(f.Z-Z)*FaceZ<d*Move.Cone)continue;
                int damage=Journey.Damage+(Combo-1)*6+(counter?34:0);
                if(f.Kind==2 && f.Tell==0 && f.Stun==0 && f.Recover==0 && !counter && Combo!=3)
                    damage/=3;
                Freeze=counter?6:Combo==3?4:2;
                f.Hp=Math.Max(0,f.Hp-damage);
                if(!f.StaggerProtected && (f.Kind!=2 || f.Tell==0 || counter)){
                    f.Stun=counter?44:Combo==3?26:10;
                    f.Tell=0;
                }
                if(!counter && Combo==3)f.DamagePosture(ShiHengPosture.FinisherLoss);
                Contact?.Invoke(counter?Impact.Counter:Combo==3?Impact.Heavy:Impact.Hit,f.X,f.Z,FaceX,FaceZ);
                float push=counter?.7f:Move.Push;
                // Separation can leave a foe outside the bounds for a frame. That correction is not knockback.
                float fromX=ClampX(f.X),fromZ=ClampZ(f.Z);
                f.X=ClampX(f.X+FaceX*push);
                f.Z=ClampZ(f.Z+FaceZ*push);
                if(f.X!=fromX || f.Z!=fromZ)FoeKnockedBack?.Invoke(fromX,fromZ,f.X,f.Z);
                FeedbackFor((counter?(Journey.Slot==0?"铁肘反击":Move.Name):Move.Name+" · "+Combo+" 连击")+"   −"+damage);
            }
        }
        void Resolve(Foe f)
        {
            f.Strike=12; f.Recover=f.Furious?26:f.Kind==2?56:39;
            gap=f.Furious?14:32; turn=(Foes.IndexOf(f)+1)%Foes.Count;
            if(Distance(f)>f.Reach || Evade>0){FeedbackFor("避开");return;}
            if(Blocking && Parry>0){
                Contact?.Invoke(Impact.Parry,X,Z,f.X-X,f.Z-Z);
                Counter=45;
                if(!f.StaggerProtected)f.Stun=52;
                f.DamagePosture(ShiHengPosture.PerfectGuardLoss);
                FeedbackFor(BreakFeedback);return;
            }
            int damage=f.Kind==2?39:f.Kind==1?26:22;
            if(Blocking && Energy>=18){
                Contact?.Invoke(Impact.Guard,X,Z,f.X-X,f.Z-Z);
                Spend(18); damage/=5; FeedbackFor("格挡");
            }else{
                Contact?.Invoke(Impact.Hurt,X,Z,f.X-X,f.Z-Z);
                Hurt=19; Swing=chain=buffer=0; FeedbackFor("受击  −"+damage);
            }
            Hp=Math.Max(0,Hp-damage);
        }
        static void Dec(ref int t){if(t>0)t--;}
        public void Tick(float dx,float dz,bool hit,bool dodge,bool guard)
        {
            bool paused=Freeze>0;
            Simulate(dx,dz,hit,dodge,guard);
            if(!paused || Hp<=0) Speech.Step(this);
        }
        void Simulate(float dx,float dz,bool hit,bool dodge,bool guard)
        {
            if(Hp<=0 || Journey.Finished)return;
            if(Freeze>0){Freeze--;if(hit)buffer=13;return;}
            Dec(ref Counter);Dec(ref Evade);Dec(ref Hurt);Dec(ref Flash);Dec(ref chain);
            Dec(ref rollLock);Dec(ref regen);Dec(ref Parry);Dec(ref buffer);Dec(ref gap);
            if(hit)buffer=13;
            if(!guard)Parry=0;
            if(guard && !held && !Blocking && Energy>=6 && Swing==0 && Hurt==0 && Evade==0){
                Parry=12;Spend(6);
            }
            GuardAge=guard?(held?Math.Min(40,GuardAge+1):0):0;
            held=guard;
            Blocking=guard && Energy>0 && Hurt==0 && Swing==0 && Evade==0;
            if(regen==0 && !Blocking)Energy=Math.Min(100,Energy+1);
            if(dodge && rollLock==0 && Energy>=23 && Hurt==0 && (Swing==0 || Phase>=Move.Cancel)){
                Parry=0;Spend(23);Evade=17;rollLock=39;Swing=buffer=0;Blocking=false;
                rollX=dx;rollZ=dz;
                if(dx*dx+dz*dz<.01f){rollX=-FaceX;rollZ=-FaceZ;}
            }
            if(Locked!=null && Locked.Hp<=0)Locked=Nearest();
            var target=Locked??Nearest();
            if(target!=null && (Active || Distance(target)<5)){
                float dist=Math.Max(.001f,Distance(target));
                if(Swing==0){FaceX=(target.X-X)/dist;FaceZ=(target.Z-Z)/dist;}
            }else if(dx*dx+dz*dz>.01f){FaceX=dx;FaceZ=dz;}
            int next=NextCombo;
            var choice=Counter>0 && Journey.Slot!=0?Journey.CounterMove:Journey.Technique(next);
            if(buffer>0 && (Swing==0 || Phase>=Move.Cancel) && Evade==0 && Hurt==0 && Energy>=choice.Cost && (!Blocking||Counter>0)){
                lastSlot=Journey.Slot;Riposte=Counter>0;
                Combo=Riposte?1:next;Move=choice;Parry=0;
                Swing=Move.Duration;chain=Swing+28;buffer=0;Spend(Move.Cost);Blocking=false;
            }
            float speed=Hurt>0?0:Swing>0?.024f:Blocking?.03f:.067f;
            X+=Evade>0?rollX*.135f:dx*speed;
            Z+=Evade>0?rollZ*.135f:dz*speed;
            float center=Journey.Posts==0?First:Second;
            if(target!=null && (Z>=center-2 || Distance(target)<4 || (hit && Z>=center-6)))Active=true;
            if(Swing>0){
                Swing--;
                if(Phase==Move.Impact){
                    Contacts++;
                    if(Active)Hit();
                    if(Locked!=null && Locked.Hp<=0)Locked=Nearest();
                }
            }
            if(Active){
                if(Nearest()==null){
                    if(Wave+1<Waves){Reinforce();return;}
                    Journey.Secure(Journey.Posts);
                    float oldX=X,oldZ=Z;
                    Retry();
                    X=oldX;Z=oldZ;
                    FeedbackFor("路段肃清   阅历 +50");return;
                }
                Enemies();
            }
            X=Math.Max(-4.65f,Math.Min(4.65f,X));
            Z=Math.Max(Active?center-7:0,Math.Min(Active?center+8:Exit+1,Z));
        }
        void Enemies()
        {
            bool busy=false;
            foreach(var f in Foes){
                if(f.Hp<=0)continue;
                float d=Distance(f);
                if(d<.88f){
                    float k=(.88f-d)/Math.Max(.001f,d);
                    f.X+=(f.X-X)*k;f.Z+=d>.001f?(f.Z-Z)*k:.88f;
                }
                Dec(ref f.Recover);Dec(ref f.Stun);Dec(ref f.Strike);
                f.StepPosture(d);
                if(f.Tell>0){busy=true;if(--f.Tell==0)Resolve(f);}
            }
            if(Hp<=0)return;
            for(int i=0;i<Foes.Count;i++){
                var f=Foes[turn];
                if(f.Hp>0 && f.Recover==0 && f.Stun==0)break;
                turn=(turn+1)%Foes.Count;
            }
            for(int i=0;i<Foes.Count;i++){
                var f=Foes[i];
                if(f.Hp<=0 || f.Tell>0 || f.Recover>0 || f.Stun>0)continue;
                float distance=Distance(f);
                bool lead=i==turn;
                if(lead && distance<=f.Reach-.22f && gap==0 && !busy){
                    f.Tell=f.Windup;busy=true;continue;
                }
                float x=X,z=Z;
                if(!lead){x+=f.Kind==1?-2.7f:2.7f;z+=f.Kind==1?-1.45f:1.6f;}
                float dx=x-f.X,dz=z-f.Z,len=Length(dx,dz);
                if(len>(lead?f.Reach-.48f:.15f)){
                    float s=(lead?.057f:.041f)/len;f.X+=dx*s;f.Z+=dz*s;
                }
                foreach(var other in Foes){
                    if(other==f || other.Hp<=0)continue;
                    float vx=f.X-other.X,vz=f.Z-other.Z,d=Length(vx,vz);
                    if(d>.001f && d<1){f.X+=vx*(1-d)*.5f/d;f.Z+=vz*(1-d)*.5f/d;}
                }
                f.X=Math.Max(-4.8f,Math.Min(4.8f,f.X));
                float center=Journey.Posts==0?First:Second;
                f.Z=Math.Max(center-7.5f,Math.Min(center+8.5f,f.Z));
            }
        }
    }
}

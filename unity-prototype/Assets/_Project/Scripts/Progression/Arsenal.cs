namespace Xingzhe.Progression
{
    public readonly struct TechniqueData
    {
        public readonly string Name;
        public readonly int Impact,Duration,Cost,Cancel;
        public readonly float Cone,Push;
        public TechniqueData(string name,int hit,int end,int cost,float cone,float push,int cancel=0){
            Name=name;Impact=hit;Duration=end;Cost=cost;Cone=cone;Push=push;
            Cancel=cancel==0?hit+6:cancel;
        }
    }
    public sealed partial class YangguJourney
    {
        static readonly TechniqueData[] Moves={
            new TechniqueData("探拳",7,19,8,.56f,.08f),
            new TechniqueData("直拳",9,22,9,.48f,.12f),
            new TechniqueData("摆拳",12,29,13,.02f,.52f),
            new TechniqueData("斜劈",9,26,12,.35f,.14f,18),
            new TechniqueData("回斩",11,29,13,-.08f,.19f,20),
            new TechniqueData("落刃",17,39,17,.62f,.62f,28),
            new TechniqueData("横扫",14,35,15,-.32f,.23f,24),
            new TechniqueData("回扫",16,38,16,-.38f,.25f,27),
            new TechniqueData("突刺",12,33,18,.82f,.94f,23)
        };
        public TechniqueData CounterMove=>Staff?new TechniqueData("架棍反击",9,29,12,.12f,.7f,20):
            new TechniqueData("架刀反击",7,23,10,.25f,.6f,16);
        public int Slot=>Staff?2:Blade?1:0;
        public TechniqueData TechniqueFor(int slot,int combo)=>Moves[slot*3+combo-1];
        public TechniqueData Technique(int combo)=>TechniqueFor(Slot,combo);
        public string Weapon(int slot)=>slot==2?"哨棒":slot==1?(Saber?"雁翎刀":"猎刀"):"拳脚";
        public bool Own(int slot)=>slot==0 || slot==1 && Looted || slot==2 && HasStaff;
        public bool Wear(int slot){
            if(!Own(slot)||Fighting||!Departed||Finished)return false;
            state &= ~(State.Blade|State.Wield);
            if(slot==1)state|=State.Blade;
            if(slot==2)state|=State.Wield;
            return true;
        }
        // One skill point per cleared area. Two ranks per weapon family.
        int ranks;
        static int Weight(int i)=>i==0?1:i==1?3:9;
        public int Rank(int slot)=>ranks/Weight(slot)%3;
        public int Points=>practice?0:Posts-Rank(0)-Rank(1)-Rank(2);
        public bool Improve(int slot){
            if(!Own(slot)||Points<=0||Finished||Rank(slot)>=2)return false;
            ranks+=Weight(slot);return true;
        }
        public int Power(int i)=>(i==2?22:i==1?(Saber?26:18):12)+(Level-1)*2+Rank(i)*4;
        public float Range(int i)=>i==2?2.8f:i==1?2.3f:1.6f;
    }
}

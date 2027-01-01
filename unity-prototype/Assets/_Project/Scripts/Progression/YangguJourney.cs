using System;

namespace Xingzhe.Progression
{
    // Rewards derive from unique milestones, so retries cannot mint XP or items.
    public sealed class YangguJourney
    {
        [Flags] enum State { Tiger=1, Loot=2, Blade=4, Braced=8, Road=16, Post=32, Staff=64, Wield=128, Clue=256 }
        State state;
        int frame, recovery, evade, cooldown;
        public PlayerSaveData Chapters { get; private set; } = new PlayerSaveData();
        bool Has(State flag) => (state & flag) != 0;
        public bool TigerClear => Has(State.Tiger);
        public bool Looted => Has(State.Loot);
        public bool RoadClear => Has(State.Road);
        public bool Blade => Has(State.Blade);
        public bool Braced => Has(State.Braced);
        public int Xp => RoadClear ? 200 : TigerClear ? 100 : 0;
        public int Level => 1 + Xp/100;
        public bool Officer => Has(State.Post);
        public bool KnowsHunter => Has(State.Clue);
        public bool HasStaff => Has(State.Staff);
        public bool Staff => Has(State.Wield);
        public int Durability { get; private set; }
        public bool LongReach => Staff && (!Fighting || Durability>0);
        public int MaxHp => 100 + (Level-1)*10 + (Braced ? 12 : 0);
        public int Damage => (LongReach ? 22 : Blade ? 18 : 12) + (Level-1)*2;
        public float Reach => LongReach ? 2.8f : Blade ? 2.3f : 1.6f;
        public int Hp { get; private set; }
        public int EnemyHp { get; private set; }
        public bool Fighting => Hp > 0 && EnemyHp > 0;
        public int Windup => 48-frame;
        public int Recovery => recovery;
        public bool Dodging => evade>0;

        public bool ClearTiger(bool clue=false)
        {
            if (TigerClear) return false;
            Chapters.CompleteChapter(1);
            state |= State.Tiger;
            if (clue) state |= State.Clue;
            return true;
        }

        public bool AcceptPost()
        {
            if (!TigerClear || Officer) return false;
            state |= State.Post;
            return true;
        }

        public bool ClaimStaff()
        {
            if (!RoadClear || HasStaff || Fighting) return false;
            state |= State.Staff;
            return true;
        }

        public bool EquipStaff() => HasStaff && Toggle(State.Wield);

        public bool TakeLoot()
        {
            if (!Officer || Looted) return false;
            state |= State.Loot;
            return true;
        }

        public bool EquipBlade() => Toggle(State.Blade);
        public bool WearBracers() => Toggle(State.Braced);
        bool Toggle(State item)
        {
            if (!Looted || Fighting) return false;
            if (item==State.Blade) state &= ~State.Wield;
            if (item==State.Wield) state &= ~State.Blade;
            state ^= item;
            return true;
        }

        public bool StartDuel()
        {
            if (!Looted || Fighting) return false;
            Durability = Staff ? 3 : 0;
            Hp = MaxHp;
            EnemyHp = 100;
            frame = recovery = evade = cooldown = 0;
            return true;
        }

        public void Step(float distance, bool attack, bool dodge)
        {
            if (!Fighting) return;
            if (recovery>0) recovery--;
            if (evade>0) evade--;
            if (cooldown>0) cooldown--;
            if (dodge && cooldown==0)
            {
                evade = 12;
                cooldown = 36;
            }
            if (attack && recovery==0 && !Dodging)
            {
                recovery = LongReach ? 34 : Blade ? 30 : 21;
                if (distance<=Reach)
                {
                    EnemyHp = Math.Max(0,EnemyHp-Damage);
                    if (LongReach) Durability--;
                }
                if (EnemyHp==0)
                {
                    if (!RoadClear) Hp += 10;
                    state |= State.Road;
                    return;
                }
            }
            if (++frame==48 && !Dodging && distance<=2.5f)
                Hp = Math.Max(0,Hp-42);
            if (frame==90) frame=0;
        }

        // Independent key. Existing Kuaihuolin saves retain their v1 layout.
        public string Save() => "1|" + (int)state;
        public static YangguJourney Load(string value, PlayerSaveData previous=null)
        {
            var p = new YangguJourney { Chapters = previous ?? new PlayerSaveData() };
            if (p.Chapters.Moves.IsUnlocked("wusong_iron_elbow_counter")) p.state=State.Tiger;
            if (value==null || !value.StartsWith("1|",StringComparison.Ordinal) ||
                !int.TryParse(value.Substring(2),out int bits) || bits<1 || bits>511) return p;
            var saved = (State)bits;
            if ((saved & State.Tiger)==0 ||
                ((saved & State.Post)==0 && (saved & ~(State.Tiger|State.Clue))!=0) ||
                ((saved & State.Loot)==0 && (saved & (State.Blade|State.Braced|State.Road))!=0) ||
                ((saved & State.Staff)!=0 && (saved & State.Road)==0) ||
                ((saved & State.Wield)!=0 && (saved & (State.Staff|State.Blade))!=State.Staff)) return p;
            p.ClearTiger();
            p.state=saved;
            return p;
        }
    }
}

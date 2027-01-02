using System;

namespace Xingzhe.Progression
{
    public enum Street { Entry, Crowd, Brother, Carry, Door, Kitchen, Dinner, Morning, Warrant }

    // Rewards derive from unique milestones, so retries cannot mint XP or items.
    public sealed partial class YangguJourney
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
        public int Xp => RoadClear ? 200+Posts*50 : TigerClear ? 100 : 0;
        public int Level => 1 + Xp/100;
        public bool Officer => Has(State.Post);
        public bool KnowsHunter => Has(State.Clue);
        public bool HasStaff => Has(State.Staff);
        public bool Staff => Has(State.Wield);
        public int Durability { get; private set; }
        public bool LongReach => Staff && (!Fighting || Durability>0);
        public int MaxHp => 100 + (Level-1)*10 + (Braced ? 12 : 0);
        public int Damage => (LongReach ? 22 : Blade ? (Saber ? 26 : 18) : 12) + (Level-1)*2;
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
        public Street StreetStep { get; private set; }

        public bool AdvanceStreet(Street expected)
        {
            if (!RoadClear || Fighting || StreetStep != expected || StreetStep == Street.Warrant) return false;
            StreetStep++;
            return true;
        }

        public bool Offered { get; private set; }
        public bool Delivered { get; private set; }

        public bool Offer()
        {
            if (StreetStep!=Street.Carry || Offered) return false;
            Offered=true;
            return true;
        }

        public bool Deliver()
        {
            if (StreetStep!=Street.Carry || !Offered || Delivered) return false;
            Delivered=true;
            return true;
        }

        string Legacy() => "1|" + ((int)state + ((int)StreetStep << 9) + (Offered ? 8192 : 0) + (Delivered ? 16384 : 0));
        public static YangguJourney Load(string value, PlayerSaveData previous=null)
        {
            if(value!=null && value.StartsWith("2|",StringComparison.Ordinal))
                return LoadHighway(value,previous);
            var p = new YangguJourney { Chapters = previous ?? new PlayerSaveData() };
            if (p.Chapters.Moves.IsUnlocked("wusong_iron_elbow_counter")) p.state=State.Tiger;
            if (value==null || !value.StartsWith("1|",StringComparison.Ordinal) ||
                !int.TryParse(value.Substring(2),out int bits) || bits<1 || bits>32767) return p;
            var saved = (State)(bits & 511);
            var step = (Street)((bits >> 9)&15);
            bool offered=(bits&8192)!=0, delivered=(bits&16384)!=0;
            if (step>Street.Warrant || (offered && step<Street.Carry) || (delivered && !offered)) return p;

            if (step != Street.Entry && (saved & State.Road)==0) return p;
            if ((saved & State.Tiger)==0 ||
                ((saved & State.Post)==0 && (saved & ~(State.Tiger|State.Clue))!=0) ||
                ((saved & State.Loot)==0 && (saved & (State.Blade|State.Braced|State.Road))!=0) ||
                ((saved & State.Staff)!=0 && (saved & State.Road)==0) ||
                ((saved & State.Wield)!=0 && (saved & (State.Staff|State.Blade))!=State.Staff)) return p;
            p.ClearTiger();
            p.Offered=offered;
            p.Delivered=delivered;
            p.state=saved;
            p.StreetStep=step;
            return p;
        }
    }
}

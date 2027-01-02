using System;
namespace Xingzhe.Progression
{
    // Derived each frame so interrupted attacks, deaths and retries cannot leave stale states.
    public readonly struct RoadStatus
    {
        public readonly int Hp,Max;
        public readonly string Action;
        public readonly bool Rage;
        public float Fraction=>Max>0?Math.Max(0,Math.Min(1,(float)Hp/Max)):0;
        RoadStatus(int hp,int max,string action,bool rage=false){
            Hp=hp;Max=max;Action=action;Rage=rage;
        }
        public static Highway.Foe Boss(Highway battle)=>battle.LiveBoss();
        public static RoadStatus Enemy(Highway.Foe f){
            string action;
            switch(f.State()){
                case FighterState.Down:action="倒地";break;
                case FighterState.Stunned:action=f.PostureBroken?"破防 · 追击":"硬直";break;
                case FighterState.Windup:action=f.Tell<=12?"格挡！":"蓄势";break;
                case FighterState.Attack:action="出招";break;
                case FighterState.Recovery:action="收招";break;
                default:action=f.Kind==2?"架势防御":"游走";break;
            }
            return new RoadStatus(f.Hp,f.Max,action,f.Hp>0&&f.Furious);
        }
        public static RoadStatus Hero(Highway h){
            string action;
            switch(h.State()){
                case FighterState.Down:action="倒地";break;
                case FighterState.Hurt:action="受击";break;
                case FighterState.Dodge:action="闪避";break;
                case FighterState.Riposte:action=h.Journey.Slot==0?"铁肘反击":h.Move.Name;break;
                case FighterState.Attack:action=h.Move.Name;break;
                case FighterState.Parry:action="招架";break;
                case FighterState.Guard:action="格挡";break;
                default:action=h.Energy<h.Journey.Technique(1).Cost?"力竭":h.Active?"应战":"就绪";break;
            }
            if(h.CounterFrames()>0)action="可反击";
            return new RoadStatus(h.Hp,h.Journey.MaxHp,action);
        }
    }
}

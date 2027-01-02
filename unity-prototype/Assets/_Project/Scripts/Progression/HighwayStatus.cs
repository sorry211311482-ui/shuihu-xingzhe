namespace Xingzhe.Progression
{
    public enum FighterState
    {
        Idle, Down, Hurt, Dodge, Riposte, Attack, Parry, Guard,
        Stunned, Windup, Recovery
    }

    // Read after Tick. Phase (Furious) and opportunity (CounterFrames)
    // are independent of the action, so the HUD can display both.
    public static class HighwayStatus
    {
        public static Highway.Foe LiveBoss(this Highway road)
        {
            if (!road.Active || road.Hp <= 0 || road.Journey.Finished) return null;
            foreach (var foe in road.Foes)
                if (foe.Kind == 2 && foe.Hp > 0) return foe;
            return null;
        }

        public static FighterState State(this Highway.Foe foe)
        {
            if (foe.Hp <= 0) return FighterState.Down;
            if (foe.Stun > 0) return FighterState.Stunned;
            if (foe.Tell > 0) return FighterState.Windup;
            if (foe.Strike > 0) return FighterState.Attack;
            return foe.Recover > 0 ? FighterState.Recovery : FighterState.Idle;
        }

        public static FighterState State(this Highway road)
        {
            if (road.Hp <= 0) return FighterState.Down;
            if (road.Hurt > 0) return FighterState.Hurt;
            if (road.Evade > 0) return FighterState.Dodge;
            if (road.Swing > 0)
                return road.Riposte ? FighterState.Riposte : FighterState.Attack;
            if (!road.Blocking) return FighterState.Idle;
            return road.Parry > 0 ? FighterState.Parry : FighterState.Guard;
        }

        // Tick decrements Counter before checking attack input.
        public static int CounterFrames(this Highway road)
        {
            if (!road.Active || road.Hp <= 0 || road.Journey.Finished ||
                road.Counter <= 1 || road.Hurt > 0 || road.Evade > 0 || road.Swing > 0)
                return 0;
            var journey = road.Journey;
            var move = journey.Slot == 0 ? journey.Technique(road.NextCombo) : journey.CounterMove;
            return road.Energy >= move.Cost ? road.Counter : 0;
        }
    }
}

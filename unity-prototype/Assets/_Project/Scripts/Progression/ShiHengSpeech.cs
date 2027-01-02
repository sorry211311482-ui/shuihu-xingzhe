namespace Xingzhe.Progression
{
    // One subtitle slot, timed in combat ticks. Higher phases replace lower ones.
    public sealed class ShiHengSpeech
    {
        public enum Cue { None, Entrance, HalfHealth, CallAllies, StandAlone }

        public Cue Current { get; private set; }
        public string Line => Current switch
        {
            Cue.Entrance => "打虎的？我这儿也有头虎！",
            Cue.HalfHealth => "好身手！再接我一招！",
            Cue.CallAllies => "弟兄们，拦住他！",
            Cue.StandAlone => "这条道……老子还守得住！",
            _ => null
        };
        int phase, remaining;

        public void Clear()
        {
            phase = remaining = 0;
            Current = Cue.None;
        }

        public void Step(Highway road)
        {
            var boss = road.LiveBoss();
            if (boss == null)
            {
                Clear();
                return;
            }

            bool allies = road.Foes.Exists(f => f.Hp > 0 && (f.Kind == 0 || f.Kind == 1));
            int next = boss.Hp <= boss.Max / 5 ? 3 : boss.Furious ? 2 : 1;
            if (next > phase)
            {
                phase = next;
                Current = phase == 1 ? Cue.Entrance : phase == 2 ? Cue.HalfHealth :
                    allies ? Cue.CallAllies : Cue.StandAlone;
                remaining = phase == 1 ? 150 : phase == 2 ? 120 : allies ? 96 : 138;
            }
            else if (Current != Cue.None && (--remaining <= 0 || (Current == Cue.CallAllies && !allies)))
            {
                Current = Cue.None;
            }
        }
    }
}

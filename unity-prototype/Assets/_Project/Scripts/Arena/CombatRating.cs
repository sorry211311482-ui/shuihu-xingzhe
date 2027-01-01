using System;
using Xingzhe.Presentation;

namespace Xingzhe.Arena
{
    /// <summary>One chapter, including the opening and hitstop. Consume the ordered cue stream once.</summary>
    public sealed class CombatRating
    {
        public int Parries { get; private set; }
        public int FeintCounters { get; private set; }
        public int BrokenVats { get; private set; }
        public int PillarStuns { get; private set; }
        public int ElapsedFrames { get; private set; }
        public float ElapsedSeconds => ElapsedFrames / 60f;
        public int Cheers => Math.Min(100, Parries * 6 + FeintCounters * 12 +
            BrokenVats * 8 + PillarStuns * 14 + Math.Max(0, 20 - ElapsedFrames / 1800));
        public string Title { get; private set; }

        internal void BeginFrame(int frame)
        {
            if (Title == null)
                ElapsedFrames = frame;
        }

        public void Record(CombatCueType cue)
        {
            if (Title != null)
                return;
            switch (cue)
            {
                case CombatCueType.Parry: Parries++; break;
                case CombatCueType.FeintCounter: FeintCounters++; break;
                case CombatCueType.VatBroken: BrokenVats++; break;
                case CombatCueType.PillarStun: PillarStuns++; break;
                case CombatCueType.Victory:
                    Title = Cheers >= 80 ? "打虎英雄" : Cheers >= 45 ? "饮酒豪侠" : "过关行者";
                    break;
                case CombatCueType.Defeat: Title = "醉卧沙场"; break;
            }
        }
    }
}

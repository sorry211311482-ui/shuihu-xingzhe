using UnityEngine;
using Xingzhe.Progression;

namespace Xingzhe.Arena
{
    public sealed partial class HighwayView
    {
        internal Highway EnvironmentGame => h;
        internal bool EnvironmentInCombat => h != null && h.Active && h.Hp > 0 && !h.Journey.Finished;
        internal bool EnvironmentCanLeaveTracks => h != null && h.Hp > 0 && !h.Journey.Finished;
        internal bool EnvironmentDefeated => h != null && h.Hp <= 0;
        internal Transform EnvironmentHero => d ? d.Hero : null;
        internal Font EnvironmentFont => font;
    }

    public sealed partial class JingyanggangDriver
    {
        internal void ApplyRecordedHighwayInput(Vector3 move, bool use, bool more, bool retry,
            bool strike, bool block, bool evade, float seconds)
        {
            attack = strike;
            dodge = evade;
            DriveHighway(move, use, more, retry, block, seconds);
        }
    }
}

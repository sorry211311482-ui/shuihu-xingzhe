using UnityEngine;

namespace Xingzhe.Arena
{
    public sealed partial class HighwayView
    {
        internal bool EnvironmentInCombat => h != null && h.Active && h.Hp > 0 && !h.Journey.Finished;
        internal bool EnvironmentCanLeaveTracks => h != null && h.Hp > 0 && !h.Journey.Finished;
        internal bool EnvironmentDefeated => h != null && h.Hp <= 0;
        internal Transform EnvironmentHero => d ? d.Hero : null;
        internal Font EnvironmentFont => font;
    }
}

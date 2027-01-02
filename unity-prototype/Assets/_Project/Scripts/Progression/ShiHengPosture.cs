using Xingzhe.Player;

namespace Xingzhe.Progression
{
    // Shi Heng's balance is expressed in non-frozen 60 Hz combat ticks.
    internal sealed class ShiHengPosture
    {
        public const float Capacity = 100f;
        public const float FinisherLoss = 34f;
        public const float PerfectGuardLoss = 36f;
        public const int BreakTicks = 72;
        const int RebraceTicks = 72;
        const float RearmAt = 50f;
        public const float DisengageDistance = 4f;
        const int DisengageTicks = 120;
        const float RecoveryPerSecond = 20f;

        // The existing posture system stores accumulated strain. The road HUD shows what remains.
        readonly PostureSystem strain = new PostureSystem(Capacity, RecoveryPerSecond);
        int quietTicks, rebrace;
        bool armed = true;

        public float Remaining => Capacity - strain.Current;
        public bool Broken { get; private set; }
        public bool StaggerProtected => Broken || rebrace > 0;
        public bool CanBreak => armed && !StaggerProtected;

        public bool Hit(float amount)
        {
            if (!CanBreak) return false;
            strain.AddPosture(amount);
            Broken = strain.IsBroken;
            if (Broken)
            {
                armed = false;
                quietTicks = 0;
            }
            return Broken;
        }

        public void Step(bool stunned, bool disengaged)
        {
            if (Broken)
            {
                if (stunned) return;
                Broken = false;
                rebrace = RebraceTicks;
            }
            else if (rebrace > 0) rebrace--;

            if (!disengaged)
            {
                quietTicks = 0;
                return;
            }
            if (quietTicks < DisengageTicks)
            {
                quietTicks++;
                return;
            }

            strain.TickDecay(1f / 60, allowWhileBroken: true);
            if (Remaining >= RearmAt) armed = true;
        }
    }
}

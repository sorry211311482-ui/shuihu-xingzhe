using System;

namespace Xingzhe.UI
{
    /// <summary>Presentation time only. Reset discards the previous round's trailing damage.</summary>
    public sealed class HudRuntimeState
    {
        private const float GhostHpPerSecond = 220f;
        private double _elapsed;

        public HudViewState View { get; private set; }
        public float BossGhostFill { get; private set; }
        public float PlayerPostureLeft => 0.5f - View.PlayerPostureFill * 0.5f;
        public float PlayerPostureRight => 0.5f + View.PlayerPostureFill * 0.5f;
        public float BleedAlpha => View.ShowPendingBleed ? Pulse(View.PendingBleedPulseSeconds) : 0f;
        public float CourageAlpha => Pulse(View.CouragePulseSeconds);

        public void Reset(HudViewState view)
        {
            View = view;
            BossGhostFill = view.BossHpFill;
            _elapsed = 0d;
        }

        public void Apply(HudViewState view)
        {
            if (view.BossMaxHp != View.BossMaxHp || view.BossHp > View.BossHp)
                BossGhostFill = view.BossHpFill;
            View = view;
        }

        public void Tick(float deltaSeconds)
        {
            if (!(deltaSeconds > 0f) || float.IsInfinity(deltaSeconds))
                return;

            _elapsed += deltaSeconds;
            if (BossGhostFill > View.BossHpFill && View.BossMaxHp > 0f)
                BossGhostFill = Math.Max(View.BossHpFill, BossGhostFill - GhostHpPerSecond * deltaSeconds / View.BossMaxHp);
        }

        private float Pulse(float period) => period <= 0f ? 1f :
            0.82f + 0.18f * (float)Math.Cos(2d * Math.PI * _elapsed / period);
    }
}

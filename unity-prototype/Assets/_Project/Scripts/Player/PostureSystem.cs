using System;

namespace Xingzhe.Player
{
    public sealed class PostureSystem
    {
        public float Current { get; private set; }
        public float Max { get; }
        public float DecayPerSecond { get; }
        public bool IsBroken => Current >= Max;

        public event Action OnPostureBroken;

        public PostureSystem(float max = 100f, float decayPerSecond = 10f)
        {
            if (max <= 0f || float.IsNaN(max) || float.IsInfinity(max))
                throw new ArgumentOutOfRangeException(nameof(max));
            if (decayPerSecond < 0f || float.IsNaN(decayPerSecond) || float.IsInfinity(decayPerSecond))
                throw new ArgumentOutOfRangeException(nameof(decayPerSecond));

            Max = max;
            DecayPerSecond = decayPerSecond;
        }

        public void AddPosture(float amount)
        {
            if (amount < 0f || float.IsNaN(amount) || float.IsInfinity(amount))
                throw new ArgumentOutOfRangeException(nameof(amount));
            if (IsBroken)
                return;

            Current = Math.Min(Max, Current + amount);
            if (IsBroken)
                OnPostureBroken?.Invoke();
        }

        public void TickDecay(float dt) => TickDecay(dt, allowWhileBroken: false);

        internal void TickDecay(float dt, bool allowWhileBroken)
        {
            if (dt < 0f || float.IsNaN(dt) || float.IsInfinity(dt))
                throw new ArgumentOutOfRangeException(nameof(dt));
            if (!IsBroken || allowWhileBroken)
                Current = Math.Max(0f, Current - DecayPerSecond * dt);
        }

        public void ResetAfterBreak()
        {
            Current = 0f;
        }
    }
}

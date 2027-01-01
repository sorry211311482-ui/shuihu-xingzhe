using System;

namespace Xingzhe.Boss
{
    /// <summary>Each successful bait restarts one eight-second decay window.</summary>
    public sealed class BossSuspicion
    {
        private double _value;
        private double _remaining;

        public float Value => (float)_value;
        public int FeintsCountered { get; private set; }

        public void NotifyPlayerFeintSuccess()
        {
            FeintsCountered++;
            _value = Math.Min(1d, _value + 0.4d);
            _remaining = 8d;
        }

        public void Tick(double dt)
        {
            if (dt < 0d || double.IsNaN(dt) || double.IsInfinity(dt))
                throw new ArgumentOutOfRangeException(nameof(dt));

            double elapsed = Math.Min(dt, _remaining);
            _value = Math.Max(0d, _value - elapsed * 0.02d);
            _remaining -= elapsed;
        }
    }
}

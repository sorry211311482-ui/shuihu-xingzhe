using System;

namespace Xingzhe.Player
{
    public sealed class CourageSystem
    {
        public const float Max = 300f;
        public const float PointsPerSlot = 100f;

        private readonly DrunkSystem _drunk;

        public float Current { get; private set; }
        public int FilledSlots => (int)((double)Current / PointsPerSlot);

        public CourageSystem(DrunkSystem drunk)
        {
            _drunk = drunk ?? throw new ArgumentNullException(nameof(drunk));
        }

        public void Add(float amount)
        {
            ValidateAmount(amount);
            Current = (float)Math.Min(Max, Current + (double)amount * _drunk.Modifiers.CourageGainMultiplier);
        }

        public bool TrySpend(float amount)
        {
            ValidateAmount(amount);
            if (amount > Current)
                return false;

            Current -= amount;
            return true;
        }

        private static void ValidateAmount(float amount)
        {
            if (amount < 0f || float.IsNaN(amount) || float.IsInfinity(amount))
                throw new ArgumentOutOfRangeException(nameof(amount), "Expected a finite, nonnegative value.");
        }
    }
}

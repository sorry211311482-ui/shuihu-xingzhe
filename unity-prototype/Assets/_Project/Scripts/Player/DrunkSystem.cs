using System;
using System.Collections.Generic;

namespace Xingzhe.Player
{
    public enum DrunkTier
    {
        Sober = 0,
        Tipsy = 1,
        Exhilarated = 2,
        Wasted = 3
    }

    public readonly struct DrunkModifiers
    {
        public float DamageMultiplier { get; }
        public float PostureDamageMultiplier { get; }
        public float CourageGainMultiplier { get; }
        public int DodgeInvulnerabilityFrames { get; }
        public int FeintCounterWindowFrames { get; }
        public float DodgeInvulnerabilityMultiplier => DodgeInvulnerabilityFrames / 11f;
        public float FeintCounterWindowMultiplier => FeintCounterWindowFrames / 10f;
        public bool GrantsLowPoise { get; }
        public int HeavyRecoveryExtraFrames { get; }

        internal DrunkModifiers(
            float damageMultiplier,
            float postureDamageMultiplier,
            float courageGainMultiplier,
            int dodgeInvulnerabilityFrames,
            int feintCounterWindowFrames,
            bool grantsLowPoise = false,
            int heavyRecoveryExtraFrames = 0)
        {
            DamageMultiplier = damageMultiplier;
            PostureDamageMultiplier = postureDamageMultiplier;
            CourageGainMultiplier = courageGainMultiplier;
            DodgeInvulnerabilityFrames = dodgeInvulnerabilityFrames;
            FeintCounterWindowFrames = feintCounterWindowFrames;
            GrantsLowPoise = grantsLowPoise;
            HeavyRecoveryExtraFrames = heavyRecoveryExtraFrames;
        }
    }

    public sealed class DrunkSystem
    {
        public const float MaxDrunk = 100f;
        public const int HiccupFrames = 48;
        public const float HiccupRecoveryDrunk = 85f;
        public const float BleedDurationSeconds = 4f;

        private const int FramesPerSecond = 60;
        private const double BleedFraction = 0.30d;
        private const double TimeRoundingTolerance = 0.0000001d;

        private static readonly DrunkModifiers[] ModifiersByTier =
        {
            new DrunkModifiers(1f, 1f, 1f, 11, 10),
            new DrunkModifiers(1.15f, 1.20f, 1f, 13, 12),
            new DrunkModifiers(1.30f, 1.35f, 1.25f, 13, 12, grantsLowPoise: true),
            new DrunkModifiers(1.45f, 1.35f, 1f, 13, 12, heavyRecoveryExtraFrames: 4)
        };

        private struct DelayedBleed
        {
            public readonly double DamagePerSecond;
            public double RemainingSeconds;

            public DelayedBleed(double damage)
            {
                DamagePerSecond = damage / BleedDurationSeconds;
                RemainingSeconds = BleedDurationSeconds;
            }
        }

        private readonly List<DelayedBleed> _bleeds = new List<DelayedBleed>();
        private double _hiccupSecondsRemaining;

        public float CurrentDrunk { get; private set; }

        public DrunkTier CurrentTier
        {
            get
            {
                if (CurrentDrunk >= HiccupRecoveryDrunk)
                    return DrunkTier.Wasted;
                if (CurrentDrunk >= 60f)
                    return DrunkTier.Exhilarated;
                if (CurrentDrunk >= 25f)
                    return DrunkTier.Tipsy;
                return DrunkTier.Sober;
            }
        }

        public DrunkModifiers Modifiers => ModifiersByTier[(int)CurrentTier];
        public bool IsHiccupActive => _hiccupSecondsRemaining > 0d;
        public bool IsHiccupPending => CurrentDrunk == MaxDrunk && !IsHiccupActive;
        public int HiccupFramesRemaining =>
            (int)Math.Ceiling((_hiccupSecondsRemaining - TimeRoundingTolerance) * FramesPerSecond);

        public float PendingBleed
        {
            get
            {
                double damage = 0d;
                foreach (DelayedBleed bleed in _bleeds)
                    damage += bleed.DamagePerSecond * bleed.RemainingSeconds;
                return (float)damage;
            }
        }

        public event Action<DrunkTier> OnTierChanged;
        public event Action OnHiccupTriggered;

        /// <summary>Pass false when the current player state cannot enter a hiccup.</summary>
        public void AddDrunk(float amount, bool canStartHiccup = true)
        {
            ValidateNonnegative(amount, nameof(amount));
            SetDrunk(Math.Min(MaxDrunk, CurrentDrunk + amount));
            if (canStartHiccup)
                TryStartHiccup();
        }

        /// <summary>Spending can cancel a pending hiccup. An active hiccup locks drunk at 100 until recovery.</summary>
        public void ConsumeDrunk(float amount)
        {
            ValidateNonnegative(amount, nameof(amount));
            if (IsHiccupActive)
                return;

            SetDrunk(Math.Max(0f, CurrentDrunk - amount));
        }

        /// <summary>The state machine calls this on entering Locomotion or Attack.Recovery.</summary>
        public bool TryStartHiccup()
        {
            if (!IsHiccupPending)
                return false;

            _hiccupSecondsRemaining = (double)HiccupFrames / FramesPerSecond;
            OnHiccupTriggered?.Invoke();
            return true;
        }

        /// <summary>Queues deferred damage and returns the damage to apply immediately.</summary>
        public float ApplyIncomingDamage(float damage)
        {
            ValidateNonnegative(damage, nameof(damage));
            if (CurrentTier != DrunkTier.Wasted || damage == 0f)
                return damage;

            double deferredDamage = damage * BleedFraction;
            _bleeds.Add(new DelayedBleed(deferredDamage));
            return (float)(damage - deferredDamage);
        }

        /// <summary>Advances the hiccup and bleed timers once. Call only one Tick overload per combat step.</summary>
        /// <param name="dt">Elapsed combat time in seconds.</param>
        /// <returns>
        /// Bleed due this step, already removed from the queue. The HP owner must deduct
        /// <c>Math.Min(due, Math.Max(0f, hp - 1f))</c> once and discard any excess.
        /// </returns>
        public float Tick(float dt)
        {
            return (float)Advance(dt);
        }

        /// <summary>Advances the same timers and applies bleed. Call only one Tick overload per combat step.</summary>
        /// <param name="dt">Elapsed combat time in seconds.</param>
        /// <param name="currentHp">HP after immediate damage.</param>
        /// <returns>Updated HP with a 1 HP floor. HP already at or below 1 stays unchanged.</returns>
        public float Tick(float dt, float currentHp)
        {
            ValidateNonnegative(currentHp, nameof(currentHp));
            double dueDamage = Advance(dt);
            return currentHp <= 1f ? currentHp : (float)Math.Max(1d, currentHp - dueDamage);
        }

        private double Advance(float dt)
        {
            ValidateNonnegative(dt, nameof(dt));
            if (dt == 0f)
                return 0d;

            if (IsHiccupActive)
            {
                _hiccupSecondsRemaining -= dt;
                if (_hiccupSecondsRemaining <= TimeRoundingTolerance)
                {
                    _hiccupSecondsRemaining = 0d;
                    SetDrunk(HiccupRecoveryDrunk);
                }
            }

            double dueDamage = 0d;
            for (int i = _bleeds.Count - 1; i >= 0; i--)
            {
                DelayedBleed bleed = _bleeds[i];
                double remainingSeconds = bleed.RemainingSeconds - dt;
                if (remainingSeconds <= TimeRoundingTolerance)
                {
                    dueDamage += bleed.DamagePerSecond * bleed.RemainingSeconds;
                    _bleeds.RemoveAt(i);
                }
                else
                {
                    dueDamage += bleed.DamagePerSecond * dt;
                    bleed.RemainingSeconds = remainingSeconds;
                    _bleeds[i] = bleed;
                }
            }

            return dueDamage;
        }

        private void SetDrunk(float value)
        {
            DrunkTier previousTier = CurrentTier;
            CurrentDrunk = value;
            DrunkTier nextTier = CurrentTier;
            if (nextTier != previousTier)
                OnTierChanged?.Invoke(nextTier);
        }

        private static void ValidateNonnegative(float value, string parameterName)
        {
            if (value < 0f || float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(parameterName, "Expected a finite, nonnegative value.");
        }
    }
}

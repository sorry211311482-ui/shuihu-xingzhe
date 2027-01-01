using System;

namespace Xingzhe.Combat
{
    // Contact semantics must survive hitstop and a synchronous change of the attacker's state.
    public enum HitKind { Normal, Heavy, FeintCounter, Parry, Launch, FirstKick }

    public readonly struct DamageInfo
    {
        public readonly float damage;
        public readonly float postureDamage;
        public readonly bool isUnblockable;
        public readonly bool isParryable;
        public readonly int hitstopFrames;
        public readonly float knockbackDistance;
        public readonly int attackerId;
        public readonly bool forcesStagger;
        public readonly HitKind kind;

        public DamageInfo(
            float damage,
            float postureDamage = 0f,
            bool isUnblockable = false,
            bool isParryable = true,
            int hitstopFrames = 0,
            float knockbackDistance = 0f,
            int attackerId = 0,
            bool forcesStagger = false,
            HitKind kind = HitKind.Normal)
        {
            ValidateAmount(damage, nameof(damage));
            ValidateAmount(postureDamage, nameof(postureDamage));
            ValidateAmount(knockbackDistance, nameof(knockbackDistance));
            if (hitstopFrames < 0)
                throw new ArgumentOutOfRangeException(nameof(hitstopFrames));

            this.damage = damage;
            this.postureDamage = postureDamage;
            this.isUnblockable = isUnblockable;
            this.isParryable = isParryable;
            this.hitstopFrames = hitstopFrames;
            this.knockbackDistance = knockbackDistance;
            this.attackerId = attackerId;
            this.forcesStagger = forcesStagger;
            this.kind = kind;
        }

        private static void ValidateAmount(float value, string parameterName)
        {
            if (value < 0f || float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(parameterName);
        }
    }
}

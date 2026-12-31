using System;

namespace Xingzhe.Player
{
    public enum PlayerMove
    {
        None,
        Light1,
        Light2,
        Light3,
        Light4,
        Heavy,
        SwitchHeavy,
        FeintCounter,
        YuanyangKick,
        StoolSmash,
        Throw
    }

    public readonly struct PlayerAttack
    {
        public PlayerMove Move { get; }
        public string Id { get; }
        public int StartupFrames { get; }
        public int ActiveFrames { get; }
        public int RecoveryFrames { get; }
        public int CancelWindowFrame { get; }
        public float Damage { get; }
        public float PostureDamage { get; }
        public float CourageDelta { get; }
        public float DrunkDelta { get; }
        public bool IsUnblockable { get; }
        public bool IsParryable { get; }
        public int HitstopFrames { get; }
        public float KnockbackDistance { get; }
        public bool HasLowPoise { get; }
        public DrunkTier LowPoiseMinTier { get; }
        public int RecoveryStart => StartupFrames + ActiveFrames;
        public int TotalFrames => RecoveryStart + RecoveryFrames;

        public PlayerAttack(
            PlayerMove move, string id,
            int startupFrames, int activeFrames, int recoveryFrames, int cancelWindowFrame,
            float damage, float postureDamage, float courageDelta, float drunkDelta,
            bool isUnblockable = false, bool isParryable = true, int hitstopFrames = 0,
            float knockbackDistance = 0f, bool hasLowPoise = false, DrunkTier lowPoiseMinTier = DrunkTier.Sober)
        {
            if ((int)move <= 0 || (int)move > (int)PlayerMove.Throw)
                throw new ArgumentOutOfRangeException(nameof(move));
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A move requires an attack ID.", nameof(id));
            if (startupFrames < 0)
                throw new ArgumentOutOfRangeException(nameof(startupFrames));
            if (activeFrames <= 0)
                throw new ArgumentOutOfRangeException(nameof(activeFrames));
            long total = (long)startupFrames + activeFrames + recoveryFrames;
            if (recoveryFrames < 0 || total > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(recoveryFrames));
            if (cancelWindowFrame < 0 || cancelWindowFrame > total)
                throw new ArgumentOutOfRangeException(nameof(cancelWindowFrame));
            if (hitstopFrames < 0)
                throw new ArgumentOutOfRangeException(nameof(hitstopFrames));
            if (damage < 0f || !IsFinite(damage))
                throw new ArgumentOutOfRangeException(nameof(damage));
            if (postureDamage < 0f || !IsFinite(postureDamage))
                throw new ArgumentOutOfRangeException(nameof(postureDamage));
            if (knockbackDistance < 0f || !IsFinite(knockbackDistance))
                throw new ArgumentOutOfRangeException(nameof(knockbackDistance));
            if (!IsFinite(courageDelta) || (move == PlayerMove.FeintCounter && courageDelta < 0f))
                throw new ArgumentOutOfRangeException(nameof(courageDelta));
            if (!IsFinite(drunkDelta))
                throw new ArgumentOutOfRangeException(nameof(drunkDelta));

            Move = move;
            Id = id;
            StartupFrames = startupFrames;
            ActiveFrames = activeFrames;
            RecoveryFrames = recoveryFrames;
            CancelWindowFrame = cancelWindowFrame;
            Damage = damage;
            PostureDamage = postureDamage;
            CourageDelta = courageDelta;
            DrunkDelta = drunkDelta;
            IsUnblockable = isUnblockable;
            IsParryable = isParryable;
            HitstopFrames = hitstopFrames;
            KnockbackDistance = knockbackDistance;
            HasLowPoise = hasLowPoise;
            LowPoiseMinTier = lowPoiseMinTier;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public sealed class PlayerAttackCatalog
    {
        // Indexed by PlayerMove. Each row lists four frame counts followed by damage, posture, courage and drunk.
        private readonly PlayerAttack[] _moves =
        {
            default,
            new PlayerAttack(PlayerMove.Light1, "wusong_light_1", 7, 4, 11, 14, 18, 10, 8, 0,
                hitstopFrames: 3, knockbackDistance: 0.4f),
            new PlayerAttack(PlayerMove.Light2, "wusong_light_2", 8, 4, 12, 12, 22, 12, 10, 0,
                hitstopFrames: 3, knockbackDistance: 0.4f),
            new PlayerAttack(PlayerMove.Light3, "wusong_light_3", 10, 5, 14, 15, 26, 16, 12, 0,
                hitstopFrames: 4, knockbackDistance: 0.8f),
            new PlayerAttack(PlayerMove.Light4, "wusong_light_4", 12, 5, 20, 37, 36, 24, 18, 0,
                hitstopFrames: 5, knockbackDistance: 0.8f, hasLowPoise: true, lowPoiseMinTier: DrunkTier.Tipsy),
            new PlayerAttack(PlayerMove.Heavy, "wusong_heavy", 16, 6, 22, 44, 42, 28, 14, 0,
                hitstopFrames: 6, knockbackDistance: 1.2f),
            new PlayerAttack(PlayerMove.SwitchHeavy, "wusong_switch_heavy", 11, 6, 18, 35, 68, 42, -100, -8,
                hitstopFrames: 7, knockbackDistance: 1.6f, hasLowPoise: true),
            new PlayerAttack(PlayerMove.FeintCounter, "wusong_feint_counter", 0, 1, 14, 0, 35, 38, 55, -20,
                isUnblockable: true, isParryable: false, hitstopFrames: 8),
            new PlayerAttack(PlayerMove.YuanyangKick, "wusong_yuanyangjiao", 12, 9, 20, 38, 170, 52, -200, -20,
                isUnblockable: true, isParryable: false, hitstopFrames: 10, knockbackDistance: 5.5f, hasLowPoise: true),
            new PlayerAttack(PlayerMove.StoolSmash, "wusong_stool_smash", 14, 6, 20, 40, 58, 30, 18, 0),
            // The single active frame marks projectile release.
            new PlayerAttack(PlayerMove.Throw, "wusong_throw", 12, 1, 14, 27, 24, 20, 15, 0)
        };

        public PlayerAttack this[PlayerMove move] => _moves[(int)move];

        public PlayerMove FindById(string id)
        {
            foreach (PlayerAttack attack in _moves)
            {
                if (attack.Id == id)
                    return attack.Move;
            }
            return PlayerMove.None;
        }

        public void Override(PlayerAttack attack)
        {
            if (attack.Move == PlayerMove.None || this[attack.Move].Id != attack.Id)
                throw new ArgumentException("Attack ID must match the move being replaced.", nameof(attack));

            _moves[(int)attack.Move] = attack;
        }
    }
}

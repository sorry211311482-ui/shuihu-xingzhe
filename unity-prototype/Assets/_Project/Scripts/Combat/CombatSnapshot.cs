using System;
using Xingzhe.Environment;
using Xingzhe.Player;

namespace Xingzhe.Combat
{
    public readonly struct CombatSnapshot
    {
        public readonly float playerHp;
        public readonly float playerMaxHp;
        public readonly float pendingBleed;
        public readonly float playerPosture;
        public readonly float playerPostureMax;
        public readonly float courage;
        public readonly float drunk;
        public readonly DrunkTier drunkTier;
        public readonly int gourdCharges;
        public readonly PropKind? weaponKind;
        public readonly int smashesRemaining;
        public readonly string bossName;
        public readonly float bossHp;
        public readonly float bossMaxHp;
        public readonly float bossPosture;
        public readonly float bossPostureMax;
        public readonly int bossPhase;
        public readonly float suspicion;
        public readonly bool canExecute;
        public readonly bool unblockableWarning;

        public CombatSnapshot(
            float playerHp,
            float pendingBleed,
            float playerPosture,
            float courage,
            float drunk,
            DrunkTier drunkTier,
            int gourdCharges,
            string bossName,
            float bossHp,
            float bossPosture,
            int bossPhase,
            bool unblockableWarning,
            float playerMaxHp = 100f,
            float playerPostureMax = 100f,
            float bossMaxHp = 1200f,
            float bossPostureMax = 0f,
            float suspicion = 0f,
            bool? canExecute = null,
            PropKind? weaponKind = null,
            int smashesRemaining = 0)
        {
            this.playerHp = playerHp;
            this.playerMaxHp = playerMaxHp;
            this.pendingBleed = pendingBleed;
            this.playerPosture = playerPosture;
            this.playerPostureMax = playerPostureMax;
            this.courage = courage;
            this.drunk = drunk;
            this.drunkTier = drunkTier;
            this.gourdCharges = gourdCharges;
            this.weaponKind = weaponKind;
            this.smashesRemaining = smashesRemaining;
            this.bossName = bossName;
            this.bossHp = bossHp;
            this.bossMaxHp = bossMaxHp;
            this.bossPosture = bossPosture;
            this.bossPhase = bossPhase;
            this.suspicion = suspicion;
            // Legacy snapshot producers only supplied phase and posture.
            this.bossPostureMax = bossPostureMax > 0f ? bossPostureMax : (bossPhase == 2 ? 120f : 100f);
            this.canExecute = canExecute ?? (bossHp > 0f && bossPosture >= this.bossPostureMax);
            this.unblockableWarning = unblockableWarning;
        }

        public static CombatSnapshot FromPlayer(PlayerStateMachine player, string bossName, float bossHp,
            float bossPosture, int bossPhase, bool unblockableWarning, float bossMaxHp = 1200f,
            float bossPostureMax = 0f, float suspicion = 0f, bool? canExecute = null)
        {
            if (player == null)
                throw new ArgumentNullException(nameof(player));

            return new CombatSnapshot(player.Hp, player.PendingBleed, player.Posture.Current,
                player.Courage.Current, player.Drunk, player.Tier, player.GourdCharges, bossName,
                bossHp, bossPosture, bossPhase, unblockableWarning, player.MaxHp, player.Posture.Max,
                bossMaxHp, bossPostureMax, suspicion, canExecute, player.WeaponKind, player.SmashesRemaining);
        }
    }
}

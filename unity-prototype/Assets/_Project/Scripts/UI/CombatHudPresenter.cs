using System;
using Xingzhe.Boss;
using Xingzhe.Combat;
using Xingzhe.Environment;
using Xingzhe.Player;

namespace Xingzhe.UI
{
    public static class CombatHudPresenter
    {
        public static CombatSnapshot Capture(PlayerStateMachine player, JiangMenshenStateMachine boss)
        {
            if (boss == null)
                throw new ArgumentNullException(nameof(boss));

            return CombatSnapshot.FromPlayer(player, "快活林 · 蒋忠（蒋门神）", boss.Hp, boss.Posture,
                (int)boss.CurrentPhase, boss.UnblockableWarning, JiangMenshenStateMachine.MaxHp,
                boss.MaxPosture, boss.Suspicion, boss.CanExecute);
        }

        public static HudViewState Present(CombatSnapshot snapshot, bool drunkSwayEnabled = true,
            bool reducedMotion = false) => new HudViewState(snapshot, drunkSwayEnabled, reducedMotion);
    }

    /// <summary>Fill widths are fractions of the entire track. Beads retain their 0–100 point scale.</summary>
    public readonly struct HudViewState
    {
        private readonly CombatSnapshot _snapshot;
        private readonly bool _reducedMotion;

        public float PlayerHp => _snapshot.playerHp;
        public float PlayerMaxHp => _snapshot.playerMaxHp;
        public float PlayerHpFill => Fill(PlayerHp > 0f ? Math.Max(1f, PlayerHp) : 0f, PlayerMaxHp);
        public float PendingBleed => _snapshot.pendingBleed;
        // The striped segment starts at the HP edge. Healing may leave less room than the queued amount.
        public float PendingBleedFill => Math.Min(1f - PlayerHpFill, Fill(PendingBleed, PlayerMaxHp));
        public float PendingBleedEdge => PlayerHpFill + PendingBleedFill;
        public bool ShowPendingBleed => PlayerHp > 0f && PendingBleed > 0.2f;
        public float PendingBleedPulseSeconds => ShowPendingBleed && !_reducedMotion ? 0.36f : 0f;
        public float PlayerPosture => _snapshot.playerPosture;
        public float PlayerPostureMax => _snapshot.playerPostureMax;
        public float PlayerPostureFill => Fill(PlayerPosture, PlayerPostureMax);
        public bool ShowPlayerPosture => PlayerPosture > 1f;

        public float Courage => Clamp(_snapshot.courage, CourageSystem.Max);
        public int CourageSlots => (int)(Courage / CourageSystem.PointsPerSlot);
        public float CourageBead1 => Bead(0);
        public float CourageBead2 => Bead(1);
        public float CourageBead3 => Bead(2);
        public bool IsKickReady => CourageSlots >= 2;
        /// <summary>Only the first two beads pulse, including when the third is full.</summary>
        public bool PulseCourage => IsKickReady && !_reducedMotion;
        public float CouragePulseSeconds => PulseCourage ? 1.3f : 0f;

        public float Drunk => _snapshot.drunk;
        public float DrunkFill => Fill(Drunk, DrunkSystem.MaxDrunk);
        public DrunkTier DrunkTier => _snapshot.drunkTier;
        public string DrunkLabel { get; }
        public string DrunkBottomColor { get; }
        public string DrunkTopColor { get; }
        public float DrunkVignettePulseSeconds { get; }
        public bool DrunkSway { get; }
        public int GourdCharges => _snapshot.gourdCharges;
        public PropKind? WeaponKind => _snapshot.weaponKind;
        public bool HasTemporaryWeapon => WeaponKind.HasValue;
        public int SmashesRemaining => HasTemporaryWeapon ? _snapshot.smashesRemaining : 0;
        public bool CanThrow => HasTemporaryWeapon;

        public string BossName => _snapshot.bossName;
        public int BossPhase => _snapshot.bossPhase;
        public int BossPhaseDots => BossHp > 0f && BossPhase >= 1 && BossPhase <= 3 ? 4 - BossPhase : 0;
        public float BossHp => _snapshot.bossHp;
        public float BossMaxHp => _snapshot.bossMaxHp;
        public float BossHpFill => Fill(BossHp, BossMaxHp);
        public float BossPosture => _snapshot.bossPosture;
        public float BossPostureMax => _snapshot.bossPostureMax;
        public float BossPostureFill => Fill(BossPosture, BossPostureMax);
        public bool CanExecute => PlayerHp > 0f && BossHp > 0f && _snapshot.canExecute && BossPostureFill >= 1f;
        public bool UnblockableWarning => PlayerHp > 0f && BossHp > 0f && _snapshot.unblockableWarning;
        public float Suspicion => Clamp(_snapshot.suspicion, 1f);
        public bool IsSuspicious => Suspicion >= 0.6f;
        public string SuspicionColor => IsSuspicious ? "#D4473A" : "#E2A458";

        internal HudViewState(CombatSnapshot snapshot, bool drunkSwayEnabled, bool reducedMotion)
        {
            _snapshot = snapshot;
            _reducedMotion = reducedMotion;
            DrunkSway = drunkSwayEnabled && !reducedMotion && snapshot.drunkTier != DrunkTier.Sober;
            DrunkVignettePulseSeconds = 0f;
            switch (snapshot.drunkTier)
            {
                case DrunkTier.Tipsy:
                    DrunkLabel = "微醺";
                    DrunkBottomColor = "#C6822A";
                    DrunkTopColor = "#F4CE88";
                    break;
                case DrunkTier.Exhilarated:
                    DrunkLabel = "酣畅 ★";
                    DrunkBottomColor = "#D97B1E";
                    DrunkTopColor = "#FFD886";
                    DrunkVignettePulseSeconds = reducedMotion ? 0f : 2.6f;
                    break;
                case DrunkTier.Wasted:
                    DrunkLabel = "烂醉";
                    DrunkBottomColor = "#8F241B";
                    DrunkTopColor = "#E96A5B";
                    DrunkVignettePulseSeconds = reducedMotion ? 0f : 1.4f;
                    break;
                default:
                    DrunkLabel = "清醒";
                    DrunkBottomColor = "#C8BFAA";
                    DrunkTopColor = "#ECE5D5";
                    break;
            }
        }

        private float Bead(int index) =>
            Clamp(Courage - index * CourageSystem.PointsPerSlot, CourageSystem.PointsPerSlot);

        private static float Fill(float value, float max) => max > 0f ? Clamp(value / max, 1f) : 0f;
        private static float Clamp(float value, float max) => Math.Max(0f, Math.Min(value, max));
    }
}

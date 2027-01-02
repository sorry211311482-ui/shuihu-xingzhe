using System;
using UnityEngine;

namespace Xingzhe.ShizilouStory
{
    public enum ShizilouCombatStage
    {
        Inactive = 0,
        Phase1UpperFloor = 1,
        Phase2Street = 2,
        FinisherWindow = 3,
        Victory = 4,
        Defeated = 5
    }

    public enum ShizilouWeaponStance
    {
        ShortBlade = 0,
        Unarmed = 1,
        ImprovisedProp = 2
    }

    public enum ShizilouBossCue
    {
        None = 0,
        ParryRedWarning = 1,
        ParryGoldWindow = 2,
        HiddenDartWindup = 3,
        UnblockableDangerThrust = 4,
        DartVolley = 5,
        FinisherExposed = 6
    }

    public struct ShizilouCombatInput
    {
        public Vector2 Move;
        public bool AttackPressed;
        public bool SwitchWeaponPressed;
        public bool ParryPressed;
        public bool ParryHeld;
        public bool DodgePressed;
        public bool DrinkPressed;
        public bool FinisherPressed;
        public bool PickPropPressed;
    }

    public readonly struct ShizilouCombatHudSnapshot
    {
        public readonly ShizilouCombatStage Stage;
        public readonly ShizilouWeaponStance WeaponStance;
        public readonly ShizilouBossCue BossCue;
        public readonly Vector3 HeroPosition;
        public readonly Quaternion HeroRotation;
        public readonly Vector3 BossPosition;
        public readonly Quaternion BossRotation;
        public readonly int HeroHp;
        public readonly int HeroMaxHp;
        public readonly int GourdSips;
        public readonly int GourdMaxSips;
        public readonly int GourdHealPerSip;
        public readonly int DrunkValue;
        public readonly int BossHp;
        public readonly int BossMaxHp;
        public readonly int BossPosture;
        public readonly int BossMaxPosture;
        public readonly bool DangerOrFinisherSilent;
        public readonly bool ParryCounterReady;
        public readonly bool FinisherReady;
        public readonly float FinisherRemainingSeconds;
        public readonly int IntactScreensRemaining;
        public readonly bool SideTableIntact;
        public readonly bool ActiveProjectileInFlight;
        public readonly Vector3 ActiveProjectilePosition;

        public ShizilouCombatHudSnapshot(
            ShizilouCombatStage stage,
            ShizilouWeaponStance weaponStance,
            ShizilouBossCue bossCue,
            Vector3 heroPosition,
            Quaternion heroRotation,
            Vector3 bossPosition,
            Quaternion bossRotation,
            int heroHp,
            int heroMaxHp,
            int gourdSips,
            int gourdMaxSips,
            int gourdHealPerSip,
            int drunkValue,
            int bossHp,
            int bossMaxHp,
            int bossPosture,
            int bossMaxPosture,
            bool dangerOrFinisherSilent,
            bool parryCounterReady,
            bool finisherReady,
            float finisherRemainingSeconds,
            int intactScreensRemaining,
            bool sideTableIntact,
            bool activeProjectileInFlight,
            Vector3 activeProjectilePosition)
        {
            Stage = stage;
            WeaponStance = weaponStance;
            BossCue = bossCue;
            HeroPosition = heroPosition;
            HeroRotation = heroRotation;
            BossPosition = bossPosition;
            BossRotation = bossRotation;
            HeroHp = heroHp;
            HeroMaxHp = heroMaxHp;
            GourdSips = gourdSips;
            GourdMaxSips = gourdMaxSips;
            GourdHealPerSip = gourdHealPerSip;
            DrunkValue = drunkValue;
            BossHp = bossHp;
            BossMaxHp = bossMaxHp;
            BossPosture = bossPosture;
            BossMaxPosture = bossMaxPosture;
            DangerOrFinisherSilent = dangerOrFinisherSilent;
            ParryCounterReady = parryCounterReady;
            FinisherReady = finisherReady;
            FinisherRemainingSeconds = finisherRemainingSeconds;
            IntactScreensRemaining = intactScreensRemaining;
            SideTableIntact = sideTableIntact;
            ActiveProjectileInFlight = activeProjectileInFlight;
            ActiveProjectilePosition = activeProjectilePosition;
        }
    }

    /// <summary>
    /// Decoupled combat bridge allowing either the built-in playable graybox combat driver
    /// or the parallel formal Ximen Qing Boss combat module to drive Shizilou story transitions.
    /// </summary>
    public interface IShizilouCombatBridge
    {
        ShizilouCombatStage Stage { get; }
        ShizilouWeaponStance CurrentWeaponStance { get; }
        bool IsDangerOrFinisherActive { get; }

        event Action Phase1BreakWindowThresholdReached;
        event Action Phase2FinisherVictoryConfirmed;
        event Action HeroDefeated;
        event Action<bool> DangerOrFinisherSilenceChanged;
        event Action<ShizilouWeaponStance> WeaponStanceSwitched;
        event Action ParryIronElbowCounterLanded;
        event Action ScreenOrSideTableSmashed;
        event Action HiddenDartEvadedOrDeflected;
        event Action StreetDartVolleyTriggered;

        ShizilouCombatHudSnapshot GetSnapshot();
        void EnterPhase1(Vector3 heroStart, Vector3 bossStart, int gourdCapacity, int gourdHealPerSip, bool restoreProps);
        void EnterPhase2(Vector3 heroStart, Vector3 bossStart, int minGuaranteedSips);
        void SuspendForCutscene();
        void TickCombat(in ShizilouCombatInput input, float deltaTime);
    }
}

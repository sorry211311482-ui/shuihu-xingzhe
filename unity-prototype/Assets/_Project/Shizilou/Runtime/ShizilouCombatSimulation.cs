using System;
using System.Collections.Generic;
using UnityEngine;
using Xingzhe.Combat;
using Xingzhe.Player;

namespace Xingzhe.Shizilou
{
    public enum WuSongWeaponStance
    {
        ShortBlade = 0,
        Unarmed = 1
    }

    public enum ShizilouPropKind
    {
        FoldingScreen = 0,
        SideTable = 1,
        WoodenStool = 2,
        WineJar = 3
    }

    public enum BossParryCue
    {
        None = 0,
        RedTell = 1,
        GoldWindow = 2,
        DangerUnblockable = 3
    }

    public enum XimenMoveId
    {
        None = 0,
        P1_TwinCrossSlash = 1,
        P1_ScreenSidestepSlash = 2,
        P1_GuardCounter = 3,
        P1_ThrowWineCup = 4,
        P1_HiddenSleeveDart = 5,
        P2_WhirlingTwinFlurry = 6,
        P2_ChasingTwinThrust = 7,
        P2_BackstepDartVolley = 8,
        P2_DangerScissorLeap = 9,
        P2_DangerSweepSlash = 10
    }

    public enum ShizilouCombatEventKind
    {
        HeroHit = 0,
        HeroHeavyHit = 1,
        PerfectParry = 2,
        IronElbowCounter = 3,
        HeroGuarded = 4,
        HeroHurt = 5,
        HeroDodged = 6,
        PropSmashed = 7,
        ProjectileBlockedByProp = 8,
        BossPostureBroken = 9,
        BossEnteredFinisherKneel = 10,
        FinisherExecuted = 11
    }

    public readonly struct ShizilouCombatFeedbackEvent
    {
        public ShizilouCombatEventKind Kind { get; }
        public Vector3 WorldPosition { get; }
        public float CameraShakeAmplitude { get; }

        public ShizilouCombatFeedbackEvent(ShizilouCombatEventKind kind, Vector3 worldPosition, float cameraShakeAmplitude)
        {
            Kind = kind;
            WorldPosition = worldPosition;
            CameraShakeAmplitude = cameraShakeAmplitude;
        }
    }

    public struct ShizilouInputFrame
    {
        public Vector2 Move;
        public bool RunHeld;
        public bool LightAttackPressed;
        public bool LightAttackHeld;
        public bool GuardPressed;
        public bool GuardHeld;
        public bool DodgePressed;
        public bool SwitchWeaponPressed;
        public bool DrinkPressed;
        public bool InteractPressed;
        public bool InteractHeld;
        public bool FinisherPressed;
        public bool FinisherHeld;
        public bool SkipOrRetryPressed;
        public bool SkipOrRetryHeld;
    }

    public sealed class ShizilouArenaProp
    {
        public string Id { get; }
        public string DisplayName { get; }
        public ShizilouPropKind Kind { get; }
        public Vector3 InitialPosition { get; }
        public Vector2 HalfExtentsXZ { get; }
        public int MaxDurability { get; }

        public Vector3 Position { get; set; }
        public int Durability { get; set; }
        public bool IsHeldByHero { get; set; }
        public int RemainingSmashUses { get; set; }

        public bool IsIntact => Durability > 0 && !IsHeldByHero;
        public bool BlocksProjectiles =>
            IsIntact && (Kind == ShizilouPropKind.FoldingScreen || Kind == ShizilouPropKind.SideTable);
        public bool CanPickUp =>
            IsIntact && (Kind == ShizilouPropKind.WoodenStool || Kind == ShizilouPropKind.WineJar);

        public ShizilouArenaProp(
            string id,
            string displayName,
            ShizilouPropKind kind,
            Vector3 initialPosition,
            Vector2 halfExtentsXz,
            int maxDurability)
        {
            Id = id;
            DisplayName = displayName;
            Kind = kind;
            InitialPosition = initialPosition;
            HalfExtentsXZ = halfExtentsXz;
            MaxDurability = maxDurability;
            Reset();
        }

        public void Reset()
        {
            Position = InitialPosition;
            Durability = MaxDurability;
            IsHeldByHero = false;
            RemainingSmashUses = Kind == ShizilouPropKind.WoodenStool ? 3 : 1;
        }
    }

    public sealed class ShizilouProjectile
    {
        public string Id { get; }
        public bool IsWineCup { get; }
        public Vector3 Position { get; set; }
        public Vector3 Velocity { get; }
        public int Damage { get; }
        public int RemainingTicks { get; set; }

        public ShizilouProjectile(string id, bool isWineCup, Vector3 position, Vector3 velocity, int damage, int lifetimeTicks = 90)
        {
            Id = id;
            IsWineCup = isWineCup;
            Position = position;
            Velocity = velocity;
            Damage = damage;
            RemainingTicks = lifetimeTicks;
        }
    }

    public readonly struct HeroMoveSpec
    {
        public string Name { get; }
        public int ImpactTick { get; }
        public int TotalTicks { get; }
        public int CancelTick { get; }
        public int StaminaCost { get; }
        public float Reach { get; }
        public int BaseDamage { get; }
        public float BasePostureDamage { get; }
        public float Knockback { get; }
        public int HitstopFrames { get; }

        public HeroMoveSpec(
            string name,
            int impactTick,
            int totalTicks,
            int cancelTick,
            int staminaCost,
            float reach,
            int baseDamage,
            float basePostureDamage,
            float knockback,
            int hitstopFrames)
        {
            Name = name;
            ImpactTick = impactTick;
            TotalTicks = totalTicks;
            CancelTick = cancelTick;
            StaminaCost = staminaCost;
            Reach = reach;
            BaseDamage = baseDamage;
            BasePostureDamage = basePostureDamage;
            Knockback = knockback;
            HitstopFrames = hitstopFrames;
        }
    }

    /// <summary>
    /// 60Hz deterministic Boss posture controller wrapping Xingzhe.Player.PostureSystem
    /// with break stagger ticks, anti-infinite-stunlock rebrace protection, and disengage decay.
    /// </summary>
    public sealed class XimenPostureModel
    {
        public const float Capacity = 100f;
        public const float PerfectParryLoss = 36f;
        public const float IronElbowLoss = 36f;
        public const float PropSlamBonusLoss = 16f;
        public const int BreakStunTicks = 72;
        public const int RebraceProtectionTicks = 72;
        public const int DisengageDelayTicks = 120;
        public const float DisengageDistance = 3.8f;

        private readonly PostureSystem _posture = new PostureSystem(Capacity, decayPerSecond: 20f);
        private int _quietTicks;
        private int _rebraceTicks;
        private bool _armed = true;

        public float Strain => _posture.Current;
        public float Remaining => Capacity - _posture.Current;
        public bool IsBroken { get; private set; }
        public bool IsStaggerProtected => IsBroken || _rebraceTicks > 0;
        public bool CanBreak => _armed && !IsStaggerProtected;

        public bool ApplyPostureDamage(float amount)
        {
            if (amount <= 0f || !CanBreak)
                return false;

            _posture.AddPosture(amount);
            if (_posture.IsBroken)
            {
                IsBroken = true;
                _armed = false;
                _quietTicks = 0;
                return true;
            }
            return false;
        }

        public void ForceMaxStrainForFinisher()
        {
            _posture.ResetAfterBreak();
            _posture.AddPosture(Capacity);
            IsBroken = true;
            _armed = false;
            _quietTicks = 0;
        }

        public void RecoverAfterMissedFinisher()
        {
            _posture.ResetAfterBreak();
            _posture.AddPosture(Capacity * 0.25f);
            IsBroken = false;
            _rebraceTicks = RebraceProtectionTicks;
            _armed = true;
            _quietTicks = 0;
        }

        public void ResetFull()
        {
            _posture.ResetAfterBreak();
            IsBroken = false;
            _rebraceTicks = 0;
            _quietTicks = 0;
            _armed = true;
        }

        public void Step60Hz(bool bossStunned, bool disengaged)
        {
            if (IsBroken)
            {
                if (bossStunned) return;
                IsBroken = false;
                _posture.ResetAfterBreak();
                _posture.AddPosture(Capacity * 0.35f);
                _rebraceTicks = RebraceProtectionTicks;
                _armed = true;
            }
            else if (_rebraceTicks > 0)
            {
                _rebraceTicks--;
            }

            if (!disengaged)
            {
                _quietTicks = 0;
                return;
            }

            if (_quietTicks < DisengageDelayTicks)
            {
                _quietTicks++;
                return;
            }

            _posture.TickDecay(1f / 60f);
            if (Remaining >= 50f)
                _armed = true;
        }
    }

    /// <summary>
    /// Pure C# 60Hz deterministic spatial traversal and Wu Song vs. Ximen Qing P1/P2 combat engine.
    /// </summary>
    public sealed class ShizilouCombatSimulation
    {
        public const float TickDt = 1f / 60f;
        public const int P1BossMaxHp = 460;
        public const int P2BossMaxHp = 440;
        public const float P1BreakThresholdRatio = 0.45f;
        public const int GoldParryWindowFrames = 12;
        public const int WeaponSwitchCooldownFrames = 12;
        public const int FinisherWindowDurationTicks = 150;
        public const float FinisherMaxDistance = 2.6f;

        // Spatial anchors
        public static readonly Vector3 SpotShoemakerPos = new Vector3(4.80f, 0.00f, -5.20f);
        public static readonly Vector3 SpotYungePos = new Vector3(-4.40f, 0.00f, -4.00f);
        public static readonly Vector3 LobbyThresholdCenter = new Vector3(0.00f, 0.00f, 2.10f);
        public const float StairStartZ = 3.00f;
        public const float StairTopZ = 8.20f;
        public const float SecondFloorY = 3.90f;

        // 2F VIP Arena bounds: net 7.5m x 6.5m (x in [-3.75, 3.75], z in [2.25, 8.75])
        public const float P1MinX = -3.75f;
        public const float P1MaxX = 3.75f;
        public const float P1MinZ = 2.25f;
        public const float P1MaxZ = 8.75f;

        // 1F Crossroad Duel Arena bounds: 14.0m x 9.5m (x in [-7.0, 7.0], z in [-8.25, 1.25])
        public const float P2MinX = -7.00f;
        public const float P2MaxX = 7.00f;
        public const float P2MinZ = -8.25f;
        public const float P2MaxZ = 1.25f;

        private static readonly HeroMoveSpec[] ShortBladeCombo =
        {
            new HeroMoveSpec("斜劈", impactTick: 9, totalTicks: 24, cancelTick: 16, staminaCost: 11, reach: 2.20f, baseDamage: 24, basePostureDamage: 14f, knockback: 0.22f, hitstopFrames: 3),
            new HeroMoveSpec("回斩", impactTick: 10, totalTicks: 26, cancelTick: 18, staminaCost: 12, reach: 2.20f, baseDamage: 28, basePostureDamage: 17f, knockback: 0.28f, hitstopFrames: 3),
            new HeroMoveSpec("落刃", impactTick: 15, totalTicks: 34, cancelTick: 24, staminaCost: 16, reach: 2.30f, baseDamage: 38, basePostureDamage: 28f, knockback: 0.58f, hitstopFrames: 5)
        };

        private static readonly HeroMoveSpec[] UnarmedCombo =
        {
            new HeroMoveSpec("探拳", impactTick: 7, totalTicks: 18, cancelTick: 12, staminaCost: 8, reach: 1.60f, baseDamage: 15, basePostureDamage: 20f, knockback: 0.18f, hitstopFrames: 2),
            new HeroMoveSpec("寸劲直拳", impactTick: 8, totalTicks: 20, cancelTick: 14, staminaCost: 9, reach: 1.60f, baseDamage: 18, basePostureDamage: 23f, knockback: 0.25f, hitstopFrames: 3),
            new HeroMoveSpec("贴身重肘", impactTick: 11, totalTicks: 26, cancelTick: 18, staminaCost: 13, reach: 1.65f, baseDamage: 26, basePostureDamage: 34f, knockback: 0.80f, hitstopFrames: 5)
        };

        private static readonly HeroMoveSpec IronElbowCounterSpec =
            new HeroMoveSpec("铁肘反击", impactTick: 7, totalTicks: 19, cancelTick: 14, staminaCost: 8, reach: 2.35f, baseDamage: 40, basePostureDamage: XimenPostureModel.IronElbowLoss, knockback: 0.82f, hitstopFrames: 6);

        private static readonly HeroMoveSpec StoolSmashSpec =
            new HeroMoveSpec("坐墩重砸", impactTick: 9, totalTicks: 22, cancelTick: 16, staminaCost: 10, reach: 2.15f, baseDamage: 28, basePostureDamage: 34f, knockback: 0.85f, hitstopFrames: 5);

        private readonly List<ShizilouArenaProp> _p1Props = new List<ShizilouArenaProp>(7);
        private readonly List<ShizilouProjectile> _projectiles = new List<ShizilouProjectile>(8);
        private readonly List<ShizilouCombatFeedbackEvent> _frameEvents = new List<ShizilouCombatFeedbackEvent>(8);

        private int _enteredP2GourdSips = 5;
        private int _heroSwingRemaining;
        private int _heroComboStep;
        private int _heroComboChainTicks;
        private WuSongWeaponStance _lastAttackStance;
        private bool _currentSwingIsIronElbow;
        private bool _currentSwingIsPropSmash;
        private int _parryActiveTicks;
        private bool _parryArmedOnGoldTell;
        private int _riposteWindowTicks;
        private int _dodgeInvulnTicks;
        private int _dodgeRollTicks;
        private int _dodgeCooldownTicks;
        private Vector3 _dodgeDirection;
        private int _heroHurtTicks;
        private int _switchCooldownTicks;
        private int _staminaRegenDelayTicks;
        private int _feedbackTimerTicks;

        // Boss internal timers
        private int _bossTellTicks;
        private int _bossTellTotalTicks;
        private int _bossStrikeTicks;
        private int _bossRecoverTicks;
        private int _bossStunTicks;
        private int _bossDecisionGapTicks;
        private int _bossMoveCycleIndex;
        private int _bossVolleySecondDartTick;
        private int _bossGuardStanceTicks;
        private int _bossWineSoakedTicks;
        private int _finisherWindowTicks;
        private int _projectileCounter;

        public ShizilouQuestState Quest { get; }
        public DrunkSystem Drunk { get; } = new DrunkSystem();
        public CourageSystem Courage { get; }
        public HitstopController Hitstop { get; } = new HitstopController();
        public InputBuffer Buffer { get; } = new InputBuffer();
        public XimenPostureModel BossPosture { get; } = new XimenPostureModel();

        public int TotalTicks { get; private set; }
        public Vector3 HeroPosition { get; private set; }
        public Vector3 HeroForward { get; private set; } = Vector3.forward;
        public Vector3 BossPosition { get; private set; }
        public Vector3 BossForward { get; private set; } = Vector3.back;

        public int HeroMaxHp => Quest.Loadout.EffectiveMaxHp;
        public int HeroHp { get; private set; }
        public int HeroStamina { get; private set; } = 100;
        public int GourdSipsRemaining { get; private set; }
        public WuSongWeaponStance Stance { get; private set; } = WuSongWeaponStance.ShortBlade;
        public ShizilouArenaProp HeldProp { get; private set; }
        public HeroMoveSpec CurrentHeroMove { get; private set; }

        public bool IsHeroBlocking { get; private set; }
        public bool IsHeroDodging => _dodgeInvulnTicks > 0;
        public bool IsHeroAttacking => _heroSwingRemaining > 0;
        public bool IsHeroDefeated => IsCombatActive && HeroHp <= 0;
        public bool CanExecuteIronElbow => _riposteWindowTicks > 0 && Quest.Loadout.HasIronElbowCounter;
        public int RiposteWindowTicks => _riposteWindowTicks;
        public int ParryActiveTicks => _parryActiveTicks;
        public float StairClimbProgress { get; private set; }
        public float ExplorationCameraFov { get; private set; } = 62f;

        public int BossMaxHp { get; private set; } = P1BossMaxHp;
        public int BossHp { get; private set; } = P1BossMaxHp;
        public XimenMoveId BossCurrentMove { get; private set; }
        public bool IsBossInP2 => Quest.IsTrue("gate.p2_combat_active");
        public bool IsBossInP1 => Quest.IsTrue("gate.p1_combat_active");
        public bool IsCombatActive => (IsBossInP1 || IsBossInP2) && !Quest.IsCutscenePlaying;
        public bool IsBossDangerMoveActive =>
            IsCombatActive &&
            (BossCurrentMove == XimenMoveId.P2_DangerScissorLeap || BossCurrentMove == XimenMoveId.P2_DangerSweepSlash) &&
            (_bossTellTicks > 0 || _bossStrikeTicks > 0);
        public bool IsFinisherWindowOpen => IsBossInP2 && _finisherWindowTicks > 0 && !Quest.HasFlag("flag.p2_finisher_confirmed");
        public int FinisherWindowTicksRemaining => _finisherWindowTicks;
        public bool IsBossWineSoaked => _bossWineSoakedTicks > 0;

        public BossParryCue CurrentBossParryCue
        {
            get
            {
                if (!IsCombatActive || _bossTellTicks <= 0)
                    return BossParryCue.None;
                if (IsBossDangerMoveActive)
                    return BossParryCue.DangerUnblockable;
                if (!IsMoveParriable(BossCurrentMove))
                    return BossParryCue.None;
                return _bossTellTicks <= GoldParryWindowFrames ? BossParryCue.GoldWindow : BossParryCue.RedTell;
            }
        }

        public string FeedbackBanner => _feedbackTimerTicks > 0 ? _feedbackText : string.Empty;
        private string _feedbackText = string.Empty;

        public IReadOnlyList<ShizilouArenaProp> P1Props => _p1Props;
        public IReadOnlyList<ShizilouProjectile> Projectiles => _projectiles;
        public IReadOnlyList<ShizilouCombatFeedbackEvent> FrameEvents => _frameEvents;

        public ShizilouCombatSimulation(ShizilouQuestState quest)
        {
            Quest = quest ?? throw new ArgumentNullException(nameof(quest));
            Courage = new CourageSystem(Drunk);
            BuildP1ArenaProps();
            SyncWithQuestState(initialBoot: true);
        }

        private void BuildP1ArenaProps()
        {
            _p1Props.Clear();
            _p1Props.Add(new ShizilouArenaProp("prop.screen_west", "西侧木屏风", ShizilouPropKind.FoldingScreen,
                new Vector3(-1.55f, SecondFloorY, 5.10f), new Vector2(0.90f, 0.22f), maxDurability: 2));
            _p1Props.Add(new ShizilouArenaProp("prop.screen_east", "东侧木屏风", ShizilouPropKind.FoldingScreen,
                new Vector3(1.65f, SecondFloorY, 5.45f), new Vector2(0.90f, 0.22f), maxDurability: 2));
            _p1Props.Add(new ShizilouArenaProp("prop.side_table", "临窗副酒案", ShizilouPropKind.SideTable,
                new Vector3(-2.15f, SecondFloorY, 3.65f), new Vector2(0.70f, 0.40f), maxDurability: 2));
            _p1Props.Add(new ShizilouArenaProp("prop.stool_1", "木坐墩", ShizilouPropKind.WoodenStool,
                new Vector3(2.20f, SecondFloorY, 6.60f), new Vector2(0.28f, 0.28f), maxDurability: 1));
            _p1Props.Add(new ShizilouArenaProp("prop.stool_2", "圆木墩", ShizilouPropKind.WoodenStool,
                new Vector3(-2.45f, SecondFloorY, 6.80f), new Vector2(0.28f, 0.28f), maxDurability: 1));
            _p1Props.Add(new ShizilouArenaProp("prop.wine_jar_1", "泥封酒坛", ShizilouPropKind.WineJar,
                new Vector3(1.25f, SecondFloorY, 7.35f), new Vector2(0.26f, 0.26f), maxDurability: 1));
            _p1Props.Add(new ShizilouArenaProp("prop.wine_jar_2", "白瓷酒坛", ShizilouPropKind.WineJar,
                new Vector3(-0.95f, SecondFloorY, 7.50f), new Vector2(0.26f, 0.26f), maxDurability: 1));
        }

        public void SyncWithQuestState(bool initialBoot = false)
        {
            _projectiles.Clear();
            HeldProp = null;
            ResetHeroTransientTimers();
            ResetBossTransientTimers();

            if (Quest.HasFlag("flag.cutscene_ending_done"))
            {
                HeroPosition = ShizilouQuestState.Sz05HeroEnd;
                BossPosition = ShizilouQuestState.Sz05BossFallen;
                HeroForward = Vector3.left;
                HeroHp = HeroMaxHp;
                BossHp = 0;
                return;
            }

            if (Quest.HasCheckpoint("checkpoint.shizilou_street"))
            {
                SetupP2Arena(isRetry: false);
                return;
            }

            if (Quest.HasCheckpoint("checkpoint.shizilou_2f"))
            {
                SetupP1Arena();
                return;
            }

            HeroHp = HeroMaxHp;
            HeroStamina = 100;
            GourdSipsRemaining = Quest.Loadout.GourdCapacity;
            ResetDrunkToSober();
            HeroPosition = ShizilouQuestState.SpawnSz01Street;
            HeroForward = Vector3.forward;
            BossPosition = ShizilouQuestState.P1BossStart;
            BossForward = Vector3.forward;
            StairClimbProgress = 0f;
            ExplorationCameraFov = 62f;

            if (initialBoot)
                Quest.VisitSpot("spot.SZ01_crossroad");
        }

        public void SetupP1Arena()
        {
            _projectiles.Clear();
            HeldProp = null;
            foreach (ShizilouArenaProp prop in _p1Props)
                prop.Reset();

            ResetHeroTransientTimers();
            ResetBossTransientTimers();
            ResetDrunkToSober();

            HeroHp = HeroMaxHp;
            HeroStamina = 100;
            GourdSipsRemaining = Quest.Loadout.GourdCapacity;
            Stance = WuSongWeaponStance.ShortBlade;
            HeroPosition = ShizilouQuestState.P1HeroStart;
            BossPosition = ShizilouQuestState.P1BossStart;
            HeroForward = (BossPosition - HeroPosition).normalized;
            BossForward = (HeroPosition - BossPosition).normalized;

            BossMaxHp = P1BossMaxHp;
            BossHp = P1BossMaxHp;
            BossPosture.ResetFull();
            _bossDecisionGapTicks = 30;
            ExplorationCameraFov = 58f;

            Quest.SetDangerOrFinisherWindow(false);
            Quest.FireImmediate("event.sz03_p1_start", "combat_start");
        }

        public void SetupP2Arena(bool isRetry)
        {
            if (!isRetry)
                _enteredP2GourdSips = Mathf.Max(3, GourdSipsRemaining > 0 ? GourdSipsRemaining : Quest.Loadout.GourdCapacity);

            _projectiles.Clear();
            HeldProp = null;
            ResetHeroTransientTimers();
            ResetBossTransientTimers();
            ResetDrunkToSober();

            HeroHp = HeroMaxHp;
            HeroStamina = 100;
            GourdSipsRemaining = isRetry ? Mathf.Max(3, _enteredP2GourdSips) : Mathf.Max(3, _enteredP2GourdSips);
            Stance = WuSongWeaponStance.ShortBlade;
            HeroPosition = ShizilouQuestState.P2HeroStart;
            BossPosition = ShizilouQuestState.P2BossStart;
            HeroForward = (BossPosition - HeroPosition).normalized;
            BossForward = (HeroPosition - BossPosition).normalized;

            BossMaxHp = P2BossMaxHp;
            BossHp = P2BossMaxHp;
            BossPosture.ResetFull();
            _bossDecisionGapTicks = 24;
            ExplorationCameraFov = 60f;

            Quest.SetDangerOrFinisherWindow(false);
            if (!isRetry)
                Quest.FireImmediate("event.sz04_p2_start", "combat_start");
        }

        public string RetryFromLatestCheckpoint()
        {
            string cpId = Quest.RetryLatestCheckpoint();
            if (cpId == "checkpoint.shizilou_street")
                SetupP2Arena(isRetry: true);
            else
                SetupP1Arena();
            SetFeedback(cpId == "checkpoint.shizilou_street" ? "检查点 B · 长街再战" : "检查点 A · 二楼重开");
            return cpId;
        }

        public void JumpToCheckpoint(string checkpointId)
        {
            if (checkpointId == "checkpoint.shizilou_street")
                _enteredP2GourdSips = Quest.Loadout.GourdCapacity;
            Quest.JumpToCheckpointForTuning(checkpointId);
            if (checkpointId == "checkpoint.shizilou_street")
                SetupP2Arena(isRetry: false);
            else
                SetupP1Arena();
        }

        public void Tick60Hz(ShizilouInputFrame input)
        {
            _frameEvents.Clear();
            TotalTicks++;

            Quest.UpdateInputReleaseGate(
                skipHeld: input.SkipOrRetryHeld || input.SkipOrRetryPressed,
                attackHeld: input.LightAttackHeld || input.LightAttackPressed,
                interactHeld: input.InteractHeld || input.InteractPressed,
                finisherHeld: input.FinisherHeld || input.FinisherPressed);

            if (Quest.IsCutscenePlaying)
            {
                ShizilouEventResult? cutDone = Quest.StepCutscene(
                    TickDt,
                    skipPressed: input.SkipOrRetryPressed,
                    skipHeld: input.SkipOrRetryHeld || input.SkipOrRetryPressed,
                    attackHeld: input.LightAttackHeld || input.LightAttackPressed,
                    interactHeld: input.InteractHeld || input.InteractPressed);
                if (cutDone.HasValue)
                    OnCutsceneCommitted(cutDone.Value.EventId);
                return;
            }

            Quest.AdvanceFieldSubtitles(TickDt);

            if (Quest.AwaitInputRelease)
            {
                input.LightAttackPressed = false;
                input.GuardPressed = false;
                input.DodgePressed = false;
                input.SwitchWeaponPressed = false;
                input.DrinkPressed = false;
                input.InteractPressed = false;
                input.FinisherPressed = false;
                input.SkipOrRetryPressed = false;
            }

            if (Quest.HasFlag("flag.cutscene_ending_done"))
                return;

            if (!IsBossInP1 && !IsBossInP2)
            {
                StepExploration(input);
                return;
            }

            if (HeroHp <= 0)
            {
                if (input.SkipOrRetryPressed)
                {
                    RetryFromLatestCheckpoint();
                    if (input.SkipOrRetryHeld || input.SkipOrRetryPressed)
                        Quest.ArmInputDebounce();
                }
                return;
            }

            // Buffer presses even during Hitstop so player inputs during freeze frames never drop.
            BufferCombatInputs(input);

            if (Hitstop.ConsumeFrozenFrame())
                return;

            StepActiveCombat(input);
        }

        private void OnCutsceneCommitted(string cutsceneEventId)
        {
            if (cutsceneEventId == "event.sz02_trigger_cutscene_table")
            {
                SetupP1Arena();
            }
            else if (cutsceneEventId == "event.sz03_p1_break_threshold")
            {
                SetupP2Arena(isRetry: false);
            }
            else if (cutsceneEventId == "event.sz05_cangue_handoff")
            {
                _projectiles.Clear();
                HeroPosition = ShizilouQuestState.Sz05HeroEnd;
                BossPosition = ShizilouQuestState.Sz05BossFallen;
                Quest.SetDangerOrFinisherWindow(false);
            }
        }

        private void StepExploration(ShizilouInputFrame input)
        {
            Decrement(ref _switchCooldownTicks);
            Decrement(ref _feedbackTimerTicks);

            if (input.SwitchWeaponPressed && _switchCooldownTicks == 0)
            {
                Stance = Stance == WuSongWeaponStance.ShortBlade
                    ? WuSongWeaponStance.Unarmed
                    : WuSongWeaponStance.ShortBlade;
                _switchCooldownTicks = WeaponSwitchCooldownFrames;
                SetFeedback(Stance == WuSongWeaponStance.ShortBlade ? "切换：短刀" : "切换：拳脚");
            }

            Vector2 move = Vector2.ClampMagnitude(input.Move, 1f);
            float speed = input.RunHeld ? 5.4f : 3.6f;
            Vector3 next = HeroPosition + new Vector3(move.x, 0f, move.y) * (speed * TickDt);
            if (move.sqrMagnitude > 0.001f)
                HeroForward = new Vector3(move.x, 0f, move.y).normalized;

            // Before entering lobby (z < 1.8m), clamp to crossroad bounds; inside lobby/stairs, guide up 14-step stairs.
            if (next.z < 1.80f)
            {
                next.x = Mathf.Clamp(next.x, -7.2f, 7.2f);
                next.z = Mathf.Clamp(next.z, -11.2f, 1.80f);
                next.y = 0f;
                StairClimbProgress = 0f;
                ExplorationCameraFov = Mathf.Lerp(ExplorationCameraFov, 62f, 0.2f);

                if (Vector2.Distance(new Vector2(next.x, next.z), new Vector2(SpotShoemakerPos.x, SpotShoemakerPos.z)) <= 2.15f)
                    Quest.VisitSpot("spot.SZ01A_shoemaker");
                else if (Vector2.Distance(new Vector2(next.x, next.z), new Vector2(SpotYungePos.x, SpotYungePos.z)) <= 2.15f)
                    Quest.VisitSpot("spot.SZ01B_yunge_corner");
                else if (Quest.IsTrue("gate.shizilou_entry"))
                    Quest.VisitSpot("spot.SZ01_crossroad");
            }
            else
            {
                // Entering 1F doorway requires gate.shizilou_entry
                if (!Quest.IsTrue("gate.shizilou_entry"))
                {
                    next.z = 1.75f;
                    HeroPosition = next;
                    return;
                }

                bool wasStowed = Quest.LongWeaponStowed;
                Quest.VisitSpot("spot.SZ02_lobby_stairs");
                if (!wasStowed && Quest.LongWeaponStowed)
                    SetFeedback("哨棒收归背挂 · 限短刀与拳脚");

                if (next.z < StairStartZ)
                {
                    next.x = Mathf.Clamp(next.x, -4.2f, 3.2f);
                    next.y = 0f;
                    StairClimbProgress = 0f;
                    ExplorationCameraFov = 62f;
                }
                else
                {
                    // Narrow 14-step wall staircase (1.35m wide along west wall)
                    next.x = Mathf.Lerp(next.x, -3.65f, 0.25f);
                    next.x = Mathf.Clamp(next.x, -4.30f, -2.95f);
                    next.z = Mathf.Clamp(next.z, StairStartZ, StairTopZ + 0.1f);
                    StairClimbProgress = Mathf.Clamp01((next.z - StairStartZ) / (StairTopZ - StairStartZ));
                    next.y = StairClimbProgress * SecondFloorY;
                    ExplorationCameraFov = Mathf.Lerp(62f, 56f, StairClimbProgress);

                    if (StairClimbProgress >= 0.46f && !Quest.HasFlag("flag.stairs_overheard"))
                        Quest.FireImmediate("event.sz02_stairs_overhear", "climb_mid");

                    if (StairClimbProgress >= 0.98f && !Quest.HasFlag("flag.cutscene_table_done"))
                    {
                        HeroPosition = new Vector3(-3.40f, SecondFloorY, 7.60f);
                        Quest.BeginCutscene("event.sz02_trigger_cutscene_table",
                            skipHeldAtStart: input.SkipOrRetryHeld || input.SkipOrRetryPressed);
                        return;
                    }
                }
            }

            HeroPosition = next;

            if (input.InteractPressed)
                Quest.TryInteract();
        }

        private void BufferCombatInputs(ShizilouInputFrame input)
        {
            if (input.FinisherPressed) Buffer.Push(PlayerCommand.Finisher);
            if (input.GuardPressed) Buffer.Push(PlayerCommand.Guard);
            if (input.DodgePressed) Buffer.Push(PlayerCommand.Dodge);
            if (input.LightAttackPressed) Buffer.Push(PlayerCommand.Light);
            if (input.InteractPressed) Buffer.Push(PlayerCommand.Interact);
            if (input.DrinkPressed) Buffer.Push(PlayerCommand.Drink);
        }

        private void StepActiveCombat(ShizilouInputFrame input)
        {
            Buffer.Tick(TickDt);

            Decrement(ref _feedbackTimerTicks);
            Decrement(ref _switchCooldownTicks);
            Decrement(ref _parryActiveTicks);
            Decrement(ref _riposteWindowTicks);
            Decrement(ref _dodgeInvulnTicks);
            Decrement(ref _dodgeRollTicks);
            Decrement(ref _dodgeCooldownTicks);
            Decrement(ref _heroHurtTicks);
            Decrement(ref _heroComboChainTicks);
            Decrement(ref _staminaRegenDelayTicks);
            Decrement(ref _bossWineSoakedTicks);

            // DrunkSystem 60Hz bleed & 48f hiccup update
            HeroHp = Mathf.RoundToInt(Drunk.Tick(TickDt, HeroHp));

            // Keep danger/finisher subtitle suppression strictly synced before processing new signals
            SyncDangerSubtitleSuppression();

            // 1. Finisher check (highest priority in P2 kneeling red-dot window)
            if (IsFinisherWindowOpen &&
                (input.FinisherPressed || TryConsumeCommand(PlayerCommand.Finisher)) &&
                HorizontalDistance(HeroPosition, BossPosition) <= FinisherMaxDistance)
            {
                ExecutePlayerFinisher();
                return;
            }

            // 2. Weapon stance switch (C / Tab, 12f cooldown, allowed idle or during attack cancel window)
            if (input.SwitchWeaponPressed && _switchCooldownTicks == 0 && _heroHurtTicks == 0 && !Drunk.IsHiccupActive)
            {
                bool canSwitchCancel = _heroSwingRemaining == 0 || HeroMoveElapsedTicks >= CurrentHeroMove.CancelTick;
                if (canSwitchCancel)
                {
                    if (_heroSwingRemaining > 0)
                        _heroSwingRemaining = 0;
                    Stance = Stance == WuSongWeaponStance.ShortBlade
                        ? WuSongWeaponStance.Unarmed
                        : WuSongWeaponStance.ShortBlade;
                    _switchCooldownTicks = WeaponSwitchCooldownFrames;
                    SetFeedback(Stance == WuSongWeaponStance.ShortBlade ? "切刃：短刀" : "收刃：拳脚");
                }
            }

            // 3. Guard & Red-to-Gold Parry input
            bool hiccupLocked = Drunk.IsHiccupActive;
            if (!input.GuardHeld)
            {
                _parryActiveTicks = 0;
                _parryArmedOnGoldTell = false;
            }

            if ((input.GuardPressed || TryConsumeCommand(PlayerCommand.Guard)) &&
                !hiccupLocked && _heroHurtTicks == 0 && _dodgeRollTicks == 0 && _heroSwingRemaining == 0 && HeroStamina >= 6)
            {
                int parryFrames = Mathf.Max(GoldParryWindowFrames, Drunk.Modifiers.FeintCounterWindowFrames);
                _parryActiveTicks = parryFrames;
                SpendStamina(6);
                if (CurrentBossParryCue == BossParryCue.GoldWindow)
                    _parryArmedOnGoldTell = true;
            }

            IsHeroBlocking = input.GuardHeld && !hiccupLocked && HeroStamina > 0 &&
                             _heroHurtTicks == 0 && _heroSwingRemaining == 0 && _dodgeRollTicks == 0;

            if (_staminaRegenDelayTicks == 0 && !IsHeroBlocking)
                HeroStamina = Mathf.Min(100, HeroStamina + 1);

            // 4. Directional Dodge (Space, DrunkSystem modifies dodge invulnerability frames)
            if (!hiccupLocked && _dodgeCooldownTicks == 0 && _heroHurtTicks == 0 && HeroStamina >= 22 &&
                (_heroSwingRemaining == 0 || HeroMoveElapsedTicks >= CurrentHeroMove.CancelTick) &&
                (input.DodgePressed || TryConsumeCommand(PlayerCommand.Dodge)))
            {
                SpendStamina(22);
                _parryActiveTicks = 0;
                _parryArmedOnGoldTell = false;
                _heroSwingRemaining = 0;
                IsHeroBlocking = false;
                _dodgeInvulnTicks = Drunk.Modifiers.DodgeInvulnerabilityFrames;
                _dodgeRollTicks = 16;
                _dodgeCooldownTicks = 32;

                Vector2 mv = Vector2.ClampMagnitude(input.Move, 1f);
                if (mv.sqrMagnitude > 0.01f)
                    _dodgeDirection = new Vector3(mv.x, 0f, mv.y).normalized;
                else
                    _dodgeDirection = -HeroForward;
            }

            // 5. Environment prop pickup / throw (E) in P1
            if (!hiccupLocked && _heroHurtTicks == 0 && _heroSwingRemaining == 0 && _dodgeRollTicks == 0 &&
                (input.InteractPressed || TryConsumeCommand(PlayerCommand.Interact)))
            {
                TryHandleCombatPropInteract();
            }

            // 6. Wine Gourd drink (1 key -> +40 HP + DrunkSystem)
            if (!hiccupLocked && _heroHurtTicks == 0 && _heroSwingRemaining == 0 && _dodgeRollTicks == 0 &&
                GourdSipsRemaining > 0 && (input.DrinkPressed || TryConsumeCommand(PlayerCommand.Drink)))
            {
                GourdSipsRemaining--;
                HeroHp = Mathf.Min(HeroMaxHp, HeroHp + Quest.Loadout.GourdHealPerSip);
                Drunk.AddDrunk(30f, canStartHiccup: true);
                SetFeedback($"饮酒 +{Quest.Loadout.GourdHealPerSip}HP · {FormatDrunkTier(Drunk.CurrentTier)}");
            }

            // 7. Orientation lock toward Boss
            Vector3 toBoss = BossPosition - HeroPosition;
            toBoss.y = 0f;
            if (toBoss.sqrMagnitude > 0.0001f && _heroSwingRemaining == 0 && _dodgeRollTicks == 0)
                HeroForward = toBoss.normalized;

            // 8. Attack / Iron Elbow Counter / Held Prop Smash
            if (!hiccupLocked && _heroHurtTicks == 0 && _dodgeRollTicks == 0 &&
                (_heroSwingRemaining == 0 || HeroMoveElapsedTicks >= CurrentHeroMove.CancelTick))
            {
                bool wantAttack = input.LightAttackPressed || TryConsumeCommand(PlayerCommand.Light);
                if (wantAttack)
                    TryStartHeroAttack();
            }

            // 9. Hero Locomotion & Arena Clamping
            float moveSpeed = hiccupLocked || _heroHurtTicks > 0
                ? 0f
                : _heroSwingRemaining > 0
                    ? 1.35f
                    : IsHeroBlocking
                        ? 1.85f
                        : 4.20f;
            Vector2 moveVec = Vector2.ClampMagnitude(input.Move, 1f);
            Vector3 heroDelta = _dodgeRollTicks > 0
                ? _dodgeDirection * (7.8f * TickDt)
                : new Vector3(moveVec.x, 0f, moveVec.y) * (moveSpeed * TickDt);
            HeroPosition = ClampToActiveArena(HeroPosition + heroDelta);
            if (HeldProp != null)
                HeldProp.Position = HeroPosition + HeroForward * 0.45f + Vector3.up * 1.05f;

            // 10. Hero Active Swing Impact Resolution
            if (_heroSwingRemaining > 0)
            {
                _heroSwingRemaining--;
                if (HeroMoveElapsedTicks == CurrentHeroMove.ImpactTick)
                {
                    ResolveHeroAttackImpact();
                    if (Quest.IsCutscenePlaying)
                        return;
                }
            }

            // 11. Projectiles (Wine Cups / Hidden Sleeve Darts)
            StepProjectiles();

            // 12. Ximen Qing P1 / P2 State Machine
            StepBossAi();

            // Keep danger/finisher subtitle suppression strictly updated at end of frame
            SyncDangerSubtitleSuppression();
        }

        private int HeroMoveElapsedTicks => CurrentHeroMove.TotalTicks - _heroSwingRemaining;

        private bool TryConsumeCommand(PlayerCommand target) =>
            Buffer.TryConsume(cmd => cmd == target, out _);

        private void SpendStamina(int amount)
        {
            HeroStamina = Mathf.Max(0, HeroStamina - amount);
            _staminaRegenDelayTicks = 30;
        }

        private void TryHandleCombatPropInteract()
        {
            if (HeldProp != null)
            {
                ThrowHeldPropAtBoss();
                return;
            }

            if (!IsBossInP1)
                return;

            ShizilouArenaProp nearest = null;
            float bestDist = 1.90f;
            for (int i = 0; i < _p1Props.Count; i++)
            {
                ShizilouArenaProp prop = _p1Props[i];
                if (!prop.CanPickUp) continue;
                float d = HorizontalDistance(HeroPosition, prop.Position);
                if (d <= bestDist)
                {
                    bestDist = d;
                    nearest = prop;
                }
            }

            if (nearest != null)
            {
                nearest.IsHeldByHero = true;
                HeldProp = nearest;
                SetFeedback($"抄起{nearest.DisplayName}");
            }
        }

        private void ThrowHeldPropAtBoss()
        {
            if (HeldProp == null) return;
            ShizilouArenaProp prop = HeldProp;
            HeldProp = null;
            prop.IsHeldByHero = false;
            prop.Durability = 0;
            prop.Position = BossPosition;

            float dist = HorizontalDistance(HeroPosition, BossPosition);
            if (dist <= 7.0f && !IsFinisherWindowOpen)
            {
                int dmg = prop.Kind == ShizilouPropKind.WineJar ? 24 : 30;
                float postureDmg = prop.Kind == ShizilouPropKind.WineJar ? 28f : 34f;
                if (prop.Kind == ShizilouPropKind.WineJar)
                    _bossWineSoakedTicks = 300; // 5.0s wine vulnerability

                Hitstop.Request(4);
                _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.PropSmashed, BossPosition, 0.28f));
                ApplyDamageAndPostureToBoss(
                    hpDamage: dmg,
                    postureDamage: postureDmg,
                    stunTicks: 30,
                    knockback: 0.65f,
                    canInterruptBossMove: true,
                    feedbackLabel: prop.Kind == ShizilouPropKind.WineJar ? "砸碎酒坛 · 酒湿易伤" : "投掷木墩重创");
            }
            else
            {
                SetFeedback($"{prop.DisplayName}掷空碎裂");
            }
        }

        private void TryStartHeroAttack()
        {
            if (HeldProp != null)
            {
                if (HeldProp.Kind == ShizilouPropKind.WineJar)
                {
                    ThrowHeldPropAtBoss();
                    return;
                }

                if (HeroStamina < StoolSmashSpec.StaminaCost) return;
                SpendStamina(StoolSmashSpec.StaminaCost);
                CurrentHeroMove = StoolSmashSpec;
                _currentSwingIsPropSmash = true;
                _currentSwingIsIronElbow = false;
                _heroSwingRemaining = CurrentHeroMove.TotalTicks;
                IsHeroBlocking = false;
                return;
            }

            if (CanExecuteIronElbow)
            {
                if (HeroStamina < IronElbowCounterSpec.StaminaCost) return;
                SpendStamina(IronElbowCounterSpec.StaminaCost);
                _riposteWindowTicks = 0;
                CurrentHeroMove = IronElbowCounterSpec;
                _currentSwingIsIronElbow = true;
                _currentSwingIsPropSmash = false;
                _heroComboStep = 1;
                _heroSwingRemaining = CurrentHeroMove.TotalTicks;
                _heroComboChainTicks = CurrentHeroMove.TotalTicks + 24;
                IsHeroBlocking = false;
                return;
            }

            int nextStep = (_heroComboChainTicks > 0 && _lastAttackStance == Stance)
                ? (_heroComboStep % 3) + 1
                : 1;
            HeroMoveSpec[] table = Stance == WuSongWeaponStance.ShortBlade ? ShortBladeCombo : UnarmedCombo;
            HeroMoveSpec move = table[nextStep - 1];
            if (HeroStamina < move.StaminaCost) return;

            SpendStamina(move.StaminaCost);
            _lastAttackStance = Stance;
            _heroComboStep = nextStep;
            CurrentHeroMove = move;
            _currentSwingIsIronElbow = false;
            _currentSwingIsPropSmash = false;
            int extraHeavyRecovery = (nextStep == 3) ? Drunk.Modifiers.HeavyRecoveryExtraFrames : 0;
            _heroSwingRemaining = move.TotalTicks + extraHeavyRecovery;
            _heroComboChainTicks = _heroSwingRemaining + 26;
            IsHeroBlocking = false;
        }

        private void ResolveHeroAttackImpact()
        {
            // Damage nearby destructible screens/side-table in P1 on heavy swings or prop smashes
            if (IsBossInP1 && (_currentSwingIsPropSmash || _currentSwingIsIronElbow || _heroComboStep == 3))
            {
                Vector3 strikePoint = HeroPosition + HeroForward * 1.35f;
                DamageNearbyScreens(strikePoint, radius: 1.20f, amount: 1);
            }

            if (_currentSwingIsPropSmash && HeldProp != null)
            {
                HeldProp.RemainingSmashUses--;
                if (HeldProp.RemainingSmashUses <= 0)
                {
                    HeldProp.IsHeldByHero = false;
                    HeldProp.Durability = 0;
                    HeldProp = null;
                }
            }

            float dist = HorizontalDistance(HeroPosition, BossPosition);
            if (dist > CurrentHeroMove.Reach + 0.15f)
                return;

            // If Boss is in P2 kneeling finisher window, regular strikes do not steal the player's finisher kill!
            if (IsFinisherWindowOpen)
            {
                SetFeedback("按 R / 鼠标中键 亲手破防处决！");
                return;
            }

            // Check P1 Ximen Guard-Counter stance against non-riposte light attacks
            if (IsBossInP1 && _bossGuardStanceTicks > 0 && !_currentSwingIsIronElbow && !_currentSwingIsPropSmash && _heroComboStep < 3)
            {
                _bossGuardStanceTicks = 0;
                BossCurrentMove = XimenMoveId.P1_GuardCounter;
                _bossTellTotalTicks = 20;
                _bossTellTicks = 20;
                Hitstop.Request(3);
                SetFeedback("西门庆架刀反撩！");
                return;
            }

            float dmgMult = Drunk.Modifiers.DamageMultiplier * (_bossWineSoakedTicks > 0 ? 1.15f : 1.0f);
            float postureMult = Drunk.Modifiers.PostureDamageMultiplier;

            // Narrow-corridor blade hindrance when tightly jammed against pillar/wall/screen in 2F
            bool crampedBlade = IsBossInP1 && Stance == WuSongWeaponStance.ShortBlade &&
                                !_currentSwingIsIronElbow && !_currentSwingIsPropSmash && IsHeroCrampedAgainstObstacle();
            if (crampedBlade)
                dmgMult *= 0.85f;

            int finalHpDamage = Mathf.Max(1, Mathf.RoundToInt(CurrentHeroMove.BaseDamage * dmgMult));
            float finalPostureDamage = CurrentHeroMove.BasePostureDamage * postureMult;

            Courage.Add(_currentSwingIsIronElbow ? 28f : 12f);
            Hitstop.Request(CurrentHeroMove.HitstopFrames);

            if (_currentSwingIsIronElbow)
            {
                _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.IronElbowCounter, BossPosition, 0.36f));
                if (IsBossInP1)
                    Quest.FireImmediate("event.sz03_parry_elbow", "combat_signal", signal: "parry_iron_elbow");
            }
            else
            {
                ShizilouCombatEventKind evtKind = (_heroComboStep == 3 || _currentSwingIsPropSmash)
                    ? ShizilouCombatEventKind.HeroHeavyHit
                    : ShizilouCombatEventKind.HeroHit;
                _frameEvents.Add(new ShizilouCombatFeedbackEvent(evtKind, BossPosition, _heroComboStep == 3 ? 0.22f : 0.12f));
            }

            string label = crampedBlade
                ? $"{CurrentHeroMove.Name}(窄间碍刃) -{finalHpDamage}"
                : $"{CurrentHeroMove.Name} -{finalHpDamage}";

            ApplyDamageAndPostureToBoss(
                hpDamage: finalHpDamage,
                postureDamage: finalPostureDamage,
                stunTicks: _currentSwingIsIronElbow ? 44 : (_heroComboStep == 3 || _currentSwingIsPropSmash ? 26 : 11),
                knockback: CurrentHeroMove.Knockback,
                canInterruptBossMove: _currentSwingIsIronElbow || _currentSwingIsPropSmash || _heroComboStep == 3 || _bossTellTicks == 0,
                feedbackLabel: label);
        }

        public void ApplyDamageAndPostureToBoss(
            int hpDamage,
            float postureDamage,
            int stunTicks,
            float knockback,
            bool canInterruptBossMove,
            string feedbackLabel = null)
        {
            // Apply knockback & check P1 screen/table collision slam (+16 bonus posture damage)
            if (knockback > 0.01f)
            {
                Vector3 pushDir = (BossPosition - HeroPosition);
                pushDir.y = 0f;
                pushDir = pushDir.sqrMagnitude > 0.0001f ? pushDir.normalized : HeroForward;
                Vector3 desiredPos = BossPosition + pushDir * knockback;

                if (IsBossInP1 && TryCheckScreenCollision(desiredPos, radius: 0.55f, out ShizilouArenaProp hitProp))
                {
                    DamageProp(hitProp, 1);
                    postureDamage += XimenPostureModel.PropSlamBonusLoss;
                    feedbackLabel = (feedbackLabel ?? "撞击") + " · 撞屏破架+16";
                }

                BossPosition = ClampToActiveArena(desiredPos);
            }

            int nextHp = Mathf.Max(0, BossHp - Mathf.Max(0, hpDamage));
            BossHp = nextHp;

            bool postureJustBroke = BossPosture.ApplyPostureDamage(postureDamage);
            if (postureJustBroke)
            {
                _bossTellTicks = 0;
                _bossStrikeTicks = 0;
                _bossRecoverTicks = 0;
                _bossGuardStanceTicks = 0;
                _bossStunTicks = XimenPostureModel.BreakStunTicks;
                _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.BossPostureBroken, BossPosition, 0.34f));
            }
            else if (!BossPosture.IsStaggerProtected && canInterruptBossMove && !IsBossDangerMoveActive)
            {
                _bossTellTicks = 0;
                _bossStrikeTicks = 0;
                _bossStunTicks = Mathf.Max(_bossStunTicks, stunTicks);
            }

            if (!string.IsNullOrEmpty(feedbackLabel))
                SetFeedback(feedbackLabel);

            // Check P1 -> Cutscene 2 (破窗) threshold: HP <= 45% or posture broken near threshold (<= 52%)
            if (IsBossInP1)
            {
                int thresholdHp = Mathf.CeilToInt(BossMaxHp * P1BreakThresholdRatio);
                bool brokenNearThreshold = postureJustBroke && BossHp <= Mathf.CeilToInt(BossMaxHp * 0.52f);
                if (BossHp <= thresholdHp || brokenNearThreshold)
                {
                    BossHp = Mathf.Min(BossHp, thresholdHp);
                    TriggerP1BreakWindowCutscene();
                    return;
                }
            }

            // Check P2 -> Finisher Red-Dot Kneeling Window (never auto-kill without player's own finisher!)
            if (IsBossInP2)
            {
                bool lethalPostureCollapse = postureJustBroke && BossHp <= Mathf.CeilToInt(BossMaxHp * 0.18f);
                if (BossHp <= 0 || lethalPostureCollapse)
                {
                    EnterBossFinisherKneelingWindow();
                }
            }
        }

        public void TriggerP1BreakWindowCutscene(bool skipHeldAtStart = false)
        {
            _projectiles.Clear();
            HeldProp = null;
            ResetBossTransientTimers();
            Quest.SetDangerOrFinisherWindow(false);
            Quest.BeginCutscene("event.sz03_p1_break_threshold", skipHeldAtStart);
        }

        public void EnterBossFinisherKneelingWindow()
        {
            BossHp = 0;
            BossPosture.ForceMaxStrainForFinisher();
            _projectiles.Clear();
            _bossTellTicks = 0;
            _bossStrikeTicks = 0;
            _bossRecoverTicks = 0;
            _bossStunTicks = 0;
            _bossVolleySecondDartTick = 0;
            BossCurrentMove = XimenMoveId.None;
            _finisherWindowTicks = FinisherWindowDurationTicks;
            Quest.SetDangerOrFinisherWindow(true);
            _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.BossEnteredFinisherKneel, BossPosition, 0.30f));
            SetFeedback("破防！贴近按 R / 鼠标中键 处决");
        }

        private void ExecutePlayerFinisher()
        {
            _finisherWindowTicks = 0;
            BossHp = 0;
            Hitstop.Request(8);
            _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.FinisherExecuted, BossPosition, 0.45f));
            Quest.SetDangerOrFinisherWindow(false);
            ShizilouEventResult? fin = Quest.FireImmediate("event.sz04_finisher_confirm", "finisher");
            if (fin.HasValue)
            {
                Quest.BeginCutscene("event.sz05_cangue_handoff", skipHeldAtStart: false);
            }
        }

        private void StepProjectiles()
        {
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                ShizilouProjectile proj = _projectiles[i];
                Vector3 prevPos = proj.Position;
                Vector3 nextPos = prevPos + proj.Velocity * TickDt;
                proj.Position = nextPos;
                proj.RemainingTicks--;

                // Check 2F intact screens & side table blocking projectiles
                if (IsBossInP1 && TrySegmentHitBlockingProp(prevPos, nextPos, out ShizilouArenaProp blocker))
                {
                    DamageProp(blocker, 1);
                    _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.ProjectileBlockedByProp, nextPos, 0.14f));
                    SetFeedback($"{blocker.DisplayName}挡下暗器");
                    Quest.FireImmediate("event.sz03_hidden_dart", "combat_signal", signal: "evade_or_deflect_dart");
                    _projectiles.RemoveAt(i);
                    continue;
                }

                // Check hit against Wu Song
                float distToHero = HorizontalDistance(nextPos, HeroPosition);
                if (distToHero <= 0.62f)
                {
                    _projectiles.RemoveAt(i);
                    if (IsHeroDodging)
                    {
                        _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.HeroDodged, HeroPosition, 0f));
                        SetFeedback("闪避暗器");
                        if (IsBossInP1)
                            Quest.FireImmediate("event.sz03_hidden_dart", "combat_signal", signal: "evade_or_deflect_dart");
                        continue;
                    }

                    if (_parryActiveTicks > 0 || IsHeroBlocking)
                    {
                        bool perfect = _parryActiveTicks > 0;
                        if (perfect)
                        {
                            Hitstop.Request(3);
                            _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.PerfectParry, HeroPosition, 0.16f));
                            SetFeedback("拨落冷箭！");
                        }
                        else
                        {
                            SpendStamina(10);
                            ApplyDamageToHero(Mathf.Max(2, proj.Damage / 5), stagger: false);
                            SetFeedback("格挡暗器");
                        }
                        if (IsBossInP1)
                            Quest.FireImmediate("event.sz03_hidden_dart", "combat_signal", signal: "evade_or_deflect_dart");
                        continue;
                    }

                    ApplyDamageToHero(proj.Damage, stagger: true);
                    continue;
                }

                if (proj.RemainingTicks <= 0 || !IsInsideActiveArena(nextPos, margin: 0.6f))
                {
                    _projectiles.RemoveAt(i);
                }
            }
        }

        private void StepBossAi()
        {
            // Handle P2 Finisher Red-Dot Kneeling countdown & recovery on timeout
            if (_finisherWindowTicks > 0)
            {
                _finisherWindowTicks--;
                if (_finisherWindowTicks == 0 && !Quest.HasFlag("flag.p2_finisher_confirmed"))
                {
                    BossHp = Mathf.Max(1, Mathf.RoundToInt(BossMaxHp * 0.15f));
                    BossPosture.RecoverAfterMissedFinisher();
                    _bossDecisionGapTicks = 28;
                    Quest.SetDangerOrFinisherWindow(false);
                    SetFeedback("西门庆喘息挣脱！");
                }
                return;
            }

            // Keep minimum body separation
            float dist = HorizontalDistance(HeroPosition, BossPosition);
            if (dist < 0.85f)
            {
                Vector3 push = BossPosition - HeroPosition;
                push.y = 0f;
                push = push.sqrMagnitude > 0.0001f ? push.normalized : -HeroForward;
                BossPosition = ClampToActiveArena(HeroPosition + push * 0.85f);
                dist = HorizontalDistance(HeroPosition, BossPosition);
            }

            Vector3 toHero = HeroPosition - BossPosition;
            toHero.y = 0f;
            if (toHero.sqrMagnitude > 0.0001f && _bossStunTicks == 0)
                BossForward = toHero.normalized;

            Decrement(ref _bossRecoverTicks);
            Decrement(ref _bossStunTicks);
            Decrement(ref _bossStrikeTicks);
            Decrement(ref _bossDecisionGapTicks);
            Decrement(ref _bossGuardStanceTicks);

            // Second dart of P2 backstep volley
            if (_bossVolleySecondDartTick > 0)
            {
                _bossVolleySecondDartTick--;
                if (_bossVolleySecondDartTick == 0 && _bossStunTicks == 0)
                    SpawnBossProjectile(isWineCup: false, speed: 12.5f, damage: 20, lateralAngleDeg: 3.5f);
            }

            bool disengaged = dist > XimenPostureModel.DisengageDistance && _bossTellTicks == 0 && _bossStrikeTicks == 0;
            BossPosture.Step60Hz(_bossStunTicks > 0, disengaged);

            // Crisp Perfect Parry when player presses Guard inside the Gold Parry Window within melee reach
            if (_bossTellTicks > 0 &&
                CurrentBossParryCue == BossParryCue.GoldWindow &&
                _parryArmedOnGoldTell &&
                dist <= GetBossMoveReach(BossCurrentMove) + 0.35f &&
                _bossTellTicks <= 4)
            {
                ResolvePerfectParryOnBoss();
                return;
            }

            if (_bossTellTicks > 0)
            {
                _bossTellTicks--;
                if (_bossTellTicks == 0)
                    ResolveBossMoveImpact();
                return;
            }

            if (_bossStunTicks > 0 || _bossRecoverTicks > 0 || _bossStrikeTicks > 0 || _bossGuardStanceTicks > 0)
                return;

            // Choose next move or chase Wu Song
            if (_bossDecisionGapTicks == 0)
            {
                if (TryChooseAndStartBossMove(dist))
                    return;
            }

            float chaseSpeed = IsBossInP2 ? 5.1f : 3.7f;
            if (dist > 1.75f)
            {
                Vector3 nextBoss = BossPosition + BossForward * (chaseSpeed * TickDt);
                BossPosition = ClampToActiveArena(nextBoss);
            }
        }

        private bool TryChooseAndStartBossMove(float dist)
        {
            if (IsBossInP1)
            {
                bool separatedByScreen = TrySegmentHitBlockingProp(BossPosition, HeroPosition, out _);
                if (dist >= 3.15f || separatedByScreen || (_bossMoveCycleIndex % 4 == 3))
                {
                    _bossMoveCycleIndex++;
                    bool cup = (_bossMoveCycleIndex % 2 == 0);
                    StartBossMove(cup ? XimenMoveId.P1_ThrowWineCup : XimenMoveId.P1_HiddenSleeveDart, windupTicks: 22);
                    // Backstep slightly on ranged hidden weapon
                    BossPosition = ClampToActiveArena(BossPosition - BossForward * 0.65f);
                    return true;
                }

                if (dist <= 2.35f)
                {
                    int pick = _bossMoveCycleIndex++ % 3;
                    if (pick == 0)
                    {
                        StartBossMove(XimenMoveId.P1_TwinCrossSlash, windupTicks: 30);
                    }
                    else if (pick == 1)
                    {
                        Vector3 side = new Vector3(-BossForward.z, 0f, BossForward.x);
                        BossPosition = ClampToActiveArena(BossPosition + side * 0.95f);
                        StartBossMove(XimenMoveId.P1_ScreenSidestepSlash, windupTicks: 28);
                    }
                    else
                    {
                        _bossGuardStanceTicks = 22;
                        _bossDecisionGapTicks = 30;
                        BossCurrentMove = XimenMoveId.P1_GuardCounter;
                    }
                    return true;
                }
                return false;
            }
            else
            {
                // P2 Street Desperation Move Pool
                if (dist >= 3.40f || (_bossMoveCycleIndex % 5 == 2))
                {
                    _bossMoveCycleIndex++;
                    BossPosition = ClampToActiveArena(BossPosition - BossForward * 1.30f);
                    StartBossMove(XimenMoveId.P2_BackstepDartVolley, windupTicks: 20);
                    Quest.FireImmediate("event.sz04_dart_volley", "combat_signal", signal: "ximen_dart_volley");
                    return true;
                }

                if (dist <= 2.75f)
                {
                    int pick = _bossMoveCycleIndex++ % 4;
                    switch (pick)
                    {
                        case 0:
                            StartBossMove(XimenMoveId.P2_WhirlingTwinFlurry, windupTicks: 26);
                            break;
                        case 1:
                            StartBossMove(XimenMoveId.P2_DangerScissorLeap, windupTicks: 34);
                            break;
                        case 2:
                            StartBossMove(XimenMoveId.P2_ChasingTwinThrust, windupTicks: 24);
                            break;
                        default:
                            StartBossMove(XimenMoveId.P2_DangerSweepSlash, windupTicks: 32);
                            break;
                    }
                    return true;
                }
                return false;
            }
        }

        public void ForceStartBossMoveForTest(XimenMoveId moveId, int windupTicks = 28)
        {
            _bossStunTicks = 0;
            _bossRecoverTicks = 0;
            _bossStrikeTicks = 0;
            _bossGuardStanceTicks = 0;
            StartBossMove(moveId, windupTicks);
            SyncDangerSubtitleSuppression();
        }

        private void StartBossMove(XimenMoveId moveId, int windupTicks)
        {
            BossCurrentMove = moveId;
            _bossTellTotalTicks = windupTicks;
            _bossTellTicks = windupTicks;
            _parryArmedOnGoldTell = false;
        }

        private void ResolvePerfectParryOnBoss()
        {
            _parryActiveTicks = 0;
            _parryArmedOnGoldTell = false;
            _bossTellTicks = 0;
            _bossStrikeTicks = 0;
            _bossRecoverTicks = 30;
            _bossDecisionGapTicks = 26;
            _riposteWindowTicks = 48;

            Hitstop.Request(6);
            Courage.Add(22f);
            _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.PerfectParry, HeroPosition, 0.32f));

            bool broke = BossPosture.ApplyPostureDamage(XimenPostureModel.PerfectParryLoss);
            if (broke)
            {
                _bossStunTicks = XimenPostureModel.BreakStunTicks;
                _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.BossPostureBroken, BossPosition, 0.36f));
                if (IsBossInP2 && BossHp <= Mathf.CeilToInt(BossMaxHp * 0.18f))
                {
                    EnterBossFinisherKneelingWindow();
                    return;
                }
            }
            else if (!BossPosture.IsStaggerProtected)
            {
                _bossStunTicks = 46;
            }

            SetFeedback(Quest.Loadout.HasIronElbowCounter ? "精准弹反！按左键 铁肘反击" : "精准弹反！");
        }

        private void ResolveBossMoveImpact()
        {
            XimenMoveId move = BossCurrentMove;
            _bossStrikeTicks = 10;

            // Ranged hidden weapon spawns
            if (move == XimenMoveId.P1_ThrowWineCup || move == XimenMoveId.P1_HiddenSleeveDart)
            {
                bool cup = move == XimenMoveId.P1_ThrowWineCup;
                SpawnBossProjectile(isWineCup: cup, speed: cup ? 10.5f : 12.0f, damage: cup ? 18 : 22, lateralAngleDeg: 0f);
                _bossRecoverTicks = 26;
                _bossDecisionGapTicks = 26;
                return;
            }

            if (move == XimenMoveId.P2_BackstepDartVolley)
            {
                SpawnBossProjectile(isWineCup: false, speed: 12.5f, damage: 20, lateralAngleDeg: -3.5f);
                _bossVolleySecondDartTick = 10;
                _bossRecoverTicks = 28;
                _bossDecisionGapTicks = 24;
                return;
            }

            // Melee lunge step
            float lunge = (move == XimenMoveId.P2_DangerScissorLeap || move == XimenMoveId.P2_ChasingTwinThrust) ? 0.85f : 0.40f;
            BossPosition = ClampToActiveArena(BossPosition + BossForward * lunge);

            bool isDanger = move == XimenMoveId.P2_DangerScissorLeap || move == XimenMoveId.P2_DangerSweepSlash;
            _bossRecoverTicks = isDanger ? 38 : (IsBossInP2 ? 24 : 30);
            _bossDecisionGapTicks = IsBossInP2 ? 18 : 26;

            float reach = GetBossMoveReach(move);
            float dist = HorizontalDistance(HeroPosition, BossPosition);
            if (dist > reach || IsHeroDodging)
            {
                if (IsHeroDodging && dist <= reach + 0.6f)
                {
                    _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.HeroDodged, HeroPosition, 0f));
                    SetFeedback(isDanger ? "闪过危招 · 抢攻后摇！" : "闪身避开");
                }
                _parryArmedOnGoldTell = false;
                return;
            }

            // Parriable melee attack vs Perfect Parry / Normal Guard
            if (!isDanger && IsMoveParriable(move))
            {
                if ((_parryActiveTicks > 0 || _parryArmedOnGoldTell) && IsHeroBlocking)
                {
                    ResolvePerfectParryOnBoss();
                    return;
                }

                int rawDmg = GetBossMoveDamage(move);
                if (IsHeroBlocking && HeroStamina >= 16)
                {
                    SpendStamina(16);
                    Hitstop.Request(2);
                    _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.HeroGuarded, HeroPosition, 0.10f));
                    ApplyDamageToHero(Mathf.Max(3, rawDmg / 5), stagger: false);
                    SetFeedback("架刀格挡");
                    return;
                }

                ApplyDamageToHero(rawDmg, stagger: true);
                return;
            }

            // Unblockable Red 危 Move: pierces guard & parry completely!
            int dangerDamage = GetBossMoveDamage(move);
            IsHeroBlocking = false;
            _parryActiveTicks = 0;
            _parryArmedOnGoldTell = false;
            ApplyDamageToHero(dangerDamage, stagger: true, isDangerCrush: true);
        }

        private void SpawnBossProjectile(bool isWineCup, float speed, int damage, float lateralAngleDeg)
        {
            Vector3 dir = HeroPosition - BossPosition;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : BossForward;
            if (Mathf.Abs(lateralAngleDeg) > 0.01f)
                dir = Quaternion.Euler(0f, lateralAngleDeg, 0f) * dir;

            Vector3 spawnPos = BossPosition + dir * 0.55f + Vector3.up * 1.15f;
            _projectileCounter++;
            _projectiles.Add(new ShizilouProjectile(
                id: $"proj.{_projectileCounter}",
                isWineCup: isWineCup,
                position: spawnPos,
                velocity: dir * speed,
                damage: damage));
        }

        private void ApplyDamageToHero(int rawDamage, bool stagger, bool isDangerCrush = false)
        {
            float immediate = Drunk.ApplyIncomingDamage(Mathf.Max(0, rawDamage));
            int deducted = Mathf.RoundToInt(immediate);
            HeroHp = Mathf.Max(0, HeroHp - deducted);

            if (stagger)
            {
                bool poiseResisted = Drunk.Modifiers.GrantsLowPoise && !isDangerCrush && rawDamage <= 24;
                if (!poiseResisted)
                {
                    _heroHurtTicks = isDangerCrush ? 24 : 18;
                    _heroSwingRemaining = 0;
                    _heroComboChainTicks = 0;
                }
                Hitstop.Request(isDangerCrush ? 5 : 3);
                _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.HeroHurt, HeroPosition, isDangerCrush ? 0.34f : 0.20f));
                SetFeedback(isDangerCrush ? $"危招破防 -{deducted}" : $"受击 -{deducted}");
            }
        }

        private void SyncDangerSubtitleSuppression()
        {
            bool shouldSuppress = IsBossDangerMoveActive || IsFinisherWindowOpen;
            if (Quest.DangerOrFinisherActive != shouldSuppress)
                Quest.SetDangerOrFinisherWindow(shouldSuppress);
        }

        private void DamageNearbyScreens(Vector3 point, float radius, int amount)
        {
            for (int i = 0; i < _p1Props.Count; i++)
            {
                ShizilouArenaProp prop = _p1Props[i];
                if (!prop.BlocksProjectiles) continue;
                if (HorizontalDistance(point, prop.Position) <= radius + Mathf.Max(prop.HalfExtentsXZ.x, prop.HalfExtentsXZ.y))
                {
                    DamageProp(prop, amount);
                }
            }
        }

        private void DamageProp(ShizilouArenaProp prop, int amount)
        {
            if (prop == null || prop.Durability <= 0) return;
            prop.Durability = Mathf.Max(0, prop.Durability - amount);
            if (prop.Durability == 0)
            {
                _frameEvents.Add(new ShizilouCombatFeedbackEvent(ShizilouCombatEventKind.PropSmashed, prop.Position, 0.25f));
                if (prop.Kind == ShizilouPropKind.FoldingScreen || prop.Kind == ShizilouPropKind.SideTable)
                {
                    Quest.FireImmediate("event.sz03_smash_screen", "combat_signal", signal: "prop_screen_smashed");
                }
            }
        }

        private bool TryCheckScreenCollision(Vector3 pos, float radius, out ShizilouArenaProp hitProp)
        {
            for (int i = 0; i < _p1Props.Count; i++)
            {
                ShizilouArenaProp prop = _p1Props[i];
                if (!prop.BlocksProjectiles) continue;
                float dx = Mathf.Abs(pos.x - prop.Position.x);
                float dz = Mathf.Abs(pos.z - prop.Position.z);
                if (dx <= prop.HalfExtentsXZ.x + radius && dz <= prop.HalfExtentsXZ.y + radius)
                {
                    hitProp = prop;
                    return true;
                }
            }
            hitProp = null;
            return false;
        }

        private bool TrySegmentHitBlockingProp(Vector3 a, Vector3 b, out ShizilouArenaProp blocker)
        {
            const int samples = 6;
            for (int s = 1; s <= samples; s++)
            {
                Vector3 p = Vector3.Lerp(a, b, s / (float)samples);
                if (TryCheckScreenCollision(p, radius: 0.14f, out blocker))
                    return true;
            }
            blocker = null;
            return false;
        }

        private bool IsHeroCrampedAgainstObstacle()
        {
            if (HeroPosition.x <= P1MinX + 0.45f || HeroPosition.x >= P1MaxX - 0.45f ||
                HeroPosition.z <= P1MinZ + 0.45f || HeroPosition.z >= P1MaxZ - 0.45f)
                return true;
            return TryCheckScreenCollision(HeroPosition, radius: 0.48f, out _);
        }

        private Vector3 ClampToActiveArena(Vector3 pos)
        {
            if (IsBossInP1)
            {
                pos.x = Mathf.Clamp(pos.x, P1MinX, P1MaxX);
                pos.z = Mathf.Clamp(pos.z, P1MinZ, P1MaxZ);
                pos.y = SecondFloorY;
                return pos;
            }

            pos.x = Mathf.Clamp(pos.x, P2MinX, P2MaxX);
            pos.z = Mathf.Clamp(pos.z, P2MinZ, P2MaxZ);
            pos.y = 0.00f;
            return pos;
        }

        private bool IsInsideActiveArena(Vector3 pos, float margin)
        {
            if (IsBossInP1)
                return pos.x >= P1MinX - margin && pos.x <= P1MaxX + margin &&
                       pos.z >= P1MinZ - margin && pos.z <= P1MaxZ + margin;
            return pos.x >= P2MinX - margin && pos.x <= P2MaxX + margin &&
                   pos.z >= P2MinZ - margin && pos.z <= P2MaxZ + margin;
        }

        private static bool IsMoveParriable(XimenMoveId move)
        {
            switch (move)
            {
                case XimenMoveId.P1_TwinCrossSlash:
                case XimenMoveId.P1_ScreenSidestepSlash:
                case XimenMoveId.P1_GuardCounter:
                case XimenMoveId.P2_WhirlingTwinFlurry:
                case XimenMoveId.P2_ChasingTwinThrust:
                    return true;
                default:
                    return false;
            }
        }

        private static float GetBossMoveReach(XimenMoveId move)
        {
            switch (move)
            {
                case XimenMoveId.P1_TwinCrossSlash: return 2.25f;
                case XimenMoveId.P1_ScreenSidestepSlash: return 2.35f;
                case XimenMoveId.P1_GuardCounter: return 2.20f;
                case XimenMoveId.P2_WhirlingTwinFlurry: return 2.50f;
                case XimenMoveId.P2_ChasingTwinThrust: return 2.65f;
                case XimenMoveId.P2_DangerScissorLeap: return 2.75f;
                case XimenMoveId.P2_DangerSweepSlash: return 2.55f;
                default: return 2.20f;
            }
        }

        private static int GetBossMoveDamage(XimenMoveId move)
        {
            switch (move)
            {
                case XimenMoveId.P1_TwinCrossSlash: return 26;
                case XimenMoveId.P1_ScreenSidestepSlash: return 24;
                case XimenMoveId.P1_GuardCounter: return 25;
                case XimenMoveId.P2_WhirlingTwinFlurry: return 30;
                case XimenMoveId.P2_ChasingTwinThrust: return 32;
                case XimenMoveId.P2_DangerScissorLeap: return 44;
                case XimenMoveId.P2_DangerSweepSlash: return 38;
                default: return 24;
            }
        }

        public static string FormatDrunkTier(DrunkTier tier)
        {
            switch (tier)
            {
                case DrunkTier.Tipsy: return "微醺";
                case DrunkTier.Exhilarated: return "酣畅";
                case DrunkTier.Wasted: return "酩酊";
                default: return "清醒";
            }
        }

        public static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void ResetDrunkToSober()
        {
            if (Drunk.CurrentDrunk > 0f && !Drunk.IsHiccupActive)
                Drunk.ConsumeDrunk(Drunk.CurrentDrunk);
            else if (Drunk.IsHiccupActive)
            {
                Drunk.Tick(2.0f);
                Drunk.ConsumeDrunk(Drunk.CurrentDrunk);
            }
        }

        private void ResetHeroTransientTimers()
        {
            while (Hitstop.ConsumeFrozenFrame()) { }
            Buffer.TryConsume(_ => true, out _);
            _heroSwingRemaining = 0;
            _heroComboStep = 0;
            _heroComboChainTicks = 0;
            _currentSwingIsIronElbow = false;
            _currentSwingIsPropSmash = false;
            _parryActiveTicks = 0;
            _parryArmedOnGoldTell = false;
            _riposteWindowTicks = 0;
            _dodgeInvulnTicks = 0;
            _dodgeRollTicks = 0;
            _dodgeCooldownTicks = 0;
            _heroHurtTicks = 0;
            _switchCooldownTicks = 0;
            _staminaRegenDelayTicks = 0;
            IsHeroBlocking = false;
        }

        private void ResetBossTransientTimers()
        {
            BossCurrentMove = XimenMoveId.None;
            _bossTellTicks = 0;
            _bossTellTotalTicks = 0;
            _bossStrikeTicks = 0;
            _bossRecoverTicks = 0;
            _bossStunTicks = 0;
            _bossGuardStanceTicks = 0;
            _bossVolleySecondDartTick = 0;
            _bossWineSoakedTicks = 0;
            _finisherWindowTicks = 0;
        }

        private void SetFeedback(string message)
        {
            _feedbackText = message ?? string.Empty;
            _feedbackTimerTicks = 75;
        }

        private static void Decrement(ref int timer)
        {
            if (timer > 0) timer--;
        }
    }
}

using System;
using UnityEngine;

namespace Xingzhe.ShizilouStory
{
    /// <summary>
    /// Playable out-of-the-box two-stage 3D graybox combat driver for Lion Tower (2F narrow parlor &amp; 1F street arena):
    /// supports WASD move, LMB blade/fist combos, C/Tab stance switch, RMB/F guard &amp; Red-to-Gold Iron Elbow counter,
    /// Space dodge, E improvised stool/jar smash, Q wine gourd sip, and R manual finisher execution.
    /// </summary>
    public sealed class ShizilouGrayboxCombat : IShizilouCombatBridge
    {
        public const int DefaultHeroMaxHp = 132;
        public const int Phase1BossMaxHp = 220;
        public const int Phase1BreakThresholdHp = 99; // <= 45% of 220
        public const int Phase2BossMaxHp = 200;
        public const int BossMaxPostureValue = 100;
        public const float FinisherWindowDuration = 1.50f; // 90f @ 60fps
        public const float FinisherMaxDistance = 2.15f;
        public const float SwitchCooldownSeconds = 0.20f; // 12f @ 60fps

        ShizilouCombatStage stage = ShizilouCombatStage.Inactive;
        ShizilouWeaponStance weaponStance = ShizilouWeaponStance.ShortBlade;
        ShizilouWeaponStance baseStanceBeforeProp = ShizilouWeaponStance.ShortBlade;
        ShizilouBossCue bossCue = ShizilouBossCue.None;

        Vector3 heroPos;
        Quaternion heroRot = Quaternion.Euler(0f, 180f, 0f);
        Vector3 bossPos;
        Quaternion bossRot = Quaternion.identity;

        int heroHp = DefaultHeroMaxHp;
        int heroMaxHp = DefaultHeroMaxHp;
        int gourdSips = 5;
        int gourdMaxSips = 5;
        int gourdHealPerSip = 40;
        int drunkValue;
        float hiccupLockTimer;

        int bossHp = Phase1BossMaxHp;
        int bossMaxHp = Phase1BossMaxHp;
        int bossPosture;
        float bossWetVulnerableTimer;

        // 2F destructible environment props
        int screenLeftHp = 2;
        int screenRightHp = 2;
        int sideTableHp = 2;
        int improvisedUsesLeft;
        int remainingPickableProps = 2;

        // Hero action timers
        float attackCooldown;
        float switchCooldown;
        float dodgeTimer;
        float dodgeCooldown;
        float parryWindowTimer;
        float parryCounterReadyTimer;

        // Boss AI pattern state
        int bossPatternStep;
        float bossActionTimer;
        float finisherTimer;
        bool bossStrikeResolvedInCurrentCycle;

        // Single tracked dart/cup projectile for deterministic collision & instant cutscene cleanup
        bool projectileActive;
        Vector3 projectilePos;
        Vector3 projectileVelocity;
        int projectileDamage;
        bool projectileIsPhase2Volley;

        bool dangerSilent;

        public ShizilouCombatStage Stage => stage;
        public ShizilouWeaponStance CurrentWeaponStance => weaponStance;
        public bool IsDangerOrFinisherActive => dangerSilent;

        public event Action Phase1BreakWindowThresholdReached;
        public event Action Phase2FinisherVictoryConfirmed;
        public event Action HeroDefeated;
        public event Action<bool> DangerOrFinisherSilenceChanged;
        public event Action<ShizilouWeaponStance> WeaponStanceSwitched;
        public event Action ParryIronElbowCounterLanded;
        public event Action ScreenOrSideTableSmashed;
        public event Action HiddenDartEvadedOrDeflected;
        public event Action StreetDartVolleyTriggered;

        public bool IsLeftScreenIntact => screenLeftHp > 0;
        public bool IsRightScreenIntact => screenRightHp > 0;
        public bool IsSideTableIntact => sideTableHp > 0;

        public void EnterPhase1(Vector3 heroStart, Vector3 bossStart, int gourdCapacity, int gourdHealPerSipValue, bool restoreProps)
        {
            stage = ShizilouCombatStage.Phase1UpperFloor;
            weaponStance = ShizilouWeaponStance.ShortBlade;
            baseStanceBeforeProp = ShizilouWeaponStance.ShortBlade;
            improvisedUsesLeft = 0;

            heroPos = heroStart;
            bossPos = bossStart;
            FaceEachOther();

            heroMaxHp = DefaultHeroMaxHp;
            heroHp = heroMaxHp;
            gourdMaxSips = Mathf.Max(1, gourdCapacity);
            gourdSips = gourdMaxSips;
            gourdHealPerSip = Mathf.Max(1, gourdHealPerSipValue);
            drunkValue = 0;
            hiccupLockTimer = 0f;

            bossMaxHp = Phase1BossMaxHp;
            bossHp = bossMaxHp;
            bossPosture = 0;
            bossWetVulnerableTimer = 0f;

            if (restoreProps)
            {
                screenLeftHp = 2;
                screenRightHp = 2;
                sideTableHp = 2;
                remainingPickableProps = 2;
            }

            ResetActionTimers();
            bossPatternStep = 0;
            bossActionTimer = 0.85f;
            SetBossCue(ShizilouBossCue.None);
        }

        public void EnterPhase2(Vector3 heroStart, Vector3 bossStart, int minGuaranteedSips)
        {
            stage = ShizilouCombatStage.Phase2Street;
            if (weaponStance == ShizilouWeaponStance.ImprovisedProp)
                weaponStance = baseStanceBeforeProp;
            improvisedUsesLeft = 0;

            heroPos = heroStart;
            bossPos = bossStart;
            FaceEachOther();

            heroHp = heroMaxHp;
            gourdSips = Mathf.Clamp(Mathf.Max(minGuaranteedSips, gourdSips), 0, gourdMaxSips);
            drunkValue = Mathf.Min(drunkValue, 60);
            hiccupLockTimer = 0f;

            bossMaxHp = Phase2BossMaxHp;
            bossHp = bossMaxHp;
            bossPosture = 0;
            bossWetVulnerableTimer = 0f;

            ResetActionTimers();
            bossPatternStep = 0;
            bossActionTimer = 0.90f;
            SetBossCue(ShizilouBossCue.None);
        }

        public void SuspendForCutscene()
        {
            projectileActive = false;
            parryCounterReadyTimer = 0f;
            finisherTimer = 0f;
            SetBossCue(ShizilouBossCue.None);
            stage = ShizilouCombatStage.Inactive;
        }

        void ResetActionTimers()
        {
            attackCooldown = 0f;
            switchCooldown = 0f;
            dodgeTimer = 0f;
            dodgeCooldown = 0f;
            parryWindowTimer = 0f;
            parryCounterReadyTimer = 0f;
            finisherTimer = 0f;
            projectileActive = false;
            bossStrikeResolvedInCurrentCycle = false;
        }

        void SetBossCue(ShizilouBossCue nextCue)
        {
            bossCue = nextCue;
            bool shouldSilence = nextCue == ShizilouBossCue.ParryRedWarning ||
                                 nextCue == ShizilouBossCue.ParryGoldWindow ||
                                 nextCue == ShizilouBossCue.UnblockableDangerThrust ||
                                 nextCue == ShizilouBossCue.DartVolley ||
                                 nextCue == ShizilouBossCue.FinisherExposed ||
                                 stage == ShizilouCombatStage.FinisherWindow;
            if (dangerSilent != shouldSilence)
            {
                dangerSilent = shouldSilence;
                DangerOrFinisherSilenceChanged?.Invoke(dangerSilent);
            }
        }

        void FaceEachOther()
        {
            var toBoss = bossPos - heroPos;
            toBoss.y = 0f;
            if (toBoss.sqrMagnitude > 0.0001f)
            {
                heroRot = Quaternion.LookRotation(toBoss.normalized, Vector3.up);
                bossRot = Quaternion.LookRotation((-toBoss).normalized, Vector3.up);
            }
        }

        public ShizilouCombatHudSnapshot GetSnapshot()
        {
            int intactScreens = (screenLeftHp > 0 ? 1 : 0) + (screenRightHp > 0 ? 1 : 0);
            bool finisherReady = stage == ShizilouCombatStage.FinisherWindow &&
                                 Vector3.Distance(heroPos, bossPos) <= FinisherMaxDistance;
            return new ShizilouCombatHudSnapshot(
                stage,
                weaponStance,
                bossCue,
                heroPos,
                heroRot,
                bossPos,
                bossRot,
                heroHp,
                heroMaxHp,
                gourdSips,
                gourdMaxSips,
                gourdHealPerSip,
                drunkValue,
                bossHp,
                bossMaxHp,
                bossPosture,
                BossMaxPostureValue,
                dangerSilent,
                parryCounterReadyTimer > 0f,
                finisherReady,
                finisherTimer,
                intactScreens,
                sideTableHp > 0,
                projectileActive,
                projectilePos);
        }

        public void TickCombat(in ShizilouCombatInput input, float deltaTime)
        {
            if (stage != ShizilouCombatStage.Phase1UpperFloor &&
                stage != ShizilouCombatStage.Phase2Street &&
                stage != ShizilouCombatStage.FinisherWindow)
            {
                return;
            }

            float dt = Mathf.Clamp(deltaTime, 0f, 0.10f);
            bool upperFloor = stage == ShizilouCombatStage.Phase1UpperFloor;

            // Advance hero timers
            if (attackCooldown > 0f) attackCooldown = Mathf.Max(0f, attackCooldown - dt);
            if (switchCooldown > 0f) switchCooldown = Mathf.Max(0f, switchCooldown - dt);
            if (dodgeTimer > 0f) dodgeTimer = Mathf.Max(0f, dodgeTimer - dt);
            if (dodgeCooldown > 0f) dodgeCooldown = Mathf.Max(0f, dodgeCooldown - dt);
            if (parryWindowTimer > 0f) parryWindowTimer = Mathf.Max(0f, parryWindowTimer - dt);
            if (parryCounterReadyTimer > 0f) parryCounterReadyTimer = Mathf.Max(0f, parryCounterReadyTimer - dt);
            if (bossWetVulnerableTimer > 0f) bossWetVulnerableTimer = Mathf.Max(0f, bossWetVulnerableTimer - dt);
            if (drunkValue > 0 && hiccupLockTimer <= 0f)
                drunkValue = Mathf.Max(0, drunkValue - Mathf.FloorToInt(dt * 3f));

            if (hiccupLockTimer > 0f)
                hiccupLockTimer = Mathf.Max(0f, hiccupLockTimer - dt);

            // Movement
            if (hiccupLockTimer <= 0f && input.Move.sqrMagnitude > 0.0001f)
            {
                float moveSpeed = dodgeTimer > 0f ? 7.2f : 4.6f;
                var planarStep = new Vector3(input.Move.x, 0f, input.Move.y);
                if (planarStep.sqrMagnitude > 1f) planarStep.Normalize();
                heroPos = ShizilouMap.ClampToCombatArena(heroPos + planarStep * (moveSpeed * dt), upperFloor);
            }

            FaceEachOther();

            // Dodge
            if (hiccupLockTimer <= 0f && input.DodgePressed && dodgeCooldown <= 0f)
            {
                dodgeTimer = 0.28f;
                dodgeCooldown = 0.55f;
                Vector3 dodgeDir = input.Move.sqrMagnitude > 0.01f
                    ? new Vector3(input.Move.x, 0f, input.Move.y).normalized
                    : (heroRot * Vector3.right);
                heroPos = ShizilouMap.ClampToCombatArena(heroPos + dodgeDir * 1.15f, upperFloor);
            }

            // Parry press arms fresh precision parry window
            if (hiccupLockTimer <= 0f && input.ParryPressed)
            {
                parryWindowTimer = 0.28f;
                if (bossCue == ShizilouBossCue.ParryGoldWindow)
                {
                    ResolveSuccessfulGoldParry();
                }
            }

            // Switch short blade <-> unarmed (C / Tab, 12f non-freezing cooldown)
            if (input.SwitchWeaponPressed && switchCooldown <= 0f)
            {
                switchCooldown = SwitchCooldownSeconds;
                if (weaponStance == ShizilouWeaponStance.ImprovisedProp)
                {
                    improvisedUsesLeft = 0;
                    weaponStance = baseStanceBeforeProp;
                }
                else
                {
                    weaponStance = weaponStance == ShizilouWeaponStance.ShortBlade
                        ? ShizilouWeaponStance.Unarmed
                        : ShizilouWeaponStance.ShortBlade;
                    baseStanceBeforeProp = weaponStance;
                }
                WeaponStanceSwitched?.Invoke(weaponStance);
            }

            // Pick up wooden stool / wine jar on 2F
            if (upperFloor && hiccupLockTimer <= 0f && input.PickPropPressed &&
                weaponStance != ShizilouWeaponStance.ImprovisedProp && remainingPickableProps > 0)
            {
                remainingPickableProps--;
                baseStanceBeforeProp = weaponStance;
                weaponStance = ShizilouWeaponStance.ImprovisedProp;
                improvisedUsesLeft = 3;
                WeaponStanceSwitched?.Invoke(weaponStance);
            }

            // Wine gourd sip ("酒 · 胆 · 破")
            if (hiccupLockTimer <= 0f && input.DrinkPressed && gourdSips > 0 && heroHp < heroMaxHp)
            {
                gourdSips--;
                heroHp = Mathf.Min(heroMaxHp, heroHp + gourdHealPerSip);
                drunkValue = Mathf.Min(100, drunkValue + 30);
                if (drunkValue >= 100)
                {
                    hiccupLockTimer = 0.80f; // 48f @ 60fps hiccup opening
                    drunkValue = 45;
                }
            }

            // Finisher window check (Phase 2 red-dot manual execution: NEVER auto-finishes!)
            if (stage == ShizilouCombatStage.FinisherWindow)
            {
                if (hiccupLockTimer <= 0f && input.FinisherPressed &&
                    Vector3.Distance(heroPos, bossPos) <= FinisherMaxDistance)
                {
                    stage = ShizilouCombatStage.Victory;
                    SetBossCue(ShizilouBossCue.None);
                    Phase2FinisherVictoryConfirmed?.Invoke();
                    return;
                }

                finisherTimer -= dt;
                if (finisherTimer <= 0f)
                {
                    // Timeout recovery per design doc: Ximen rolls & recovers 25% posture + 1 HP
                    bossHp = 1;
                    bossPosture = Mathf.RoundToInt(BossMaxPostureValue * 0.75f);
                    stage = ShizilouCombatStage.Phase2Street;
                    bossActionTimer = 0.75f;
                    SetBossCue(ShizilouBossCue.None);
                }
                return;
            }

            // Hero attack / Iron Elbow counter
            if (hiccupLockTimer <= 0f && input.AttackPressed && attackCooldown <= 0f)
            {
                PerformHeroAttack(upperFloor);
                if (stage != ShizilouCombatStage.Phase1UpperFloor && stage != ShizilouCombatStage.Phase2Street)
                    return;
            }

            // Tick projectile in flight
            if (projectileActive)
                TickProjectile(in input, upperFloor, dt);

            // Tick Ximen Qing Boss FSM
            TickBossAi(in input, upperFloor, dt);
        }

        void ResolveSuccessfulGoldParry()
        {
            parryCounterReadyTimer = 0.85f;
            bossStrikeResolvedInCurrentCycle = true;
            bossPosture = Mathf.Min(BossMaxPostureValue, bossPosture + 14);
            SetBossCue(ShizilouBossCue.None);
        }

        void PerformHeroAttack(bool upperFloor)
        {
            float dist = Vector3.Distance(heroPos, bossPos);
            float drunkMultiplier = drunkValue >= 60 ? 1.25f : (drunkValue >= 25 ? 1.12f : 1.0f);
            if (bossWetVulnerableTimer > 0f) drunkMultiplier *= 1.18f;

            // Precision Gold Parry -> Iron Elbow Counter (wusong_iron_elbow_counter)
            if (parryCounterReadyTimer > 0f && dist <= 2.75f)
            {
                parryCounterReadyTimer = 0f;
                attackCooldown = 0.22f;
                SetBossCue(ShizilouBossCue.None);

                int elbowDmg = Mathf.RoundToInt(34f * drunkMultiplier);
                bossHp = Mathf.Max(0, bossHp - elbowDmg);
                bossPosture = Mathf.Min(BossMaxPostureValue, bossPosture + 36);

                Vector3 knockDir = (bossPos - heroPos);
                knockDir.y = 0f;
                if (knockDir.sqrMagnitude < 0.001f) knockDir = -Vector3.forward;
                bossPos = ShizilouMap.ClampToCombatArena(bossPos + knockDir.normalized * 0.65f, upperFloor);

                if (upperFloor) CheckBossWallPropCollision();
                ParryIronElbowCounterLanded?.Invoke();
                CheckBossThresholds(upperFloor, isHeavyHit: true);
                return;
            }

            float reach = weaponStance == ShizilouWeaponStance.ShortBlade ? 2.35f
                        : weaponStance == ShizilouWeaponStance.ImprovisedProp ? 2.50f
                        : 1.95f;

            attackCooldown = weaponStance == ShizilouWeaponStance.Unarmed ? 0.14f : 0.24f;
            if (dist > reach) return;

            int hpDamage;
            int postureDamage;
            bool heavy = false;

            switch (weaponStance)
            {
                case ShizilouWeaponStance.ShortBlade:
                    // Short blade: x1.10 HP damage efficiency, slightly penalized if pressed tight against 2F screen/pillar
                    bool crampedByProp = upperFloor && NearIntact2FProp(heroPos, 0.85f);
                    float bladeFactor = crampedByProp ? 0.85f : 1.10f;
                    hpDamage = Mathf.RoundToInt(26f * bladeFactor * drunkMultiplier);
                    postureDamage = Mathf.RoundToInt(14f * drunkMultiplier);
                    break;

                case ShizilouWeaponStance.Unarmed:
                    // Unarmed: fast 7f startup, x1.20 posture break, knocks Ximen toward screens/side table
                    hpDamage = Mathf.RoundToInt(19f * drunkMultiplier);
                    postureDamage = Mathf.RoundToInt(22f * 1.20f * drunkMultiplier);
                    Vector3 pushDir = (bossPos - heroPos);
                    pushDir.y = 0f;
                    if (pushDir.sqrMagnitude > 0.001f)
                        bossPos = ShizilouMap.ClampToCombatArena(bossPos + pushDir.normalized * 0.55f, upperFloor);
                    if (upperFloor && CheckBossWallPropCollision())
                    {
                        postureDamage += 16; // +16 bonus impact posture break
                        heavy = true;
                    }
                    break;

                default: // ImprovisedProp (wooden stool / wine jar)
                    hpDamage = Mathf.RoundToInt(30f * drunkMultiplier);
                    postureDamage = Mathf.RoundToInt(30f * drunkMultiplier);
                    bossWetVulnerableTimer = 5.0f;
                    heavy = true;
                    improvisedUsesLeft--;
                    if (improvisedUsesLeft <= 0)
                    {
                        weaponStance = baseStanceBeforeProp;
                        WeaponStanceSwitched?.Invoke(weaponStance);
                    }
                    break;
            }

            bossHp = Mathf.Max(0, bossHp - hpDamage);
            bossPosture = Mathf.Min(BossMaxPostureValue, bossPosture + postureDamage);
            CheckBossThresholds(upperFloor, heavy || postureDamage >= 24);
        }

        bool NearIntact2FProp(Vector3 pos, float radius)
        {
            float r2 = radius * radius;
            if (screenLeftHp > 0 && HorizontalSqr(pos, ShizilouMap.ScreenLeft2FPos) <= r2) return true;
            if (screenRightHp > 0 && HorizontalSqr(pos, ShizilouMap.ScreenRight2FPos) <= r2) return true;
            if (sideTableHp > 0 && HorizontalSqr(pos, ShizilouMap.SideTable2FPos) <= r2) return true;
            return false;
        }

        bool CheckBossWallPropCollision()
        {
            const float hitRadiusSqr = 1.15f * 1.15f;
            if (screenLeftHp > 0 && HorizontalSqr(bossPos, ShizilouMap.ScreenLeft2FPos) <= hitRadiusSqr)
            {
                DamageProp(ref screenLeftHp);
                return true;
            }
            if (screenRightHp > 0 && HorizontalSqr(bossPos, ShizilouMap.ScreenRight2FPos) <= hitRadiusSqr)
            {
                DamageProp(ref screenRightHp);
                return true;
            }
            if (sideTableHp > 0 && HorizontalSqr(bossPos, ShizilouMap.SideTable2FPos) <= hitRadiusSqr)
            {
                DamageProp(ref sideTableHp);
                return true;
            }
            return false;
        }

        void DamageProp(ref int propHp)
        {
            if (propHp <= 0) return;
            propHp--;
            if (propHp == 0)
                ScreenOrSideTableSmashed?.Invoke();
        }

        void CheckBossThresholds(bool upperFloor, bool isHeavyHit)
        {
            if (upperFloor)
            {
                bool hpThreshold = bossHp <= Phase1BreakThresholdHp;
                bool postureBreak = bossPosture >= BossMaxPostureValue && isHeavyHit;
                if (hpThreshold || postureBreak)
                {
                    SuspendForCutscene();
                    Phase1BreakWindowThresholdReached?.Invoke();
                }
                return;
            }

            // Phase 2 street duel: enter manual red-dot FinisherWindow when HP hits 0 and posture breaks
            if (bossHp <= 0)
            {
                bossHp = 0;
                bossPosture = BossMaxPostureValue;
                projectileActive = false;
                stage = ShizilouCombatStage.FinisherWindow;
                finisherTimer = FinisherWindowDuration;
                SetBossCue(ShizilouBossCue.FinisherExposed);
            }
        }

        void TickProjectile(in ShizilouCombatInput input, bool upperFloor, float dt)
        {
            projectilePos += projectileVelocity * dt;

            // 2F intact screens or side table can block one thrown cup / sleeve dart
            if (upperFloor)
            {
                if (screenLeftHp > 0 && HorizontalSqr(projectilePos, ShizilouMap.ScreenLeft2FPos) <= 0.85f * 0.85f)
                {
                    projectileActive = false;
                    DamageProp(ref screenLeftHp);
                    return;
                }
                if (screenRightHp > 0 && HorizontalSqr(projectilePos, ShizilouMap.ScreenRight2FPos) <= 0.85f * 0.85f)
                {
                    projectileActive = false;
                    DamageProp(ref screenRightHp);
                    return;
                }
                if (sideTableHp > 0 && HorizontalSqr(projectilePos, ShizilouMap.SideTable2FPos) <= 0.80f * 0.80f)
                {
                    projectileActive = false;
                    DamageProp(ref sideTableHp);
                    return;
                }
            }

            float distToHero = Vector3.Distance(
                new Vector3(projectilePos.x, heroPos.y, projectilePos.z),
                heroPos);

            if (distToHero <= 0.72f)
            {
                projectileActive = false;
                if (dodgeTimer > 0f || input.ParryHeld || parryWindowTimer > 0f)
                {
                    if (!projectileIsPhase2Volley)
                        HiddenDartEvadedOrDeflected?.Invoke();
                    return;
                }
                ApplyDamageToHero(projectileDamage);
                return;
            }

            var bounds = upperFloor ? ShizilouMap.UpperParlorArena : ShizilouMap.StreetDuelArena;
            if (!bounds.Contains(new Vector2(projectilePos.x, projectilePos.z)))
            {
                projectileActive = false;
                if (!projectileIsPhase2Volley && dodgeTimer > 0f)
                    HiddenDartEvadedOrDeflected?.Invoke();
            }
        }

        void TickBossAi(in ShizilouCombatInput input, bool upperFloor, float dt)
        {
            bossActionTimer -= dt;
            float dist = Vector3.Distance(heroPos, bossPos);

            // Approach hero between combo cycles
            if (bossCue == ShizilouBossCue.None && dist > 2.05f)
            {
                Vector3 dir = (heroPos - bossPos);
                dir.y = 0f;
                bossPos = ShizilouMap.ClampToCombatArena(bossPos + dir.normalized * (3.2f * dt), upperFloor);
            }

            if (bossActionTimer > 0f)
            {
                // Active Gold Parry Window check if player pressed parry right inside the gold window
                if (bossCue == ShizilouBossCue.ParryGoldWindow && parryWindowTimer > 0f)
                {
                    ResolveSuccessfulGoldParry();
                }
                return;
            }

            // Advance Boss AI cycle
            if (upperFloor)
                AdvancePhase1Pattern(in input);
            else
                AdvancePhase2Pattern(in input);
        }

        void AdvancePhase1Pattern(in ShizilouCombatInput input)
        {
            // Cycle:
            // 0 -> ParryRedWarning (0.35s)
            // 1 -> ParryGoldWindow (0.28s)
            // 2 -> Twin-blade strike resolve -> recover (0.70s)
            // 3 -> Backstep > 3.5m & HiddenDartWindup (0.35s) -> fire cup/sleeve dart -> recover (0.85s)
            switch (bossPatternStep)
            {
                case 0:
                    bossStrikeResolvedInCurrentCycle = false;
                    SetBossCue(ShizilouBossCue.ParryRedWarning);
                    bossActionTimer = 0.35f;
                    bossPatternStep = 1;
                    break;

                case 1:
                    SetBossCue(ShizilouBossCue.ParryGoldWindow);
                    bossActionTimer = 0.28f;
                    bossPatternStep = 2;
                    if (parryWindowTimer > 0f)
                        ResolveSuccessfulGoldParry();
                    break;

                case 2:
                    if (!bossStrikeResolvedInCurrentCycle)
                    {
                        if (Vector3.Distance(heroPos, bossPos) <= 2.35f && dodgeTimer <= 0f)
                        {
                            int dmg = input.ParryHeld ? 8 : 22;
                            ApplyDamageToHero(dmg);
                        }
                    }
                    SetBossCue(ShizilouBossCue.None);
                    bossActionTimer = 0.70f;
                    bossPatternStep = 3;
                    break;

                default:
                    // Step back to >= 3.5m and fire sleeve dart / thrown cup
                    Vector3 retreatDir = (bossPos - heroPos);
                    retreatDir.y = 0f;
                    if (retreatDir.sqrMagnitude < 0.001f) retreatDir = -Vector3.forward;
                    bossPos = ShizilouMap.ClampToCombatArena(heroPos + retreatDir.normalized * 3.75f, upperFloorStage: true);
                    FireProjectile(damage: 18, speed: 9.5f, isPhase2Volley: false);
                    SetBossCue(ShizilouBossCue.HiddenDartWindup);
                    bossActionTimer = 0.75f;
                    bossPatternStep = 0;
                    break;
            }
        }

        void AdvancePhase2Pattern(in ShizilouCombatInput input)
        {
            // Cycle:
            // 0 -> Spinning Twin-Blade ParryRedWarning (0.32s)
            // 1 -> ParryGoldWindow (0.28s)
            // 2 -> Resolve twin-blade slash -> recover (0.55s)
            // 3 -> Unblockable Danger Thrust ("危" - must dodge!) windup (0.45s)
            // 4 -> Resolve Danger Thrust -> backstep sleeve-dart volley warning -> fire volley (0.75s)
            switch (bossPatternStep)
            {
                case 0:
                    bossStrikeResolvedInCurrentCycle = false;
                    SetBossCue(ShizilouBossCue.ParryRedWarning);
                    bossActionTimer = 0.32f;
                    bossPatternStep = 1;
                    break;

                case 1:
                    SetBossCue(ShizilouBossCue.ParryGoldWindow);
                    bossActionTimer = 0.28f;
                    bossPatternStep = 2;
                    if (parryWindowTimer > 0f)
                        ResolveSuccessfulGoldParry();
                    break;

                case 2:
                    if (!bossStrikeResolvedInCurrentCycle && Vector3.Distance(heroPos, bossPos) <= 2.45f && dodgeTimer <= 0f)
                    {
                        ApplyDamageToHero(input.ParryHeld ? 10 : 26);
                    }
                    SetBossCue(ShizilouBossCue.None);
                    bossActionTimer = 0.55f;
                    bossPatternStep = 3;
                    break;

                case 3:
                    SetBossCue(ShizilouBossCue.UnblockableDangerThrust);
                    bossActionTimer = 0.45f;
                    bossPatternStep = 4;
                    break;

                case 4:
                    // Unblockable thrust: guard cannot block it, only dodge or out-spacing avoids it!
                    if (Vector3.Distance(heroPos, bossPos) <= 2.65f && dodgeTimer <= 0f)
                        ApplyDamageToHero(34);

                    // Clear danger silence momentarily as Ximen retreats & raises sleeve so Wu Song's warning cue can play,
                    // then enter DartVolley active shooting state on next beat.
                    SetBossCue(ShizilouBossCue.None);
                    if (stage != ShizilouCombatStage.Phase2Street) return;

                    Vector3 retreatDir = (bossPos - heroPos);
                    retreatDir.y = 0f;
                    if (retreatDir.sqrMagnitude < 0.001f) retreatDir = -Vector3.forward;
                    bossPos = ShizilouMap.ClampToCombatArena(heroPos + retreatDir.normalized * 4.20f, upperFloorStage: false);
                    StreetDartVolleyTriggered?.Invoke();
                    FireProjectile(damage: 22, speed: 11.0f, isPhase2Volley: true);
                    bossActionTimer = 0.80f;
                    bossPatternStep = 0;
                    break;
            }
        }

        void FireProjectile(int damage, float speed, bool isPhase2Volley)
        {
            projectileActive = true;
            projectilePos = bossPos + Vector3.up * 1.15f;
            Vector3 toHero = (heroPos + Vector3.up * 1.15f) - projectilePos;
            if (toHero.sqrMagnitude < 0.001f) toHero = Vector3.forward;
            projectileVelocity = toHero.normalized * speed;
            projectileDamage = damage;
            projectileIsPhase2Volley = isPhase2Volley;
        }

        void ApplyDamageToHero(int amount)
        {
            if (amount <= 0 || stage == ShizilouCombatStage.Defeated) return;
            heroHp = Mathf.Max(0, heroHp - amount);
            if (heroHp == 0)
            {
                projectileActive = false;
                SetBossCue(ShizilouBossCue.None);
                stage = ShizilouCombatStage.Defeated;
                HeroDefeated?.Invoke();
            }
        }

        // Test & deterministic verification helpers
        public void ForceTriggerDangerCueForTest(ShizilouBossCue cue)
        {
            SetBossCue(cue);
        }

        public void ForceBossDamageForTest(int hpLoss, int postureGain = 0, bool isHeavyHit = true)
        {
            if (stage != ShizilouCombatStage.Phase1UpperFloor && stage != ShizilouCombatStage.Phase2Street)
                return;
            bool upper = stage == ShizilouCombatStage.Phase1UpperFloor;
            bossHp = Mathf.Max(0, bossHp - Mathf.Max(0, hpLoss));
            bossPosture = Mathf.Min(BossMaxPostureValue, bossPosture + Mathf.Max(0, postureGain));
            CheckBossThresholds(upper, isHeavyHit);
        }

        public void ForceHeroDefeatForTest()
        {
            ApplyDamageToHero(heroHp + 1);
        }

        public void SetPositionsForTest(Vector3 hero, Vector3 boss)
        {
            bool upper = stage == ShizilouCombatStage.Phase1UpperFloor;
            heroPos = ShizilouMap.ClampToCombatArena(hero, upper);
            bossPos = ShizilouMap.ClampToCombatArena(boss, upper);
            FaceEachOther();
        }

        static float HorizontalSqr(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }
    }
}

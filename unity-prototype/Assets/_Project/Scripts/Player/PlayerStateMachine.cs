using System;
using Xingzhe.Combat;
using Xingzhe.Environment;
using Xingzhe.Progression;
using Xingzhe.Weapons;

namespace Xingzhe.Player
{
    public interface IExecutionTarget
    {
        bool CanExecute { get; }
        /// <summary>Changes on each new break, even if the previous break ended between player ticks.</summary>
        int ExecutionWindowId { get; }
        bool TryExecute();
    }

    /// <summary>One local combatant. All frame indices are zero-based and exclude hitstop.</summary>
    public sealed class PlayerStateMachine : IMeleeAttacker
    {
        public const float FrameSeconds = 1f / 60f;
        private const int ParryFrames = 10;
        private const int StaggerFrames = 14;
        private const int FeintStartup = 6;
        private const int FeintExit = 8;
        private const int CounterFollowupFrames = 10;
        private const int DrinkStartup = 16;
        private const int DrinkRecovery = 22;
        private const int FirstKickFrames = 4;
        private const int ExecutionStartup = 8;
        private const int ExecutionRecovery = 16;

        private readonly PlayerAttackCatalog _catalog;
        private readonly DrunkSystem _drunk = new DrunkSystem();
        private readonly InputBuffer _inputs = new InputBuffer();
        private readonly Predicate<PlayerCommand> _canConsume;
        private int _duration;
        private int _recoveryPenalty;
        private int _invulnerableFrames;
        private int _answerUntil;
        private bool _guardHeld;
        private bool _resumeGuard;
        private bool _freshGuard;
        private bool _feintHeld;
        private bool _holdReleased;
        private bool _dodgedHit;
        private bool _hasPoise;
        private bool _hitRewarded;
        private DrunkModifiers _attackModifiers;
        private PropDurability _weapon;
        private WeaponStyle _attackStyle;
        private int _healPerSip = 35;
        private IExecutionTarget _execution;
        private int _executionWindowId;

        public int TargetId { get; }
        public PlayerStateType State { get; private set; } = PlayerStateType.Locomotion;
        public int StateFrame { get; private set; }
        public PlayerAttack Attack { get; private set; }
        public int SwingId { get; private set; }
        public float MaxHp { get; }
        public float Hp { get; private set; }
        public float Drunk => _drunk.CurrentDrunk;
        public DrunkTier Tier => _drunk.CurrentTier;
        public float PendingBleed => _drunk.PendingBleed;
        public bool IsHiccupActive => _drunk.IsHiccupActive;
        public int GourdCharges { get; private set; } = 4;
        public WeaponLoadout Loadout { get; private set; } = new WeaponLoadout();
        internal event Action<WeaponStyle> Practiced;
        public bool HasTemporaryWeapon => _weapon != null;
        public PropKind? WeaponKind => _weapon?.Kind;
        public int SmashesRemaining => _weapon?.SmashesRemaining ?? 0;
        internal PlayerAttackCatalog Catalog => _catalog;
        internal int FirstKickHitstopFrames { get; set; }
        public IExecutionTarget ExecutionTarget { get; set; }
        public CourageSystem Courage { get; }
        public PostureSystem Posture { get; } = new PostureSystem();
        public HitstopController Hitstop { get; } = new HitstopController();

        public bool UsesMeleeHitbox => (State == PlayerStateType.Finisher && _execution == null) ||
            (State == PlayerStateType.Attack && Attack.Move != PlayerMove.Throw);
        private bool HoldingFeint => State == PlayerStateType.FeintDrunk && _duration == 0;
        public bool IsBaiting => HoldingFeint && StateFrame >= FeintStartup;
        /// <summary>For a driver ticking before this player. A frozen step consumes no release or startup.</summary>
        public bool WillBeBaiting => Hitstop.IsFrozen ? IsBaiting :
            HoldingFeint && !Posture.IsBroken && _feintHeld && !_holdReleased && StateFrame + 1 >= FeintStartup;
        public bool IsInvulnerable =>
            (State == PlayerStateType.Dodge && StateFrame >= 1 && StateFrame <= _invulnerableFrames) ||
            (State == PlayerStateType.Finisher && (_execution != null || StateFrame < Attack.StartupFrames));

        /// <summary>Notification of a directed counter. A supplied attacker receives damage immediately.</summary>
        public event Action<int, DamageInfo> CounterHit;
        public event Action PickupRequested;
        public event Action HiccupStarted;
        public event Action Died;
        /// <summary>Remaining unfrozen approach steps, including this one. No movement during recovery.</summary>
        public event Action<int> ExecutionApproach;
        /// <summary>The projectile owner handles collision after this single release frame.</summary>
        public event Action<DamageInfo> WeaponThrown;
        /// <summary>Resolve the released item's one impact, including a possible wine splash.</summary>
        public event Action<PropDurability, DamageInfo> PropThrown;

        public PlayerStateMachine(int targetId = 1, float maxHp = 100f, PlayerAttackCatalog catalog = null)
        {
            if (maxHp <= 0f || float.IsNaN(maxHp) || float.IsInfinity(maxHp))
                throw new ArgumentOutOfRangeException(nameof(maxHp));

            TargetId = targetId;
            MaxHp = maxHp;
            Hp = maxHp;
            _catalog = catalog ?? new PlayerAttackCatalog();
            Courage = new CourageSystem(_drunk);
            _canConsume = CanConsume;
        }

        /// <summary>Queue press edges once. Release Guard and FeintDrunk when the button goes up.</summary>
        public void Press(PlayerCommand command)
        {
            if (State == PlayerStateType.Dead)
                return;

            if (command == PlayerCommand.Guard)
                _guardHeld = true;
            if (command == PlayerCommand.FeintDrunk)
                _feintHeld = true;
            _inputs.Push(command);
        }

        public void Release(PlayerCommand command)
        {
            // Preserve a release followed by a new press between two unfrozen steps.
            if (command == PlayerCommand.Guard)
            {
                _guardHeld = false;
                _resumeGuard = false;
                if (State == PlayerStateType.GuardOrParry)
                    _holdReleased = true;
            }
            if (command == PlayerCommand.FeintDrunk)
            {
                _feintHeld = false;
                if (State == PlayerStateType.FeintDrunk)
                    _holdReleased = true;
            }
        }

        public void AddDrunk(float amount)
        {
            _drunk.AddDrunk(amount, canStartHiccup: false);
            TryStartHiccup();
        }

        public void ConsumeDrunk(float amount) => _drunk.ConsumeDrunk(amount);

        internal void FillGourd(GourdUpgrade upgrade)
        {
            GourdCharges = upgrade.Capacity;
            _healPerSip = upgrade.HealPerSip;
        }

        internal void SelectSecondary(WeaponStyle style) => Loadout = new WeaponLoadout(style);

        public bool TrySwitchWeapon() => State == PlayerStateType.Locomotion &&
            !HasTemporaryWeapon && !Hitstop.IsFrozen && Loadout.TrySwitch();

        public bool TryEquipWeapon(bool throwableOnly = false) =>
            TryEquipWeapon(new PropDurability(PropKind.Stool, throwableOnly));

        public bool TryEquipWeapon(PropDurability weapon)
        {
            if (State != PlayerStateType.Locomotion || HasTemporaryWeapon || weapon == null || !weapon.CanThrow)
                return false;

            _weapon = weapon;
            return true;
        }

        /// <returns>True when a new frame is ready for hitbox sampling.</returns>
        public bool TickFrame()
        {
            if (State == PlayerStateType.Dead || Hitstop.ConsumeFrozenFrame())
                return false;

            Loadout.TickFrame();
            Hp = _drunk.Tick(FrameSeconds, Hp);
            Posture.TickDecay(FrameSeconds);
            AdvanceState();
            TryStartHiccup();
            if (State == PlayerStateType.Locomotion && _resumeGuard)
            {
                // Holding through block stun restores defense without another parry press.
                _resumeGuard = false;
                _freshGuard = false;
                Enter(PlayerStateType.GuardOrParry);
            }

            // Age after arbitration so a new press has age 0 and age 9 is still eligible.
            if (_inputs.TryConsume(_canConsume, out PlayerCommand command))
                Execute(command);
            _inputs.Tick(FrameSeconds);

            if (State == PlayerStateType.Attack || State == PlayerStateType.Finisher)
                AdvanceSwing();

            return true;
        }

        private void AdvanceState()
        {
            // Posture can also be filled directly by environmental or scripted effects.
            if (Posture.IsBroken && State != PlayerStateType.Staggered)
            {
                Enter(PlayerStateType.Staggered, StaggerFrames);
                return;
            }

            StateFrame++;
            switch (State)
            {
                case PlayerStateType.Finisher:
                    if (_execution != null && StateFrame <= ExecutionStartup)
                        AdvanceExecution();
                    break;
                case PlayerStateType.GuardOrParry:
                    if (_holdReleased || !_guardHeld)
                        Enter(PlayerStateType.Locomotion);
                    break;
                case PlayerStateType.FeintDrunk:
                    if ((_holdReleased || !_feintHeld) && _duration == 0)
                        _duration = StateFrame + FeintExit;
                    break;
                case PlayerStateType.Drink:
                    if (StateFrame == DrinkStartup)
                    {
                        GourdCharges--;
                        Hp = Math.Min(MaxHp, Hp + _healPerSip);
                        AddDrunk(28f);
                    }
                    break;
            }

            if (_duration == 0 || StateFrame < _duration)
                return;

            if (State == PlayerStateType.Staggered && Posture.IsBroken)
                Posture.ResetAfterBreak();
            Enter(PlayerStateType.Locomotion);
        }

        private void AdvanceExecution()
        {
            if (_execution != ExecutionTarget || !_execution.CanExecute ||
                _execution.ExecutionWindowId != _executionWindowId)
            {
                Enter(PlayerStateType.Locomotion);
                return;
            }
            if (StateFrame != ExecutionStartup)
                return;
            if (_execution.TryExecute())
                ConsumeDrunk(25f);
            else
                Enter(PlayerStateType.Locomotion);
        }

        private void TryStartHiccup()
        {
            bool safe = State == PlayerStateType.Locomotion ||
                (State == PlayerStateType.Attack && StateFrame >= Attack.RecoveryStart);
            if (safe && _drunk.TryStartHiccup())
            {
                Enter(PlayerStateType.Staggered, DrunkSystem.HiccupFrames);
                HiccupStarted?.Invoke();
            }
        }

        private void Enter(PlayerStateType state, int duration = 0)
        {
            State = state;
            StateFrame = 0;
            _duration = duration;
            Attack = default;
            _execution = null;
            _answerUntil = 0;
            _holdReleased = false;
        }

        private bool CanConsume(PlayerCommand command)
        {
            bool execution = command == PlayerCommand.Finisher && ExecutionTarget?.CanExecute == true;
            if (command == PlayerCommand.Finisher && !execution && !CanAfford(PlayerMove.YuanyangKick))
                return false;
            if (command == PlayerCommand.Drink && GourdCharges == 0)
                return false;

            switch (State)
            {
                case PlayerStateType.Locomotion:
                    return true;
                case PlayerStateType.GuardOrParry:
                    return command == PlayerCommand.Finisher;
                case PlayerStateType.Attack:
                    bool defense = command == PlayerCommand.Guard || command == PlayerCommand.Dodge;
                    if (defense && StateFrame < 3 && StateFrame < Attack.StartupFrames)
                        return true;
                    return StateFrame >= Attack.CancelWindowFrame + _recoveryPenalty &&
                        (defense || command == PlayerCommand.Light || command == PlayerCommand.Heavy ||
                         command == PlayerCommand.Finisher);
                case PlayerStateType.FeintDrunk:
                    return IsBaiting && (command == PlayerCommand.Dodge || command == PlayerCommand.Heavy ||
                                         command == PlayerCommand.Guard);
                case PlayerStateType.CounterSuccess:
                    // Contact created frame 0 outside TickFrame. The first ten decisions are frames 1..10.
                    if (Attack.Move == PlayerMove.FeintCounter)
                        return command == PlayerCommand.Finisher && StateFrame <= CounterFollowupFrames;
                    return execution || command == PlayerCommand.Light ||
                        (command == PlayerCommand.Heavy && CanAfford(PlayerMove.SwitchHeavy));
                default:
                    return false;
            }
        }

        private bool CanAfford(PlayerMove move) => Courage.Current >= -_catalog[move].CourageDelta;
        public bool WillSmashProp => SmashesRemaining > 0 && !CanAfford(PlayerMove.SwitchHeavy);

        private void Execute(PlayerCommand command)
        {
            if (IsBaiting)
            {
                // The answer window outlives the input queue at Tipsy and above.
                _answerUntil = StateFrame + _drunk.Modifiers.FeintCounterWindowFrames;
                return;
            }

            switch (command)
            {
                case PlayerCommand.Light:
                    StartAttack(NextLight());
                    break;
                case PlayerCommand.Heavy:
                    if (CanAfford(PlayerMove.SwitchHeavy))
                        StartAttack(PlayerMove.SwitchHeavy);
                    else
                        StartAttack(SmashesRemaining > 0 ? PlayerMove.StoolSmash : PlayerMove.Heavy);
                    break;
                case PlayerCommand.Finisher:
                    if (ExecutionTarget?.CanExecute == true)
                    {
                        Enter(PlayerStateType.Finisher, ExecutionStartup + ExecutionRecovery);
                        _execution = ExecutionTarget;
                        _executionWindowId = _execution.ExecutionWindowId;
                    }
                    else
                        StartAttack(PlayerMove.YuanyangKick);
                    break;
                case PlayerCommand.Guard:
                    _freshGuard = true;
                    Enter(PlayerStateType.GuardOrParry);
                    break;
                case PlayerCommand.Dodge:
                    _dodgedHit = false;
                    _invulnerableFrames = _drunk.Modifiers.DodgeInvulnerabilityFrames;
                    Enter(PlayerStateType.Dodge, 1 + _invulnerableFrames + 10);
                    break;
                case PlayerCommand.Drink:
                    Enter(PlayerStateType.Drink, DrinkStartup + DrinkRecovery);
                    break;
                case PlayerCommand.FeintDrunk:
                    Enter(PlayerStateType.FeintDrunk);
                    break;
                case PlayerCommand.Interact:
                    if (HasTemporaryWeapon)
                        StartAttack(PlayerMove.Throw);
                    else
                        PickupRequested?.Invoke();
                    break;
            }
        }

        private PlayerMove NextLight()
        {
            if (State == PlayerStateType.CounterSuccess)
                return PlayerMove.Light2;

            switch (Attack.Move)
            {
                case PlayerMove.Light1: return PlayerMove.Light2;
                case PlayerMove.Light2: return PlayerMove.Light3;
                case PlayerMove.Light3: return PlayerMove.Light4;
                default: return PlayerMove.Light1;
            }
        }

        private static bool IsBasicAttack(PlayerMove move) =>
            move >= PlayerMove.Light1 && move <= PlayerMove.Heavy;

        private void StartAttack(PlayerMove move)
        {
            PlayerAttack attack = _catalog[move];
            if (attack.CourageDelta < 0f && !Courage.TrySpend(-attack.CourageDelta))
                return;

            // Capture the acting tier before paying the move's drunk cost.
            _attackStyle = !HasTemporaryWeapon && IsBasicAttack(move)
                ? Loadout.Current : WeaponStyle.Unarmed;
            _attackModifiers = _drunk.Modifiers;
            _hasPoise = _attackModifiers.GrantsLowPoise ||
                (attack.HasLowPoise && (int)Tier >= (int)attack.LowPoiseMinTier);
            bool heavy = move == PlayerMove.Heavy || move == PlayerMove.SwitchHeavy;
            _recoveryPenalty = heavy ? _attackModifiers.HeavyRecoveryExtraFrames : 0;
            PlayerStateType state = move == PlayerMove.YuanyangKick ? PlayerStateType.Finisher : PlayerStateType.Attack;
            Enter(state, attack.TotalFrames + _recoveryPenalty);
            Attack = attack;
            SwingId++;
            _hitRewarded = false;
            ApplyDrunkDelta(attack.DrunkDelta);
        }

        private void ApplyDrunkDelta(float delta)
        {
            if (delta < 0f)
                ConsumeDrunk(-delta);
            else if (delta > 0f)
                AddDrunk(delta);
        }

        private void AdvanceSwing()
        {
            // Directed execution never opens the normal two-kick area hitbox.
            if (_execution != null)
            {
                if (StateFrame < ExecutionStartup)
                    ExecutionApproach?.Invoke(ExecutionStartup - StateFrame);
                return;
            }

            if (StateFrame == Attack.StartupFrames)
            {
                if (Attack.Move == PlayerMove.StoolSmash)
                    _weapon.TrySmash();
                if (Attack.Move == PlayerMove.Throw && _weapon.TryThrow())
                {
                    PropDurability released = _weapon;
                    _weapon = null;
                    DamageInfo hit = CurrentHit;
                    PropThrown?.Invoke(released, hit);
                    WeaponThrown?.Invoke(hit);
                }
            }

            // The two deliberate kicks are distinct swings, each de-duplicated across its active frames.
            if (Attack.Move == PlayerMove.YuanyangKick && Attack.ActiveFrames > FirstKickFrames &&
                StateFrame == Attack.StartupFrames + FirstKickFrames)
                SwingId++;
        }

        public DamageInfo CurrentHit
        {
            get
            {
                if (Attack.Move != PlayerMove.YuanyangKick || Attack.ActiveFrames <= FirstKickFrames)
                    return BuildHit(Attack, Attack.Damage, Attack.PostureDamage, Attack.HitstopFrames, Attack.KnockbackDistance);

                float firstDamage = Attack.Damage * (55f / 170f);
                if (StateFrame < Attack.StartupFrames + FirstKickFrames)
                    return BuildHit(Attack, firstDamage, 0f, FirstKickHitstopFrames, 0f);
                return BuildHit(Attack, Attack.Damage - firstDamage, Attack.PostureDamage,
                    Attack.HitstopFrames, Attack.KnockbackDistance);
            }
        }

        private DamageInfo BuildHit(PlayerAttack attack, float damage, float posture, int hitstop, float knockback)
        {
            // A style trades direct damage against posture. Never change counter or prop data.
            if (IsBasicAttack(attack.Move))
            {
                if (_attackStyle == WeaponStyle.Staff) { damage *= 0.9f; posture *= 1.2f; }
                if (_attackStyle == WeaponStyle.Blade) { damage *= 1.1f; posture *= 0.8f; }
            }
            HitKind kind = HitKind.Normal;
            switch (attack.Move)
            {
                case PlayerMove.Heavy:
                case PlayerMove.SwitchHeavy:
                case PlayerMove.StoolSmash:
                    kind = HitKind.Heavy;
                    break;
                case PlayerMove.FeintCounter:
                    kind = HitKind.FeintCounter;
                    break;
                case PlayerMove.YuanyangKick:
                    if (attack.ActiveFrames > FirstKickFrames && StateFrame < attack.StartupFrames + FirstKickFrames)
                        kind = HitKind.FirstKick;
                    else if (knockback > 0f)
                        kind = HitKind.Launch;
                    break;
            }
            bool interrupts = kind == HitKind.FeintCounter || kind == HitKind.Launch ||
                              attack.Move == PlayerMove.SwitchHeavy || attack.Move == PlayerMove.StoolSmash;
            return new DamageInfo(damage * _attackModifiers.DamageMultiplier,
                posture * _attackModifiers.PostureDamageMultiplier, attack.IsUnblockable, attack.IsParryable,
                hitstop, knockback, TargetId, forcesStagger: interrupts, kind: kind);
        }

        public bool IsSwingActive(int swingId) =>
            swingId == SwingId && UsesMeleeHitbox &&
            StateFrame >= Attack.StartupFrames && StateFrame < Attack.RecoveryStart;

        /// <summary>The hitbox calls this only for a successful contact, never for a whiff.</summary>
        public void ConfirmHit()
        {
            if (IsSwingActive(SwingId))
                ApplyHitFeedback();
        }

        /// <summary>The locked graybox throw resolves at release, independently of the melee hitbox.</summary>
        public void ConfirmThrowHit()
        {
            if (Attack.Move == PlayerMove.Throw && StateFrame == Attack.StartupFrames)
                ApplyHitFeedback();
        }

        private void ApplyHitFeedback()
        {
            Hitstop.Request(CurrentHit.hitstopFrames);
            if (!_hitRewarded)
            {
                _hitRewarded = true;
                if (Attack.CourageDelta > 0f)
                    Courage.Add(Attack.CourageDelta);
                if (IsBasicAttack(Attack.Move))
                    Practiced?.Invoke(_attackStyle);
            }
        }

        public bool TryTakeDamage(DamageInfo hit, IDamageable attacker = null)
        {
            if (State == PlayerStateType.Dead || hit.attackerId == TargetId)
                return false;
            if (IsInvulnerable)
            {
                if (State == PlayerStateType.Dodge && !_dodgedHit)
                {
                    Courage.Add(25f);
                    _dodgedHit = true;
                }
                return false;
            }

            bool guarding = State == PlayerStateType.GuardOrParry && !hit.isUnblockable;
            if (IsBaiting && StateFrame < _answerUntil && !hit.isUnblockable)
                return Counter(hit, attacker, true);
            if (guarding && _freshGuard && StateFrame < ParryFrames && hit.isParryable)
                return Counter(hit, attacker, false);

            float damage = hit.damage;
            if (guarding)
            {
                damage *= 0.2f;
                Courage.Add(5f);
            }
            else if (State == PlayerStateType.FeintDrunk)
            {
                damage *= 1.15f;
            }

            Hp = Math.Max(0f, Hp - _drunk.ApplyIncomingDamage(damage));
            Posture.AddPosture(guarding ? 16f : hit.postureDamage);
            Hitstop.Request(hit.hitstopFrames);

            bool armored = (State == PlayerStateType.Attack || State == PlayerStateType.Finisher) && _hasPoise;
            if (Hp <= 0f)
            {
                Enter(PlayerStateType.Dead);
                Died?.Invoke();
            }
            else if (!IsHiccupActive && (hit.forcesStagger || !armored || Posture.IsBroken))
            {
                _resumeGuard = guarding && _guardHeld && !Posture.IsBroken;
                Enter(PlayerStateType.Staggered, StaggerFrames);
            }
            return true;
        }

        private bool Counter(DamageInfo incoming, IDamageable attacker, bool feint)
        {
            _attackModifiers = _drunk.Modifiers;
            DamageInfo reply;
            if (feint)
            {
                PlayerAttack counter = _catalog[PlayerMove.FeintCounter];
                Enter(PlayerStateType.CounterSuccess, Math.Max(1, counter.RecoveryFrames));
                Attack = counter;
                Courage.Add(counter.CourageDelta);
                ApplyDrunkDelta(counter.DrunkDelta);
                reply = BuildHit(counter, counter.Damage, counter.PostureDamage,
                    Math.Max(incoming.hitstopFrames, counter.HitstopFrames), counter.KnockbackDistance);
            }
            else
            {
                Enter(PlayerStateType.CounterSuccess, ParryFrames);
                Courage.Add(35f);
                reply = new DamageInfo(0f, 26f, isParryable: false,
                    hitstopFrames: Math.Max(incoming.hitstopFrames, 6), attackerId: TargetId, kind: HitKind.Parry);
            }

            Hitstop.Request(reply.hitstopFrames);
            if (attacker != null && attacker.TargetId == incoming.attackerId)
                attacker.TryTakeDamage(reply);
            CounterHit?.Invoke(incoming.attackerId, reply);
            return true;
        }
    }
}

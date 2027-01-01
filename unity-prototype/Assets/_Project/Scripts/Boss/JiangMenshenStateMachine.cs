using System;
using System.Collections.Generic;
using Xingzhe.Combat;
using Xingzhe.Environment;
using Xingzhe.Player;

namespace Xingzhe.Boss
{
    public enum BossState
    {
        Idle, Attack, Retreat, PhaseTransition, Staggered, PillarStun, Slipping, Broken, Dead
    }

    /// <summary>One 60 Hz combat clock. No scene queries, animation callbacks or wall time.</summary>
    public sealed class JiangMenshenStateMachine : IMeleeAttacker, IExecutionTarget
    {
        public const float MaxHp = 1200f;
        public const int PillarStunFrames = 42;
        public const int TransitionFrames = 60;
        public const int SlipFrames = 12;
        public const int RetreatFrames = 24;

        private readonly BossSuspicion _memory = new BossSuspicion();
        private readonly List<WetZone> _zones = new List<WetZone>();
        private readonly Random _random;
        private PostureSystem _posture = new PostureSystem();
        private int _duration;
        private int _wineFrames;
        private int? _parriedSwingId;
        private float _x;
        private float _z;

        public int TargetId { get; }
        public float Hp { get; private set; } = MaxHp;
        public float Posture => _posture.Current;
        public float MaxPosture => _posture.Max;
        public BossPhase CurrentPhase { get; private set; } = BossPhase.P1;
        public BossState State { get; private set; }
        public int StateFrame { get; private set; }
        public float Suspicion => _memory.Value;
        public bool CanExecute => State == BossState.Broken;
        public int ExecutionWindowId { get; private set; }
        public bool IsWineSoaked => _wineFrames > 0;
        public int WetZoneCount => _zones.Count;
        public HitstopController Hitstop { get; } = new HitstopController();
        public BossAttack Attack { get; private set; }
        public int StrikeIndex { get; private set; }
        public int StrikeFrame { get; private set; }
        public int SwingId { get; private set; }
        public bool StrikeParried => Attack != null && _parriedSwingId == SwingId;
        public BossStrike Strike => Attack == null ? default : Attack[StrikeIndex];
        public bool UnblockableWarning => Attack != null && Attack.IsUnblockable &&
                                          StrikeFrame < Strike.StartupFrames;
        public DamageInfo CurrentHit => Attack == null ? default :
            new DamageInfo(Strike.Damage, isUnblockable: Attack.IsUnblockable,
                isParryable: Attack.IsParryable, hitstopFrames: Attack.IsUnblockable ? 6 : 4,
                attackerId: TargetId);

        /// <summary>Emitted on entry, after posture, phase and animation state have changed.</summary>
        public event Action<BossPhase> PhaseChanged;
        public event Action<BossMove> DangerStarted;
        public event Action<DamageInfo> HitReceived;
        public event Action<BossPhase> Executed;
        public event Action Died;

        public JiangMenshenStateMachine(int targetId = 2)
        {
            TargetId = targetId;
            _random = new Random(targetId);
        }

        public void NotifyPlayerFeintSuccess() => _memory.NotifyPlayerFeintSuccess();

        /// <summary>Roll in [0,1). None means a guarded retreat, never a zero-frame attack.</summary>
        public BossMove PickNextAttack(bool playerIsBaiting, double roll)
        {
            if (!(roll >= 0d && roll < 1d))
                throw new ArgumentOutOfRangeException(nameof(roll));

            if (playerIsBaiting)
            {
                if (Suspicion >= 0.6f)
                    return CanUseBackfist && roll < 0.65 ? BossMove.FeintBackfist : BossMove.None;

                // Exactly 75% take the bait. The other quarter cannot roll back into the same pair.
                if (roll < 0.375) return BossMove.StraightPunch;
                if (roll < 0.75) return BossMove.TauntSmash;
                return roll < 0.875 ? BossMove.SweepingPalm : BossMove.TriplePunch;
            }

            if (CurrentPhase == BossPhase.P3)
            {
                if (roll < 0.25) return BossMove.FourSmashes;
                if (roll < 0.4) return BossMove.LowSweep;
                roll = (roll - 0.4) / 0.6;
            }
            if (CurrentPhase != BossPhase.P1)
            {
                if (roll < 0.2) return BossMove.Charge;
                if (roll < 0.4) return BossMove.Grab;
                if (roll < 0.5 && CanUseBackfist) return BossMove.FeintBackfist;
                if (roll < 0.65) return BossMove.TriplePunch;
                roll = (roll - 0.65) / 0.35;
            }
            if (roll < 0.3) return BossMove.StraightPunch;
            if (roll < 0.55) return BossMove.SweepingPalm;
            return roll < 0.75 ? BossMove.TriplePunch : BossMove.TauntSmash;
        }

        private bool CanUseBackfist => CurrentPhase != BossPhase.P1 && _memory.FeintsCountered >= 2;
        private int DecisionFrames => CurrentPhase == BossPhase.P1 ? 36 : CurrentPhase == BossPhase.P2 ? 24 : 12;

        public bool TryStartAttack(BossMove move)
        {
            BossAttack attack = BossMoveCatalog.Get(move);
            if (State != BossState.Idle || Hitstop.IsFrozen || attack == null ||
                CurrentPhase < attack.MinPhase || (move == BossMove.FeintBackfist && !CanUseBackfist))
                return false;

            Enter(BossState.Attack, attack.TotalFrames);
            Attack = attack;
            SwingId++;
            if (attack.IsUnblockable)
                DangerStarted?.Invoke(move);
            return true;
        }

        /// <returns>False on dead or frozen steps. Do not resample a hitbox on those steps.</returns>
        public bool TickFrame(bool playerIsBaiting = false, bool hasTarget = true)
        {
            if (State == BossState.Dead || Hitstop.ConsumeFrozenFrame())
                return false;

            // Keep the 0.6 decision boundary exact through 600 frames of decay.
            const double dt = 1d / 60d;
            _memory.Tick(dt);
            if (_wineFrames > 0)
                _wineFrames--;
            TickWetZones();

            StateFrame++;
            if (State == BossState.Idle)
            {
                // Do not bleed posture between parries in a single chain.
                _posture.TickDecay((float)dt);
                if (hasTarget && StateFrame >= DecisionFrames)
                {
                    BossMove move = PickNextAttack(playerIsBaiting, _random.NextDouble());
                    if (move == BossMove.None)
                        Enter(BossState.Retreat, RetreatFrames);
                    else
                        TryStartAttack(move);
                }
            }
            else if (_duration > 0 && StateFrame >= _duration)
                Enter(BossState.Idle);
            else if (State == BossState.Attack)
                AdvanceStrike();
            return true;
        }

        private void AdvanceStrike()
        {
            StrikeFrame++;
            if (StrikeFrame != Strike.StartupFrames + Strike.ActiveFrames)
                return;

            if (StrikeIndex + 1 < Attack.HitCount)
            {
                StrikeIndex++;
                StrikeFrame = 0;
                SwingId++;
            }
            else if (Attack.Move == BossMove.Charge)
                NotifyAbruptStop();
        }

        public bool IsSwingActive(int swingId) => Attack != null && swingId == SwingId && !StrikeParried &&
            StrikeFrame >= Strike.StartupFrames && StrikeFrame < Strike.StartupFrames + Strike.ActiveFrames;

        public void ConfirmHit()
        {
            if (IsSwingActive(SwingId))
                Hitstop.Request(CurrentHit.hitstopFrames);
        }

        public void SetPosition(float x, float z)
        {
            WetZone.ValidatePosition(x, z);
            _x = x;
            _z = z;
        }

        public bool TryBreakVat(WineVat vat)
        {
            if (vat == null || !vat.TryBreak(out WetZone zone))
                return false;
            _zones.Add(zone);
            return true;
        }

        // Arena time also runs during the warmup, independently of boss AI and suspicion.
        internal void TickWetZones()
        {
            for (int i = _zones.Count - 1; i >= 0; i--)
            {
                _zones[i].Tick(PlayerStateMachine.FrameSeconds);
                if (_zones[i].IsExpired)
                    _zones.RemoveAt(i);
            }
        }

        internal void AddSpill(WetZone spill) => _zones.Add(spill);

        // A contact in overlapping puddles is still only one slip.
        private float WetBonus(bool heavy, bool stop)
        {
            foreach (WetZone zone in _zones)
            {
                float bonus = zone.GetPostureBonus(_x, _z, heavy, stop);
                if (bonus > 0f)
                    return bonus;
            }
            return 0f;
        }

        public bool NotifyAbruptStop()
        {
            if (State != BossState.Idle && State != BossState.Attack && State != BossState.Retreat)
                return false;
            float bonus = WetBonus(false, true);
            if (bonus <= 0f)
                return false;
            AddPosture(bonus, BossState.Slipping, SlipFrames);
            return true;
        }

        public bool TryHitPillar()
        {
            if (!IsSwingActive(SwingId) || Attack.Move != BossMove.Charge)
                return false;
            AddPosture(WetBonus(false, true), BossState.PillarStun, PillarStunFrames);
            return true;
        }

        public bool TryTakeDamage(DamageInfo hit, IDamageable attacker = null)
        {
            if (State == BossState.Dead || State == BossState.PhaseTransition || hit.attackerId == TargetId)
                return false;

            if (hit.kind == HitKind.FeintCounter)
                NotifyPlayerFeintSuccess();
            // Deflect the current strike, including queued overlaps. Later strikes keep their timing.
            if (hit.kind == HitKind.Parry && IsSwingActive(SwingId) && Attack.IsParryable)
                _parriedSwingId = SwingId;
            Hitstop.Request(hit.hitstopFrames);
            Hp = Math.Max(0f, Hp - hit.damage);
            HitReceived?.Invoke(hit);
            if (ResolvePhase(false))
                return true;

            float bonus = WetBonus(hit.kind == HitKind.Heavy, false);
            float posture = hit.postureDamage * (IsWineSoaked ? 1.15f : 1f) + bonus;
            if (bonus > 0f)
                AddPosture(posture, BossState.Slipping, hit.forcesStagger ? 14 : SlipFrames);
            else if (hit.forcesStagger)
                AddPosture(posture, BossState.Staggered, 14);
            else
                AddPosture(posture);
            return true;
        }

        public bool TryHitWithProp(PropDurability prop, DamageInfo hit)
        {
            if (prop == null || !prop.TryResolveImpact(_x, _z, out WetZone splash))
                return false;

            if (!TryTakeDamage(hit))
                return false;
            if (splash != null)
            {
                _zones.Add(splash);
                _wineFrames = 5 * 60;
            }
            if (State != BossState.Dead && State != BossState.PhaseTransition && !CanExecute &&
                (splash != null || (Attack != null && !Attack.IsUnblockable)))
                Stagger(BossState.Staggered, splash != null ? 36 : 14);
            return true;
        }

        private void AddPosture(float amount, BossState reaction = BossState.Idle, int frames = 0)
        {
            if (CanExecute)
                return;

            _posture.AddPosture(amount);
            if (_posture.IsBroken)
            {
                ExecutionWindowId++;
                Enter(BossState.Broken);
            }
            else if (frames > 0)
                Stagger(reaction, frames);
        }

        private void Stagger(BossState reaction, int frames)
        {
            // Slipping on the first recovery frame must preserve the full punish window.
            if (Attack != null && StateFrame >= _duration - Attack.RecoveryFrames)
                frames = Math.Max(frames, _duration - StateFrame);

            // A follow-up hit must never shorten an existing stun.
            if ((State == BossState.PillarStun || State == BossState.Slipping || State == BossState.Staggered) &&
                _duration - StateFrame >= frames)
                return;
            Enter(reaction, frames);
        }

        public bool TryExecute()
        {
            if (!CanExecute)
                return false;

            Hp = CurrentPhase == BossPhase.P3 ? 0f : Math.Max(0f, Hp - 260f);
            _posture.ResetAfterBreak();
            Executed?.Invoke(CurrentPhase);
            if (!ResolvePhase(true))
                Enter(BossState.Idle);
            return true;
        }

        private bool ResolvePhase(bool execution)
        {
            if (Hp <= 0f)
            {
                Enter(BossState.Dead);
                Died?.Invoke();
                return true;
            }

            BossPhase next = CurrentPhase;
            if (Hp <= 350f)
                next = BossPhase.P3;
            else if (CurrentPhase == BossPhase.P1 && (execution || Hp <= 800f))
                next = BossPhase.P2;

            if (next == CurrentPhase)
                return false;

            CurrentPhase = next;
            _posture = new PostureSystem(next == BossPhase.P2 ? 120f : 100f);
            Enter(BossState.PhaseTransition, TransitionFrames);
            PhaseChanged?.Invoke(next);
            return true;
        }

        private void Enter(BossState state, int duration = 0)
        {
            State = state;
            _duration = duration;
            StateFrame = 0;
            Attack = null;
            StrikeIndex = 0;
            StrikeFrame = 0;
        }
    }
}

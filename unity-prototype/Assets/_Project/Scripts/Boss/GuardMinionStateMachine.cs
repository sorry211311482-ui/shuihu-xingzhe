using System;
using Xingzhe.Combat;
using Xingzhe.Player;

namespace Xingzhe.Boss
{
    public enum GuardMinionState { Patrol, Alert, LightAttack, Sweep, Staggered, Broken, Dead }

    /// <summary>One sparring opponent. The opening owns the 60 Hz clock, hitstop and planar movement.</summary>
    public sealed class GuardMinionStateMachine : IMeleeAttacker, IExecutionTarget
    {
        private const float NoticeDistance = 8f;
        private const float ApproachDistance = 1.6f;
        private const int ReactionFrames = 18;
        private const int BrokenFrames = 120;

        private readonly PostureSystem _posture;
        private readonly DamageInfo _hit;
        private bool _attempted;
        private bool _inReach;
        private bool Attacking => State == GuardMinionState.LightAttack || State == GuardMinionState.Sweep;
        private int Startup => HasStool ? 23 : 15;
        private int Active => HasStool ? 6 : 4;
        private int Recovery => HasStool ? 32 : 24;

        public int TargetId { get; }
        public bool HasStool { get; }
        public GuardMinionState State { get; private set; }
        public int StateFrame { get; private set; }
        public int SwingId { get; private set; }
        public float Hp { get; private set; }
        public float MaxHp => HasStool ? 100f : 72f;
        public float Posture => _posture.Current;
        public float MaxPosture => _posture.Max;
        public bool IsDead => State == GuardMinionState.Dead;
        public bool CanExecute => State == GuardMinionState.Broken;
        public bool IsWindingUp => Attacking && StateFrame < Startup;
        public int ExecutionWindowId { get; private set; }
        public float Range => HasStool ? 2.2f : 1.7f;
        public event Action<DamageInfo> HitReceived;

        /// <summary>Metres per second. Signed lateral patrol, then forward pursuit.</summary>
        public float MoveSpeed => State == GuardMinionState.Patrol
            ? (StateFrame / 90 % 2 == 0 ? 0.8f : -0.8f)
            : State == GuardMinionState.Alert && !_inReach ? 2.4f : 0f;

        public GuardMinionStateMachine(bool hasStool, int targetId)
        {
            HasStool = hasStool;
            TargetId = targetId;
            Hp = MaxHp;
            _posture = new PostureSystem(hasStool ? 52f : 40f);
            _hit = new DamageInfo(hasStool ? 15f : 9f, hasStool ? 14f : 8f,
                hitstopFrames: hasStool ? 4 : 3, attackerId: targetId);
        }

        public void TickFrame(float distance)
        {
            if (!(distance >= 0f) || float.IsInfinity(distance))
                throw new ArgumentOutOfRangeException(nameof(distance));
            if (IsDead)
                return;

            _inReach = distance <= ApproachDistance;
            ++StateFrame;
            switch (State)
            {
                case GuardMinionState.Patrol:
                    if (_inReach || (distance <= NoticeDistance && StateFrame >= ReactionFrames))
                        Enter(GuardMinionState.Alert);
                    break;
                case GuardMinionState.Alert:
                    _posture.TickDecay(PlayerStateMachine.FrameSeconds);
                    // Approach inside the player's 2m reach even when the stool can reach further.
                    if (_inReach && StateFrame >= ReactionFrames)
                    {
                        ++SwingId;
                        _attempted = false;
                        Enter(HasStool ? GuardMinionState.Sweep : GuardMinionState.LightAttack);
                    }
                    break;
                case GuardMinionState.LightAttack:
                case GuardMinionState.Sweep:
                    if (StateFrame >= Startup + Active + Recovery)
                        Enter(GuardMinionState.Alert);
                    break;
                case GuardMinionState.Staggered:
                    if (StateFrame >= 18)
                        Enter(GuardMinionState.Alert);
                    break;
                case GuardMinionState.Broken:
                    if (StateFrame >= BrokenFrames)
                    {
                        _posture.ResetAfterBreak();
                        Enter(GuardMinionState.Alert);
                    }
                    break;
            }
        }

        public bool IsSwingActive(int swingId) => Attacking && swingId == SwingId && !_attempted &&
            StateFrame >= Startup && StateFrame < Startup + Active;

        public bool TryGetActiveHit(out DamageInfo hit)
        {
            bool active = IsSwingActive(SwingId);
            hit = active ? _hit : default;
            return active;
        }

        /// <summary>Call once after contact with the player, including an evasion.</summary>
        public void ConfirmHit()
        {
            if (IsSwingActive(SwingId))
                _attempted = true;
        }

        public bool TryTakeDamage(DamageInfo hit, IDamageable attacker = null)
        {
            if (IsDead || hit.attackerId == TargetId)
                return false;

            Hp = Math.Max(0f, Hp - hit.damage);
            if (Hp <= 0f)
                Enter(GuardMinionState.Dead);
            else if (!CanExecute)
            {
                _posture.AddPosture(hit.postureDamage);
                if (_posture.IsBroken)
                {
                    ++ExecutionWindowId;
                    Enter(GuardMinionState.Broken);
                }
                else if (hit.forcesStagger || hit.kind == HitKind.Parry)
                    Enter(GuardMinionState.Staggered);
                else if (State == GuardMinionState.Patrol)
                    Enter(GuardMinionState.Alert);
            }
            HitReceived?.Invoke(hit);
            return true;
        }

        public bool TryExecute()
        {
            if (!CanExecute)
                return false;
            Hp = 0f;
            Enter(GuardMinionState.Dead);
            return true;
        }

        private void Enter(GuardMinionState state)
        {
            State = state;
            StateFrame = 0;
        }
    }
}

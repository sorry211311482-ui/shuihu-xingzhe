using System;
using Xingzhe.Boss;
using Xingzhe.Combat;
using Xingzhe.Environment;
using Xingzhe.Player;
using Xingzhe.Presentation;
using Xingzhe.Weapons;

namespace Xingzhe.Arena
{
    public enum OpeningStage { WineShops, Boxer, StoolGuard, Boss }

    /// <summary>The full chapter reuses the duel's actor, input buffer and cue clock across all three legs.</summary>
    public sealed class WusanguowangOpening
    {
        private readonly KuaihuolinEncounter _arena;
        private readonly PlayerStateMachine _player;
        private readonly HitboxWindow _swing = new HitboxWindow();
        public OpeningStage Stage { get; private set; }
        public int Bowls { get; private set; }
        public GuardMinionStateMachine Guard { get; private set; }
        public ArenaPoint GuardPosition { get; private set; }
        public bool InShops => Stage == OpeningStage.WineShops;
        public CombatSnapshot Capture()
        {
            string name = InShops ? "快活林 · 无三不过望" :
                Stage == OpeningStage.Boxer ? "前哨 · 拳手" : "前哨 · 持凳护院";
            if (Guard?.IsWindingUp == true)
                name = Guard.HasStool ? "前哨 · 持凳护院    横抡" : "前哨 · 拳手    轻击";
            return CombatSnapshot.FromPlayer(_player, name, Guard?.Hp ?? 0f, Guard?.Posture ?? 0f,
                0, false, Guard?.MaxHp ?? 0f, Guard?.MaxPosture ?? 0f,
                canExecute: Guard?.CanExecute == true && InReach(2f));
        }
        internal bool Active => Stage != OpeningStage.Boss && ReferenceEquals(_arena.Opening, this)
            && !_arena.IsComplete;

        internal WusanguowangOpening(KuaihuolinEncounter arena)
        {
            _arena = arena;
            _player = arena.Player;
            _player.ExecutionTarget = null;
        }

        public bool TryDrinkBowl()
        {
            if (!Active || !InShops || Bowls == 3)
                return false;
            ++Bowls;
            _player.AddDrunk(Bowls == 3 ? 16f : 20f);
            _arena.Cues.Emit(CombatCueType.Drink, BossPhase.P1);
            return true;
        }

        public bool SelectWeapon(WeaponStyle style)
        {
            if (!Active || !InShops || (style != WeaponStyle.Staff && style != WeaponStyle.Blade))
                return false;
            _player.SelectSecondary(style);
            return true;
        }

        public bool StartWarmup()
        {
            if (!Active || !InShops)
                return false;
            Spawn(false);
            return true;
        }

        private void Spawn(bool stool)
        {
            Stage = stool ? OpeningStage.StoolGuard : OpeningStage.Boxer;
            ArenaPoint p = _arena.PlayerPosition;
            GuardPosition = new ArenaPoint(p.X, p.Z + (p.Z <= 4f ? 3.3f : -3.3f));
            Guard = new GuardMinionStateMachine(stool, stool ? -2 : -1);
            Guard.HitReceived += _arena.OnHit;
        }

        internal void Detach()
        {
            if (Guard != null)
                Guard.HitReceived -= _arena.OnHit;
        }

        internal void TickFrame()
        {
            if (!_player.Hitstop.IsFrozen)
                _arena.Boss.TickWetZones();
            if (InShops)
                return;
            using (_arena.Cues.DeferDelivery())
            {
                // A single contact freezes both participants, including the last thaw step.
                bool frozen = _player.Hitstop.IsFrozen;
                if (!frozen && !Guard.IsDead)
                    MoveGuard();
                _player.ExecutionTarget = InReach(2f) ? Guard : null;
                if (!_arena.TickPlayer() || _arena.IsComplete)
                    return;

                if (_player.UsesMeleeHitbox)
                {
                    PlayerAttack attack = _player.Attack;
                    _swing.SetFrame(_player.SwingId, _player.StateFrame, attack.StartupFrames, attack.ActiveFrames);
                    if (_swing.IsActive)
                    {
                        _arena.BreakNearbyVats(_arena.PlayerPosition, 2f);
                        if (InReach(2f) && _swing.TryHit(Guard, _player.CurrentHit, _player))
                            _player.ConfirmHit();
                    }
                }
                if (Guard.TryGetActiveHit(out DamageInfo hit) && InReach(Guard.Range) && !_player.Hitstop.IsFrozen)
                {
                    Guard.ConfirmHit();
                    _player.TryTakeDamage(hit, Guard);
                }
                // Never carry an active swing through to a new opponent.
                if (Guard.IsDead && !_player.Hitstop.IsFrozen && !_player.IsSwingActive(_player.SwingId))
                    Advance();
            }
        }

        private bool InReach(float radius) => GuardPosition.DistanceSquared(_arena.PlayerPosition) <= radius * radius;

        private void MoveGuard()
        {
            ArenaPoint target = _arena.PlayerPosition;
            float distance = (float)Math.Sqrt(GuardPosition.DistanceSquared(target));
            Guard.TickFrame(distance);
            float step = Guard.MoveSpeed * PlayerStateMachine.FrameSeconds;
            if (Guard.State == GuardMinionState.Patrol)
                GuardPosition = new ArenaPoint(GuardPosition.X + step, GuardPosition.Z);
            else if (step > 0 && distance > 1.4f)
                GuardPosition = GuardPosition.Approach(target, Math.Min(step, distance - 1.4f));
        }

        internal void ThrowAtGuard(PropDurability prop, DamageInfo hit)
        {
            if (Guard == null || Guard.IsDead ||
                !prop.TryResolveImpact(GuardPosition.X, GuardPosition.Z, out WetZone splash))
                return;
            if (Guard.TryTakeDamage(hit, _player))
                _player.ConfirmThrowHit();
            if (splash != null)
            {
                _arena.Boss.AddSpill(splash);
                _arena.Cues.Emit(CombatCueType.WineSplash, BossPhase.P1, durationFrames: 300, prop: prop.Kind);
            }
        }

        private void Advance()
        {
            Detach();
            _player.ExecutionTarget = null;
            if (Stage == OpeningStage.Boxer)
            {
                Spawn(true);
                return;
            }

            Guard = null;
            Stage = OpeningStage.Boss;
            _arena.EnterCourtyard(GuardPosition);
        }
    }
}

using System;
using NUnit.Framework;
using Xingzhe.Boss;
using Xingzhe.Combat;
using Xingzhe.Player;

namespace Xingzhe.Tests.EditMode
{
    public sealed class GuardMinionTests
    {
        private static void Advance(GuardMinionStateMachine guard, int frames, float distance = 1f)
        {
            for (int i = 0; i < frames; ++i)
                guard.TickFrame(distance);
        }

        private static void ReachAttack(GuardMinionStateMachine guard)
        {
            for (int i = 0; i < 120 && guard.SwingId == 0; ++i)
                guard.TickFrame(1.6f);
            Assert.That(guard.SwingId, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PatrolReversesThenPursuesToWithinPlayerReach(bool stool)
        {
            var guard = new GuardMinionStateMachine(stool, 3);
            float speed = guard.MoveSpeed;
            Advance(guard, 90, 9f);
            Assert.That(guard.State, Is.EqualTo(GuardMinionState.Patrol));
            Assert.That(guard.MoveSpeed * speed, Is.LessThan(0f));
            Advance(guard, 60, 1.8f);
            Assert.That(guard.State, Is.EqualTo(GuardMinionState.Alert));
            Assert.That(guard.MoveSpeed, Is.Positive);
            ReachAttack(guard);
            Assert.That(guard.MoveSpeed, Is.Zero);
        }

        [TestCase(false, GuardMinionState.LightAttack, 15, 4, 24, 9)]
        [TestCase(true, GuardMinionState.Sweep, 23, 6, 32, 15)]
        public void EachAttackHasAnExclusiveEndAndOneAttempt(
            bool stool, GuardMinionState state, int startup, int active, int recovery, int damage)
        {
            var guard = new GuardMinionStateMachine(stool, 4);
            ReachAttack(guard);
            for (int i = 0; i < startup + active + recovery; ++i)
            {
                Assert.That(guard.State, Is.EqualTo(state));
                bool expected = i >= startup && i < startup + active;
                Assert.That(guard.TryGetActiveHit(out DamageInfo hit), Is.EqualTo(expected));
                if (expected)
                {
                    Assert.That(hit.damage, Is.EqualTo(damage));
                    Assert.That(hit.attackerId, Is.EqualTo(4));
                    Assert.That(hit.isParryable, Is.True);
                }
                guard.TickFrame(1f);
            }

            Assert.That(guard.State, Is.EqualTo(GuardMinionState.Alert));
            for (int i = 0; i < 120 && !guard.IsSwingActive(2); ++i)
                guard.TickFrame(1f);
            Assert.That(guard.IsSwingActive(2), Is.True);
            Assert.That(guard.IsSwingActive(1), Is.False);
            guard.ConfirmHit();
            guard.TickFrame(1f);
            Assert.That(guard.TryGetActiveHit(out _), Is.False);
        }

        [Test]
        public void AlertDoesNotWalkThroughAnAdjacentPlayerDuringTheReactionDelay()
        {
            var guard = new GuardMinionStateMachine(true, 4);
            guard.TickFrame(1f);
            Assert.That(guard.State, Is.EqualTo(GuardMinionState.Alert));
            Assert.That(guard.MoveSpeed, Is.Zero);
            guard.TickFrame(2f);
            Assert.That(guard.MoveSpeed, Is.Positive);
        }

        [Test]
        public void ParrySendsOneDirectedHitAndImmediatelyClosesSweep()
        {
            var guard = new GuardMinionStateMachine(true, 4);
            int count = 0;
            guard.HitReceived += hit =>
            {
                Assert.That(hit.kind, Is.EqualTo(HitKind.Parry));
                Assert.That(guard.IsSwingActive(guard.SwingId), Is.False);
                count++;
            };
            var player = new PlayerStateMachine();
            ReachAttack(guard);
            Advance(guard, 23);
            Assert.That(guard.TryGetActiveHit(out DamageInfo sweep), Is.True);
            player.Press(PlayerCommand.Guard);
            player.TickFrame();
            Assert.That(player.TryTakeDamage(sweep, guard), Is.True);
            Assert.That(guard.State, Is.EqualTo(GuardMinionState.Staggered));
            Assert.That(guard.Posture, Is.EqualTo(26f));
            Assert.That(count, Is.EqualTo(1));
            Assert.That(player.Hp, Is.EqualTo(player.MaxHp));
        }

        [Test]
        public void ExecutionRequiresTheOriginalBreakAndCanKillOnlyOnce()
        {
            var guard = new GuardMinionStateMachine(false, 3);
            var player = new PlayerStateMachine { ExecutionTarget = guard };
            var crush = new DamageInfo(0, guard.MaxPosture);
            Assert.That(guard.TryExecute(), Is.False);
            guard.TryTakeDamage(crush);
            int first = guard.ExecutionWindowId;
            Advance(guard, 119);
            Assert.That(guard.CanExecute, Is.True);
            player.Press(PlayerCommand.Finisher);
            player.TickFrame();
            guard.TickFrame(1f);
            Assert.That(guard.CanExecute, Is.False);
            Assert.That(guard.Posture, Is.Zero);
            guard.TryTakeDamage(crush);
            Assert.That(guard.ExecutionWindowId, Is.GreaterThan(first));
            player.TickFrame();
            Assert.That(player.State, Is.EqualTo(PlayerStateType.Locomotion));
            Assert.That(guard.IsDead, Is.False);
            player.Press(PlayerCommand.Finisher);
            for (int frame = 0; frame <= 8; ++frame)
                player.TickFrame();
            Assert.That(guard.IsDead, Is.True);
            Assert.That(guard.Hp, Is.Zero);
            Assert.That(guard.TryExecute(), Is.False);
        }

        [Test]
        public void LethalDamageOverridesBreakAndDeathIsTerminal()
        {
            var guard = new GuardMinionStateMachine(true, 4);
            int count = 0;
            guard.HitReceived += hit => ++count;
            Assert.Throws<ArgumentOutOfRangeException>(() => guard.TickFrame(float.NaN));
            Assert.That(guard.TryTakeDamage(new DamageInfo(1, attackerId: 4)), Is.False);
            var fatal = new DamageInfo(guard.MaxHp + 1f, guard.MaxPosture);
            Assert.That(guard.TryTakeDamage(fatal), Is.True);
            Advance(guard, 300);
            Assert.That(guard.IsDead, Is.True);
            Assert.That(guard.Hp, Is.Zero);
            Assert.That(guard.CanExecute, Is.False);
            Assert.That(guard.TryTakeDamage(fatal), Is.False);
            Assert.That(count, Is.EqualTo(1));
        }
    }
}

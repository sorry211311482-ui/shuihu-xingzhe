using System;
using System.Collections.Generic;
using NUnit.Framework;
using Xingzhe.Boss;
using Xingzhe.Combat;
using Xingzhe.Environment;
using Xingzhe.Player;

namespace Xingzhe.Tests.EditMode
{
    public sealed class BossAndPropsTests
    {
        private const float Epsilon = 0.0001f;
        private JiangMenshenStateMachine _boss;

        [SetUp]
        public void SetUp() => _boss = new JiangMenshenStateMachine();

        private void Step(int frames)
        {
            for (int i = 0; i < frames; i++)
                _boss.TickFrame(hasTarget: false);
        }

        private void Reach(BossPhase phase)
        {
            if (phase == BossPhase.P1)
                return;
            _boss.TryTakeDamage(new DamageInfo(400));
            Step(JiangMenshenStateMachine.TransitionFrames);
            if (phase == BossPhase.P3)
            {
                _boss.TryTakeDamage(new DamageInfo(450));
                Step(JiangMenshenStateMachine.TransitionFrames);
            }
        }

        // Strike triples are startup, active and HP damage, read independently of the catalog.
        [TestCase(BossMove.StraightPunch, BossPhase.P1, false, 24, new int[] { 18, 5, 22 })]
        [TestCase(BossMove.SweepingPalm, BossPhase.P1, false, 24, new int[] { 20, 6, 20 })]
        [TestCase(BossMove.TriplePunch, BossPhase.P1, false, 28, new int[] { 16, 4, 16, 14, 4, 16, 22, 6, 28 })]
        [TestCase(BossMove.TauntSmash, BossPhase.P1, false, 30, new int[] { 28, 6, 34 })]
        [TestCase(BossMove.Charge, BossPhase.P2, true, 34, new int[] { 32, 18, 40 })]
        [TestCase(BossMove.Grab, BossPhase.P2, true, 36, new int[] { 26, 8, 48 })]
        [TestCase(BossMove.FeintBackfist, BossPhase.P2, false, 22, new int[] { 28, 5, 24 })]
        [TestCase(BossMove.LowSweep, BossPhase.P3, true, 28, new int[] { 24, 6, 30 })]
        [TestCase(BossMove.FourSmashes, BossPhase.P3, false, 38,
            new int[] { 15, 4, 18, 13, 4, 18, 15, 4, 20, 26, 7, 38 })]
        public void EveryMoveSamplesOnlyItsActiveFramesAndHitsOncePerStrike(
            BossMove move, BossPhase phase, bool danger, int recovery, int[] strikes)
        {
            Reach(phase);
            if (move == BossMove.FeintBackfist)
            {
                _boss.NotifyPlayerFeintSuccess();
                _boss.NotifyPlayerFeintSuccess();
            }
            Assert.That(_boss.TryStartAttack(move), Is.True);
            BossAttack attack = _boss.Attack;
            Assert.That(attack.MinPhase, Is.EqualTo(phase));
            Assert.That(attack.HitCount, Is.EqualTo(strikes.Length / 3));
            Assert.That(attack.RecoveryFrames, Is.EqualTo(recovery));
            Assert.That(attack.FeintFrames, Is.EqualTo(move == BossMove.FeintBackfist ? 14 : 0));

            var window = new HitboxWindow();
            var player = new PlayerStateMachine();
            int firstId = _boss.SwingId;
            int total = recovery;
            float expectedHp = player.Hp;
            for (int i = 0; i < strikes.Length; i += 3)
            {
                int startup = strikes[i];
                int active = strikes[i + 1];
                int damage = strikes[i + 2];
                total += startup + active;
                Assert.That(_boss.Strike.StartupFrames, Is.EqualTo(startup));
                Assert.That(_boss.Strike.ActiveFrames, Is.EqualTo(active));
                Assert.That(_boss.CurrentHit.damage, Is.EqualTo(damage));
                Assert.That(_boss.CurrentHit.isParryable, Is.EqualTo(!danger));
                Assert.That(_boss.CurrentHit.isUnblockable, Is.EqualTo(danger));
                Assert.That(_boss.CurrentHit.attackerId, Is.EqualTo(_boss.TargetId));
                for (int f = 0; f < startup + active; f++)
                {
                    Assert.That(_boss.StrikeIndex, Is.EqualTo(i / 3));
                    Assert.That(_boss.SwingId, Is.EqualTo(firstId + i / 3));
                    Assert.That(_boss.StrikeFrame, Is.EqualTo(f));
                    Assert.That(_boss.UnblockableWarning, Is.EqualTo(danger && f < startup));
                    Assert.That(_boss.IsSwingActive(_boss.SwingId), Is.EqualTo(f >= startup));
                    window.SetFrame(_boss.SwingId, f, startup, active);
                    Assert.That(window.TryHit(player, _boss.CurrentHit, _boss), Is.EqualTo(f == startup));
                    Step(1);
                }
                expectedHp -= damage;
                Assert.That(player.Hp, Is.EqualTo(expectedHp));
            }

            Assert.That(attack.TotalFrames, Is.EqualTo(total));
            for (int f = 0; f < recovery; f++)
            {
                Assert.That(_boss.State, Is.EqualTo(BossState.Attack));
                Assert.That(_boss.IsSwingActive(_boss.SwingId), Is.False);
                Assert.That(_boss.UnblockableWarning, Is.False);
                Step(1);
            }
            Assert.That(_boss.State, Is.EqualTo(BossState.Idle));
        }

        [Test]
        public void ThresholdsResetPostureAndEmitOnceAtEntryIntoEachTransition()
        {
            var phases = new List<BossPhase>();
            _boss.PhaseChanged += phase =>
            {
                phases.Add(phase);
                Assert.That(_boss.CurrentPhase, Is.EqualTo(phase));
                Assert.That(_boss.State, Is.EqualTo(BossState.PhaseTransition));
                Assert.That(_boss.Posture, Is.Zero);
            };
            Assert.That(_boss.Hp, Is.EqualTo(1200));
            Assert.That(_boss.MaxPosture, Is.EqualTo(100));
            _boss.TryTakeDamage(new DamageInfo(399, 98));
            Assert.That(_boss.CurrentPhase, Is.EqualTo(BossPhase.P1));
            Assert.That(_boss.TryStartAttack(BossMove.Charge), Is.False);
            _boss.TryStartAttack(BossMove.StraightPunch);
            _boss.TryTakeDamage(new DamageInfo(1, 10));
            Assert.That(_boss.Hp, Is.EqualTo(800));
            Assert.That(_boss.MaxPosture, Is.EqualTo(120));
            Assert.That(_boss.Attack, Is.Null);
            Assert.That(_boss.TryTakeDamage(new DamageInfo(1)), Is.False);
            Step(JiangMenshenStateMachine.TransitionFrames - 1);
            Assert.That(_boss.TryStartAttack(BossMove.Charge), Is.False);
            Step(1);
            Assert.That(_boss.TryStartAttack(BossMove.LowSweep), Is.False);
            Assert.That(_boss.TryStartAttack(BossMove.Charge), Is.True);
            _boss.TryTakeDamage(new DamageInfo(449, 110));
            Assert.That(_boss.Hp, Is.EqualTo(351));
            Assert.That(_boss.CurrentPhase, Is.EqualTo(BossPhase.P2));
            _boss.TryTakeDamage(new DamageInfo(1));
            Assert.That(_boss.MaxPosture, Is.EqualTo(100));
            Assert.That(_boss.UnblockableWarning, Is.False);
            Step(JiangMenshenStateMachine.TransitionFrames);
            Assert.That(_boss.TryStartAttack(BossMove.LowSweep), Is.True);
            Assert.That(phases, Is.EqualTo(new[] { BossPhase.P2, BossPhase.P3 }));
        }

        [Test]
        public void LargeHitSkipsObsoletePhaseAndDeathCannotBeInterrupted()
        {
            Assert.That(_boss.TryTakeDamage(new DamageInfo(10, attackerId: _boss.TargetId)), Is.False);
            _boss.TryTakeDamage(new DamageInfo(850));
            Assert.That(_boss.CurrentPhase, Is.EqualTo(BossPhase.P3));
            Step(JiangMenshenStateMachine.TransitionFrames);
            _boss.TryTakeDamage(new DamageInfo(999, 150));
            Assert.That(_boss.Hp, Is.Zero);
            Assert.That(_boss.CanExecute, Is.False);
            Assert.That(_boss.State, Is.EqualTo(BossState.Dead));
            Assert.That(_boss.TickFrame(), Is.False);
            Assert.That(_boss.TryTakeDamage(new DamageInfo(1)), Is.False);
        }

        [Test]
        public void SuspicionRestartsDecayAndStopsExactlyAfterEightSeconds()
        {
            var memory = new BossSuspicion();
            memory.Tick(20f);
            Assert.That(memory.Value, Is.Zero);
            memory.NotifyPlayerFeintSuccess();
            Assert.That(memory.Value, Is.EqualTo(0.4f).Within(Epsilon));
            memory.Tick(2f);
            Assert.That(memory.Value, Is.EqualTo(0.36f).Within(Epsilon));
            memory.NotifyPlayerFeintSuccess();
            for (int i = 0; i < 480; i++)
                memory.Tick(1f / 60f);
            Assert.That(memory.Value, Is.EqualTo(0.6f).Within(Epsilon));
            memory.Tick(30f);
            Assert.That(memory.Value, Is.EqualTo(0.6f).Within(Epsilon));
            memory.NotifyPlayerFeintSuccess();
            memory.NotifyPlayerFeintSuccess();
            Assert.That(memory.Value, Is.EqualTo(1f));
            memory.Tick(100f);
            Assert.That(memory.Value, Is.EqualTo(0.84f).Within(Epsilon));
            Assert.Throws<ArgumentOutOfRangeException>(() => memory.Tick(float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => memory.Tick(-1));
        }

        [Test]
        public void BaitGetsSeventyFivePercentRushThenRetreatOrUnlockedBackfistAtPointSix()
        {
            int rushes = 0;
            for (int i = 0; i < 100; i++)
            {
                BossMove move = _boss.PickNextAttack(true, i / 100d);
                if (move == BossMove.StraightPunch || move == BossMove.TauntSmash)
                    rushes++;
            }
            Assert.That(rushes, Is.EqualTo(75));
            _boss.NotifyPlayerFeintSuccess();
            Step(120);
            _boss.NotifyPlayerFeintSuccess();
            Step(480);
            Assert.That(_boss.Suspicion, Is.EqualTo(0.6f).Within(Epsilon));
            Assert.That(_boss.PickNextAttack(true, 0.1), Is.EqualTo(BossMove.None));
            Assert.That(_boss.TryStartAttack(BossMove.FeintBackfist), Is.False);
            _boss.TickFrame(playerIsBaiting: true);
            Assert.That(_boss.State, Is.EqualTo(BossState.Retreat));
            Reach(BossPhase.P2);
            Assert.That(_boss.PickNextAttack(true, 0.1), Is.EqualTo(BossMove.FeintBackfist));
            Assert.That(_boss.PickNextAttack(true, 0.9), Is.EqualTo(BossMove.None));
        }

        [Test]
        public void BackfistRequiresTwoCountersAndLowSuspicionCanReturnAfterDecay()
        {
            Reach(BossPhase.P2);
            _boss.NotifyPlayerFeintSuccess();
            Assert.That(_boss.TryStartAttack(BossMove.FeintBackfist), Is.False);
            Step(480);
            _boss.NotifyPlayerFeintSuccess();
            Assert.That(_boss.PickNextAttack(true, 0), Is.EqualTo(BossMove.FeintBackfist));
            Step(121);
            Assert.That(_boss.Suspicion, Is.LessThan(0.6f));
            Assert.That(_boss.PickNextAttack(true, 0), Is.EqualTo(BossMove.StraightPunch));
            Assert.That(_boss.TryStartAttack(BossMove.FeintBackfist), Is.True);
        }

        [TestCase(BossPhase.P1, 36)]
        [TestCase(BossPhase.P2, 24)]
        [TestCase(BossPhase.P3, 12)]
        public void AiDecidesSoonerEachPhaseAndOnlyRollsLegalMoves(BossPhase phase, int delay)
        {
            Reach(phase);
            for (int i = 0; i < 100; i++)
            {
                BossMove move = _boss.PickNextAttack(false, i / 100d);
                Assert.That(move, Is.Not.EqualTo(BossMove.FeintBackfist));
                Assert.That((int)BossMoveCatalog.Get(move).MinPhase, Is.LessThanOrEqualTo((int)phase));
            }
            for (int i = 1; i < delay; i++)
                _boss.TickFrame();
            Assert.That(_boss.State, Is.EqualTo(BossState.Idle));
            _boss.TickFrame();
            Assert.That(_boss.Attack, Is.Not.Null);
            Assert.That(_boss.StrikeFrame, Is.Zero);
        }

        [Test]
        public void SuspicionFlipsOnlyAfterSixHundredTotalDecayFrames()
        {
            Reach(BossPhase.P2);
            _boss.NotifyPlayerFeintSuccess();
            Step(300);
            _boss.NotifyPlayerFeintSuccess();
            Step(299);
            Assert.That(_boss.Suspicion, Is.GreaterThan(0.6f));
            Step(1);
            Assert.That(_boss.PickNextAttack(true, 0.1), Is.EqualTo(BossMove.FeintBackfist));
            Step(1);
            Assert.That(_boss.PickNextAttack(true, 0.1), Is.EqualTo(BossMove.StraightPunch));
        }

        [Test]
        public void RealFeintReplyClosesCurrentSwingAndFreezesSuspicionAndStaggerForEightFrames()
        {
            var player = new PlayerStateMachine();
            _boss.TryStartAttack(BossMove.StraightPunch);
            Step(18);
            player.Press(PlayerCommand.FeintDrunk);
            for (int i = 0; i < 7; i++)
                player.TickFrame();
            player.Press(PlayerCommand.Dodge);
            player.TickFrame();

            var window = new HitboxWindow();
            window.SetFrame(_boss.SwingId, 18, 18, 5);
            DamageInfo hit = _boss.CurrentHit;
            Assert.That(window.TryHit(player, hit, _boss), Is.True);
            Assert.That(window.IsActive, Is.False);
            Assert.That(window.TryHit(new PlayerStateMachine(3), hit, _boss), Is.False);
            Assert.That(_boss.State, Is.EqualTo(BossState.Staggered));
            Assert.That(_boss.Hp, Is.EqualTo(1165));
            Assert.That(_boss.Posture, Is.EqualTo(38));
            Assert.That(player.Hp, Is.EqualTo(100));
            Assert.That(_boss.Hitstop.RemainingFrames, Is.EqualTo(8));
            for (int i = 0; i < 8; i++)
            {
                Assert.That(_boss.TickFrame(), Is.False);
                Assert.That(player.TickFrame(), Is.False);
            }
            Assert.That(_boss.StateFrame, Is.Zero);
            Assert.That(_boss.Suspicion, Is.EqualTo(0.4f).Within(Epsilon));
            Step(1);
            Assert.That(_boss.Suspicion, Is.LessThan(0.4f));
        }

        [Test]
        public void FourRealParriesBreakPostureAndEnableFreeTerminalExecution()
        {
            Reach(BossPhase.P3);
            var player = new PlayerStateMachine { ExecutionTarget = _boss };
            _boss.TryStartAttack(BossMove.FourSmashes);
            var window = new HitboxWindow();
            int parries = 0;
            for (int frame = 0; frame < 160 && !_boss.CanExecute; frame++)
            {
                bool advanced = _boss.TickFrame(hasTarget: false);
                if (advanced && _boss.Attack != null && _boss.StrikeFrame == _boss.Strike.StartupFrames)
                {
                    player.Release(PlayerCommand.Guard);
                    player.Press(PlayerCommand.Guard);
                }
                Assert.That(player.TickFrame(), Is.EqualTo(advanced));
                if (advanced && _boss.Attack != null)
                {
                    window.SetFrame(_boss.SwingId, _boss.StrikeFrame, _boss.Strike.StartupFrames,
                        _boss.Strike.ActiveFrames);
                    if (window.TryHit(player, _boss.CurrentHit, _boss))
                    {
                        parries++;
                        _boss.ConfirmHit();
                        Assert.That(_boss.Hitstop.RemainingFrames, Is.EqualTo(6));
                        Assert.That(player.Hitstop.RemainingFrames, Is.EqualTo(6));
                    }
                }
            }
            Assert.That(parries, Is.EqualTo(4));
            Assert.That(_boss.Suspicion, Is.Zero);
            Assert.That(_boss.CanExecute, Is.True);
            Assert.That(_boss.Posture, Is.EqualTo(100));
            Assert.That(player.Hp, Is.EqualTo(100));
            Assert.That(player.Courage.Current, Is.EqualTo(140));
            player.Press(PlayerCommand.Finisher);
            for (int i = 0; i < 15; i++)
            {
                Step(1);
                player.TickFrame();
            }
            Assert.That(_boss.State, Is.EqualTo(BossState.Dead));
            Assert.That(_boss.Hp, Is.Zero);
            Assert.That(_boss.TryExecute(), Is.False);
            Assert.That(player.Courage.Current, Is.EqualTo(140));
        }

        [TestCase(BossMove.Charge, 40)]
        [TestCase(BossMove.Grab, 48)]
        [TestCase(BossMove.LowSweep, 30)]
        public void DangerBypassesFreshGuardAndFreezesBothActors(BossMove move, int damage)
        {
            Reach(BossPhase.P3);
            var player = new PlayerStateMachine();
            Assert.That(_boss.TryStartAttack(move), Is.True);
            Step(_boss.Strike.StartupFrames);
            player.Press(PlayerCommand.Guard);
            player.TickFrame();
            Assert.That(player.TryTakeDamage(_boss.CurrentHit, _boss), Is.True);
            _boss.ConfirmHit();
            Assert.That(player.Hp, Is.EqualTo(100 - damage));
            Assert.That(player.Courage.Current, Is.Zero);
            Assert.That(_boss.Posture, Is.Zero);
            int frame = _boss.StrikeFrame;
            for (int i = 0; i < 6; i++)
            {
                Assert.That(_boss.TickFrame(), Is.False);
                Assert.That(player.TickFrame(), Is.False);
            }
            Assert.That(_boss.StrikeFrame, Is.EqualTo(frame));
            Step(1);
            Assert.That(_boss.StrikeFrame, Is.EqualTo(frame + 1));
        }

        [Test]
        public void ExecutionUsesEightFrameStartupAndSixteenRecoveryWithoutAreaHitOrCourageCost()
        {
            var player = new PlayerStateMachine { ExecutionTarget = _boss };
            player.AddDrunk(40);
            player.Courage.Add(210);
            Assert.That(_boss.TryExecute(), Is.False);
            _boss.TryTakeDamage(new DamageInfo(0, 100));
            Assert.That(_boss.CanExecute, Is.True);
            player.Press(PlayerCommand.Finisher);
            for (int i = 0; i < 8; i++)
            {
                player.TickFrame();
                Assert.That(player.State, Is.EqualTo(PlayerStateType.Finisher));
                Assert.That(player.UsesMeleeHitbox, Is.False);
                Assert.That(_boss.Hp, Is.EqualTo(1200));
            }
            player.TickFrame();
            Assert.That(_boss.Hp, Is.EqualTo(940));
            Assert.That(_boss.Posture, Is.Zero);
            Assert.That(_boss.CurrentPhase, Is.EqualTo(BossPhase.P2));
            Assert.That(_boss.TryExecute(), Is.False);
            Assert.That(player.Drunk, Is.EqualTo(15));
            Assert.That(player.Courage.Current, Is.EqualTo(210));
            for (int i = 0; i < 15; i++)
                player.TickFrame();
            Assert.That(player.State, Is.EqualTo(PlayerStateType.Finisher));
            player.TickFrame();
            Assert.That(player.State, Is.EqualTo(PlayerStateType.Locomotion));
        }

        [Test]
        public void LosingExecutionTargetDuringStartupCannotRedirectOrChargeThePlayer()
        {
            var other = new JiangMenshenStateMachine(3);
            _boss.TryTakeDamage(new DamageInfo(0, 100));
            other.TryTakeDamage(new DamageInfo(0, 100));
            var player = new PlayerStateMachine { ExecutionTarget = _boss };
            player.AddDrunk(30);
            player.Press(PlayerCommand.Finisher);
            player.TickFrame();
            player.ExecutionTarget = other;
            for (int i = 0; i < 8; i++)
                player.TickFrame();
            Assert.That(player.Drunk, Is.EqualTo(30));
            Assert.That(_boss.CanExecute, Is.True);
            Assert.That(other.CanExecute, Is.True);
            Assert.That(player.State, Is.EqualTo(PlayerStateType.Locomotion));
            Assert.That(player.IsInvulnerable, Is.False);
        }

        [Test]
        public void ExecutionCannotConsumeASecondBreakOnTheSameTargetDuringStartup()
        {
            Reach(BossPhase.P2);
            var player = new PlayerStateMachine { ExecutionTarget = _boss };
            player.AddDrunk(40);
            _boss.TryTakeDamage(new DamageInfo(0, 120));
            player.Press(PlayerCommand.Finisher);
            player.TickFrame();

            // Another execution closes the original opening. The same target breaks again
            // before the player even observes one non-broken frame.
            Assert.That(_boss.TryExecute(), Is.True);
            _boss.TryTakeDamage(new DamageInfo(0, 120));
            for (int i = 0; i < 8; i++)
            {
                Step(1);
                player.TickFrame();
            }

            Assert.That(_boss.Hp, Is.EqualTo(540));
            Assert.That(_boss.CanExecute, Is.True);
            Assert.That(player.Drunk, Is.EqualTo(40));
            Assert.That(player.State, Is.EqualTo(PlayerStateType.Locomotion));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void BossFirstDecisionUsesTheStanceSeenByTheHitbox(bool release, bool frozen)
        {
            var player = new PlayerStateMachine();
            _boss.NotifyPlayerFeintSuccess();
            _boss.NotifyPlayerFeintSuccess();
            Step(35);
            player.Press(PlayerCommand.FeintDrunk);
            for (int i = 0; i < (release ? 7 : 6); i++)
                player.TickFrame();
            if (release)
                player.Release(PlayerCommand.FeintDrunk);
            if (frozen)
                player.Hitstop.Request(1);

            _boss.TickFrame(player.WillBeBaiting);
            player.TickFrame();
            Assert.That(player.IsBaiting, Is.EqualTo(frozen ? release : !release));
            Assert.That(_boss.State, Is.EqualTo(player.IsBaiting ? BossState.Retreat : BossState.Attack));
        }

        [TestCase(16)]
        [TestCase(19)]
        public void ParryStopsOnlyTheCurrentPunchIncludingOtherContactsAndUnfrozenTail(int contactFrame)
        {
            var player = new PlayerStateMachine();
            var other = new PlayerStateMachine(3);
            var window = new HitboxWindow();
            _boss.TryStartAttack(BossMove.TriplePunch);
            Step(contactFrame - 1);
            player.Press(PlayerCommand.Guard);
            Step(1);
            player.TickFrame();
            int first = _boss.SwingId;
            window.SetFrame(first, contactFrame, 16, 4);
            Assert.That(window.TryHit(player, _boss.CurrentHit, _boss), Is.True);
            Assert.That(window.TryHit(other, _boss.CurrentHit, _boss), Is.False);
            Assert.That(_boss.Posture, Is.EqualTo(26));
            Assert.That(_boss.Suspicion, Is.Zero);
            Assert.That(_boss.Hitstop.RemainingFrames, Is.EqualTo(6));
            for (int i = 0; i < 6; i++)
            {
                Assert.That(_boss.TickFrame(), Is.False);
                Assert.That(player.TickFrame(), Is.False);
                Assert.That(_boss.StrikeFrame, Is.EqualTo(contactFrame));
            }

            // 16+4 frames for the first punch and 14 startup for the next one.
            for (int frame = contactFrame + 1; frame <= 34; frame++)
            {
                Step(1);
                player.TickFrame();
                window.SetFrame(_boss.SwingId, _boss.StrikeFrame, _boss.Strike.StartupFrames,
                    _boss.Strike.ActiveFrames);
                Assert.That(window.TryHit(other, _boss.CurrentHit, _boss), Is.EqualTo(frame == 34));
            }
            Assert.That(_boss.SwingId, Is.EqualTo(first + 1));
            Assert.That(other.Hp, Is.EqualTo(84));
            Assert.That(player.Hp, Is.EqualTo(100));
        }

        [TestCase(1)]
        [TestCase(8)]
        public void PhaseChangeClosesTheExecutionWindowEvenOnTheContactFrame(int frame)
        {
            var player = new PlayerStateMachine { ExecutionTarget = _boss };
            player.AddDrunk(30);
            _boss.TryTakeDamage(new DamageInfo(399, 100));
            player.Press(PlayerCommand.Finisher);
            for (int i = 0; i < frame; i++)
            {
                Step(1);
                player.TickFrame();
            }

            _boss.TryTakeDamage(new DamageInfo(1));
            Step(1);
            player.TickFrame();
            Assert.That(_boss.CurrentPhase, Is.EqualTo(BossPhase.P2));
            Assert.That(_boss.Hp, Is.EqualTo(800));
            Assert.That(_boss.CanExecute, Is.False);
            Assert.That(player.State, Is.EqualTo(PlayerStateType.Locomotion));
            Assert.That(player.IsInvulnerable, Is.False);
            Assert.That(player.Drunk, Is.EqualTo(30));
        }

        [Test]
        public void FeintCounterAtPhaseBoundaryInterruptsTheComboAndPausesTheTransition()
        {
            var player = new PlayerStateMachine();
            _boss.TryTakeDamage(new DamageInfo(365));
            _boss.TryStartAttack(BossMove.TriplePunch);
            player.Press(PlayerCommand.FeintDrunk);
            for (int i = 1; i <= 16; i++)
            {
                Step(1);
                if (i == 16)
                    player.Press(PlayerCommand.Dodge);
                player.TickFrame();
            }
            var window = new HitboxWindow();
            window.SetFrame(_boss.SwingId, 16, 16, 4);
            DamageInfo hit = _boss.CurrentHit;
            Assert.That(window.TryHit(player, hit, _boss), Is.True);
            Assert.That(window.TryHit(new PlayerStateMachine(3), hit, _boss), Is.False);
            Assert.That(_boss.State, Is.EqualTo(BossState.PhaseTransition));
            Assert.That(_boss.CurrentPhase, Is.EqualTo(BossPhase.P2));
            Assert.That(_boss.Hp, Is.EqualTo(800));
            Assert.That(_boss.Posture, Is.Zero);
            Assert.That(_boss.Attack, Is.Null);
            for (int i = 0; i < 8; i++)
            {
                Assert.That(_boss.TickFrame(), Is.False);
                Assert.That(player.TickFrame(), Is.False);
            }
            Assert.That(_boss.StateFrame, Is.Zero);
            Assert.That(_boss.Suspicion, Is.EqualTo(0.4f).Within(Epsilon));
            Step(JiangMenshenStateMachine.TransitionFrames);
            Assert.That(_boss.State, Is.EqualTo(BossState.Idle));
            Assert.That(_boss.Attack, Is.Null);
        }

        [Test]
        public void SecondKickLaunchInterruptsTheBossWithoutFeintMemory()
        {
            var player = new PlayerStateMachine();
            player.Courage.Add(200);
            player.Press(PlayerCommand.Finisher);
            _boss.TryStartAttack(BossMove.TauntSmash);
            for (int i = 0; i <= 16; i++)
            {
                Step(1);
                player.TickFrame();
                if (i == 12)
                {
                    Assert.That(player.CurrentHit.knockbackDistance, Is.Zero);
                    _boss.TryTakeDamage(player.CurrentHit, player);
                    Assert.That(_boss.State, Is.EqualTo(BossState.Attack));
                }
            }
            Assert.That(player.CurrentHit.knockbackDistance, Is.EqualTo(5.5f));
            _boss.TryTakeDamage(player.CurrentHit, player);
            Assert.That(_boss.State, Is.EqualTo(BossState.Staggered));
            Assert.That(_boss.Hp, Is.EqualTo(1030));
            Assert.That(_boss.Posture, Is.EqualTo(52));
            Assert.That(_boss.Suspicion, Is.Zero);
        }

        [Test]
        public void ExecutionApproachSamplesExactlyEightUnfrozenSteps()
        {
            _boss.TryTakeDamage(new DamageInfo(0, 100));
            var player = new PlayerStateMachine { ExecutionTarget = _boss };
            var remaining = new List<int>();
            player.ExecutionApproach += remaining.Add;
            player.Press(PlayerCommand.Finisher);
            for (int frame = 0; frame < 4; frame++)
                player.TickFrame();
            player.Hitstop.Request(6);
            for (int frame = 0; frame < 6; frame++)
                Assert.That(player.TickFrame(), Is.False);
            Assert.That(remaining, Is.EqualTo(new[] { 8, 7, 6, 5 }));
            for (int frame = 0; frame < 21; frame++)
                player.TickFrame();
            Assert.That(remaining, Is.EqualTo(new[] { 8, 7, 6, 5, 4, 3, 2, 1 }));
            Assert.That(_boss.Hp, Is.EqualTo(940));
            Assert.That(player.State, Is.EqualTo(PlayerStateType.Locomotion));
        }

        [Test]
        public void PhaseTwoExecutionResetsPostureAndOnlyAdvancesAtThreshold()
        {
            Reach(BossPhase.P2);
            _boss.TryTakeDamage(new DamageInfo(0, 119));
            Assert.That(_boss.CanExecute, Is.False);
            _boss.TryTakeDamage(new DamageInfo(0, 1));
            Assert.That(_boss.TryExecute(), Is.True);
            Assert.That(_boss.Posture, Is.Zero);
            Assert.That(_boss.Hp, Is.EqualTo(540));
            Assert.That(_boss.State, Is.EqualTo(BossState.Idle));
            _boss.TryTakeDamage(new DamageInfo(0, 120));
            Assert.That(_boss.TryExecute(), Is.True);
            Assert.That(_boss.CurrentPhase, Is.EqualTo(BossPhase.P3));
            Assert.That(_boss.Hp, Is.EqualTo(280));
        }

        [Test]
        public void PillarRequiresLiveChargeAndKeepsAllFortyTwoStunFrames()
        {
            Reach(BossPhase.P2);
            _boss.TryStartAttack(BossMove.Charge);
            Step(31);
            Assert.That(_boss.TryHitPillar(), Is.False);
            Step(1);
            _boss.TryBreakVat(new WineVat(0, 0));
            Assert.That(_boss.TryHitPillar(), Is.True);
            Assert.That(_boss.Posture, Is.EqualTo(18));
            Assert.That(_boss.IsSwingActive(_boss.SwingId), Is.False);
            Assert.That(_boss.TryHitPillar(), Is.False);
            _boss.TryTakeDamage(new DamageInfo(1, kind: HitKind.Heavy));
            Step(41);
            Assert.That(_boss.State, Is.EqualTo(BossState.PillarStun));
            Step(1);
            Assert.That(_boss.State, Is.EqualTo(BossState.Idle));
        }

        [Test]
        public void ChargeStoppingOnWineDoesNotShortenTheNormalThirtyFourFrameOpening()
        {
            Reach(BossPhase.P2);
            _boss.TryBreakVat(new WineVat(0, 0));
            _boss.TryStartAttack(BossMove.Charge);
            Step(50);
            Assert.That(_boss.State, Is.EqualTo(BossState.Slipping));
            Assert.That(_boss.Posture, Is.EqualTo(18));
            Step(33);
            Assert.That(_boss.State, Is.Not.EqualTo(BossState.Idle));
            Step(1);
            Assert.That(_boss.State, Is.EqualTo(BossState.Idle));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SwitchHeavyAndStoolInterruptDryStartupWithoutAddingSuspicion(bool stool)
        {
            var player = new PlayerStateMachine();
            if (stool)
                player.TryEquipWeapon();
            else
                player.Courage.Add(100);
            player.Press(PlayerCommand.Heavy);
            player.TickFrame();
            while (player.StateFrame < player.Attack.StartupFrames)
                player.TickFrame();
            _boss.TryStartAttack(BossMove.StraightPunch);
            Assert.That(_boss.TryTakeDamage(player.CurrentHit, player), Is.True);
            Assert.That(_boss.State, Is.EqualTo(BossState.Staggered));
            Assert.That(_boss.Attack, Is.Null);
            Assert.That(_boss.Suspicion, Is.Zero);
        }

        [Test]
        public void AAndBBreakIndependentlyAndWetRadiusAndLifetimeAreInclusiveThenExpired()
        {
            var a = new WineVat(2, -4);
            var b = new WineVat(8, 7);
            Assert.That(a.IsBroken, Is.False);
            Assert.That(a.TryBreak(out WetZone zone), Is.True);
            Assert.That(a.IsBroken, Is.True);
            Assert.That(b.IsBroken, Is.False);
            Assert.That(a.TryBreak(out WetZone duplicate), Is.False);
            Assert.That(duplicate, Is.Null);
            Assert.That(b.TryBreak(out WetZone second), Is.True);
            Assert.That(second.Contains(8, 7), Is.True);
            Assert.That(zone.Radius, Is.EqualTo(3));
            Assert.That(zone.RemainingSeconds, Is.EqualTo(12));
            Assert.That(zone.Contains(5, -4), Is.True);
            Assert.That(zone.Contains(5.001f, -4), Is.False);
            Assert.That(zone.GetPostureBonus(2, -4, false, false), Is.Zero);
            Assert.That(zone.GetPostureBonus(2, -4, true, true), Is.EqualTo(18));
            for (int i = 0; i < 719; i++)
                zone.Tick(1f / 60f);
            Assert.That(zone.IsExpired, Is.False);
            zone.Tick(1f / 60f);
            Assert.That(zone.IsExpired, Is.True);
            Assert.That(zone.GetPostureBonus(2, -4, true, false), Is.Zero);
            second.Tick(100f);
            Assert.That(second.RemainingSeconds, Is.Zero);
        }

        [Test]
        public void OverlappingVatsGiveOneBonusPerStopOrHeavyAndPauseDuringHitstop()
        {
            var vat = new WineVat(1, 1);
            Assert.That(_boss.TryBreakVat(vat), Is.True);
            Assert.That(_boss.TryBreakVat(vat), Is.False);
            _boss.TryBreakVat(new WineVat(2, 1));
            _boss.SetPosition(6, 1);
            Assert.That(_boss.NotifyAbruptStop(), Is.False);
            _boss.SetPosition(4, 1);
            _boss.TryTakeDamage(new DamageInfo(1, 5));
            Assert.That(_boss.Posture, Is.EqualTo(5));
            Assert.That(_boss.NotifyAbruptStop(), Is.True);
            Assert.That(_boss.NotifyAbruptStop(), Is.False);
            Assert.That(_boss.Posture, Is.EqualTo(23));
            Step(JiangMenshenStateMachine.SlipFrames);
            var player = new PlayerStateMachine();
            player.Press(PlayerCommand.Heavy);
            for (int i = 0; i < 17; i++)
                player.TickFrame();
            _boss.TryTakeDamage(player.CurrentHit, player);
            Assert.That(_boss.State, Is.EqualTo(BossState.Slipping));
            Assert.That(_boss.Posture, Is.EqualTo(23 + 28 + 18));
            Step(6 + 719 - JiangMenshenStateMachine.SlipFrames);
            Assert.That(_boss.WetZoneCount, Is.EqualTo(2));
            Step(1);
            Assert.That(_boss.WetZoneCount, Is.Zero);
            Assert.That(_boss.NotifyAbruptStop(), Is.False);
            _boss.TryTakeDamage(player.CurrentHit, player);
            Assert.That(_boss.Posture, Is.EqualTo(28));
        }

        [Test]
        public void SlipCanBreakPostureAndCannotOverrideExecution()
        {
            _boss.TryBreakVat(new WineVat(0, 0));
            _boss.TryTakeDamage(new DamageInfo(1, 82));
            Assert.That(_boss.NotifyAbruptStop(), Is.True);
            Assert.That(_boss.CanExecute, Is.True);
            _boss.TryTakeDamage(new DamageInfo(1, kind: HitKind.Heavy));
            Assert.That(_boss.CanExecute, Is.True);
        }

        [TestCase(PropKind.Stool)]
        [TestCase(PropKind.WineJar)]
        public void ThreeSmashesThenOneThrowAndOnlyOneImpact(PropKind kind)
        {
            var prop = new PropDurability(kind);
            Assert.That(prop.TryResolveImpact(1, 2, out _), Is.False);
            for (int i = 3; i > 0; i--)
            {
                Assert.That(prop.SmashesRemaining, Is.EqualTo(i));
                Assert.That(prop.TrySmash(), Is.True);
            }
            Assert.That(prop.TrySmash(), Is.False);
            Assert.That(prop.CanThrow, Is.True);
            Assert.That(prop.TryThrow(), Is.True);
            Assert.That(prop.TryThrow(), Is.False);
            Assert.That(prop.TryResolveImpact(1, 2, out WetZone splash), Is.True);
            Assert.That(prop.TryResolveImpact(1, 2, out _), Is.False);
            if (kind == PropKind.Stool)
                Assert.That(splash, Is.Null);
            else
            {
                Assert.That(splash.Radius, Is.EqualTo(1.5f));
                Assert.That(splash.Contains(1, 2), Is.True);
                Assert.That(splash.RemainingSeconds, Is.EqualTo(5f));
            }
        }

        [Test]
        public void RealPickupAndJarThrowStunForThirtySixFramesAndBuffOnlyFollowingPostureDamage()
        {
            var jar = new PropDurability(PropKind.WineJar);
            var player = new PlayerStateMachine();
            player.PickupRequested += () => player.TryEquipWeapon(jar);
            player.PropThrown += (prop, hit) =>
            {
                Assert.That(prop, Is.SameAs(jar));
                Assert.That(_boss.TryHitWithProp(prop, hit), Is.True);
                Assert.That(_boss.TryHitWithProp(prop, hit), Is.False);
            };
            player.Press(PlayerCommand.Interact);
            player.TickFrame();
            Assert.That(player.HasTemporaryWeapon, Is.True);
            player.Press(PlayerCommand.Interact);
            for (int i = 0; i < 12; i++)
                player.TickFrame();
            Assert.That(_boss.WetZoneCount, Is.Zero);
            player.TickFrame();
            Assert.That(_boss.Hp, Is.EqualTo(1176));
            Assert.That(_boss.Posture, Is.EqualTo(20));
            Assert.That(_boss.WetZoneCount, Is.EqualTo(1));
            Assert.That(jar.TrySmash(), Is.False);
            Assert.That(player.HasTemporaryWeapon, Is.False);
            Step(35);
            Assert.That(_boss.State, Is.EqualTo(BossState.Staggered));
            Step(1);
            Assert.That(_boss.State, Is.EqualTo(BossState.Idle));
            _boss.TryTakeDamage(new DamageInfo(1, 20, kind: HitKind.Heavy));
            Assert.That(_boss.Posture, Is.EqualTo(20 + 23 + 18).Within(Epsilon));
            Step(263);
            Assert.That(_boss.IsWineSoaked, Is.True);
            Step(1);
            Assert.That(_boss.IsWineSoaked, Is.False);
            Assert.That(_boss.WetZoneCount, Is.Zero);
            float before = _boss.Posture;
            _boss.TryTakeDamage(new DamageInfo(1, 20, kind: HitKind.Heavy));
            Assert.That(_boss.Posture - before, Is.EqualTo(20).Within(Epsilon));
        }

        [Test]
        public void RejectedThrowDuringPhaseChangeConsumesTheItemWithoutSpawningWine()
        {
            var jar = new PropDurability(PropKind.WineJar);
            jar.TryThrow();
            _boss.TryTakeDamage(new DamageInfo(400));
            Assert.That(_boss.TryHitWithProp(jar, new DamageInfo(24, 20)), Is.False);
            Assert.That(_boss.WetZoneCount, Is.Zero);
            Assert.That(_boss.IsWineSoaked, Is.False);
            Step(JiangMenshenStateMachine.TransitionFrames);
            Assert.That(_boss.TryHitWithProp(jar, new DamageInfo(24, 20)), Is.False);
            Assert.That(_boss.Hp, Is.EqualTo(800));
        }

        [Test]
        public void ConfirmedThrowWithCustomHitstopFreezesBothSidesAndGrantsCourageOnce()
        {
            var catalog = new PlayerAttackCatalog();
            catalog.Override(new PlayerAttack(PlayerMove.Throw, "wusong_throw", 12, 1, 14, 27,
                24, 20, 15, 0, hitstopFrames: 5));
            var player = new PlayerStateMachine(catalog: catalog);
            player.TryEquipWeapon(new PropDurability(PropKind.WineJar));
            player.PropThrown += (prop, hit) =>
            {
                if (_boss.TryHitWithProp(prop, hit))
                    player.ConfirmThrowHit();
            };
            player.Press(PlayerCommand.Interact);
            for (int i = 0; i <= 12; i++)
            {
                Step(1);
                player.TickFrame();
            }
            Assert.That(_boss.Hitstop.RemainingFrames, Is.EqualTo(5));
            Assert.That(player.Hitstop.RemainingFrames, Is.EqualTo(5));
            for (int i = 0; i < 5; i++)
            {
                Assert.That(_boss.TickFrame(), Is.False);
                Assert.That(player.TickFrame(), Is.False);
            }
            Assert.That(_boss.StateFrame, Is.Zero);
            Assert.That(player.StateFrame, Is.EqualTo(12));
            Assert.That(player.Courage.Current, Is.EqualTo(15));
        }

        [Test]
        public void ThrownStoolInterruptsNormalAttackWithoutWine()
        {
            _boss.TryStartAttack(BossMove.SweepingPalm);
            var stool = new PropDurability(PropKind.Stool);
            stool.TryThrow();
            Assert.That(_boss.TryHitWithProp(stool, new DamageInfo(24, 20)), Is.True);
            Assert.That(_boss.State, Is.EqualTo(BossState.Staggered));
            Assert.That(_boss.WetZoneCount, Is.Zero);
            Assert.That(_boss.IsWineSoaked, Is.False);
        }
    }
}

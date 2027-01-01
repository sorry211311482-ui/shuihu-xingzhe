using System.Collections.Generic;
using NUnit.Framework;
using Xingzhe.Arena;
using Xingzhe.Boss;
using Xingzhe.Combat;
using Xingzhe.Environment;
using Xingzhe.Player;
using Xingzhe.Presentation;
using Xingzhe.UI;

namespace Xingzhe.Tests.EditMode
{
    public sealed class EncounterAndPresenterTests
    {
        private KuaihuolinEncounter _arena;
        private List<CombatCueEvent> _cues;

        [SetUp]
        public void SetUp()
        {
            _arena = new KuaihuolinEncounter();
            _cues = new List<CombatCueEvent>();
            _arena.Cues.Emitted += _cues.Add;
        }

        private void Step(int count)
        {
            for (int i = 0; i < count; i++)
                Assert.That(_arena.TickFrame(allowBossDecisions: false), Is.True);
        }

        private void FaceOff()
        {
            _arena.SetPositions(new ArenaPoint(0f, -1f), new ArenaPoint(0f, 0f));
        }

        private void Press(PlayerCommand command)
        {
            _arena.Player.Press(command);
            Step(1);
        }

        private void PhaseTwo()
        {
            _arena.Boss.TryTakeDamage(new DamageInfo(400));
            Step(JiangMenshenStateMachine.TransitionFrames);
        }

        [Test]
        public void DuelProgressesThroughBothSetPiecesAndTerminatesOnTheExecutionFrame()
        {
            _arena.SetPositions(new ArenaPoint(6, 1.5f), new ArenaPoint(6, 2.5f));
            Assert.That(_arena.Boss.CurrentPhase, Is.EqualTo(BossPhase.P1));
            Assert.That(_arena.Outcome, Is.EqualTo(EncounterOutcome.Fighting));
            PhaseTwo();
            Assert.That(_arena.IsTableFlipped(1), Is.True);
            Assert.That(_arena.IsTableFlipped(0), Is.False);
            Assert.That(_arena.Boss.MaxPosture, Is.EqualTo(120));
            _arena.Boss.TryTakeDamage(new DamageInfo(450));
            Assert.That(_arena.Boss.CurrentPhase, Is.EqualTo(BossPhase.P3));
            Assert.That(_arena.IsPropAvailable(PropKind.WineJar, 1), Is.False);
            Assert.That(_arena.IsPropAvailable(PropKind.WineJar, 0), Is.True);
            Step(JiangMenshenStateMachine.TransitionFrames);
            _arena.Boss.TryTakeDamage(new DamageInfo(0, 100));
            _arena.Player.AddDrunk(40);
            Press(PlayerCommand.Finisher);
            Step(7);
            Assert.That(_arena.IsComplete, Is.False);
            Step(1);
            Assert.That(_arena.FinalExecution, Is.True);
            Assert.That(_arena.Outcome, Is.EqualTo(EncounterOutcome.Victory));
            Assert.That(_arena.Player.Drunk, Is.EqualTo(15));
            Assert.That(_arena.Boss.Hp, Is.Zero);
            Assert.That(_arena.TickFrame(), Is.False);
            Assert.That(_arena.Frame, Is.EqualTo(129));
            Assert.That(_cues.ConvertAll(e => e.Type), Is.EqualTo(new[]
            {
                CombatCueType.PhaseChanged, CombatCueType.Dialogue, CombatCueType.TableFlipped,
                CombatCueType.PhaseChanged, CombatCueType.JarSmashed, CombatCueType.WineSplash,
                CombatCueType.FinalExecution, CombatCueType.Victory
            }));
            Assert.That(_cues[1].Line, Is.EqualTo("醉汉找死！"));
            Assert.That(_cues[2].ObjectIndex, Is.EqualTo(1));
            Assert.That(_cues[3].Frame, Is.EqualTo(60));
            Assert.That(_cues[6].Frame, Is.EqualTo(129));
            for (int i = 0; i < _cues.Count; i++)
                Assert.That(_cues[i].Sequence, Is.EqualTo(i + 1));
            Assert.That(_arena.Cues.CurrentFrame.Count, Is.EqualTo(2));
        }

        [Test]
        public void PlayerInputsAloneCanBreakAndExecuteWithoutInjectingDamage()
        {
            FaceOff();
            // Each heavy inflicts 28 posture, with 44 unfrozen steps of decay between hits.
            for (int i = 0; i < 4; i++)
            {
                Press(PlayerCommand.Heavy);
                Step(49);
            }
            Assert.That(_arena.Boss.Hp, Is.EqualTo(1032));
            Assert.That(_arena.Player.Courage.Current, Is.EqualTo(56));
            Assert.That(_arena.Boss.CanExecute, Is.False);
            Press(PlayerCommand.Heavy);
            Step(16);
            Assert.That(_arena.Boss.CanExecute, Is.True);
            Step(34);
            Press(PlayerCommand.Finisher);
            Step(8);
            Assert.That(_arena.Boss.CurrentPhase, Is.EqualTo(BossPhase.P2));
            Assert.That(_arena.Boss.Hp, Is.EqualTo(730));
            Assert.That(_arena.Boss.Posture, Is.Zero);

            // Continue with real inputs. Automatic switch-heavy spending changes the cadence in P2.
            for (int i = 0; i < 600 && _arena.Boss.CurrentPhase == BossPhase.P2; i++)
            {
                if (_arena.Player.State == PlayerStateType.Locomotion && _arena.Boss.State != BossState.PhaseTransition)
                    _arena.Player.Press(_arena.Boss.CanExecute ? PlayerCommand.Finisher : PlayerCommand.Heavy);
                Step(1);
            }
            Assert.That(_arena.Boss.CurrentPhase, Is.EqualTo(BossPhase.P3));
            Step(JiangMenshenStateMachine.TransitionFrames);
            Assert.That(_arena.Boss.TryStartAttack(BossMove.FourSmashes), Is.True);
            for (int i = 0; i < 155 && !_arena.Boss.CanExecute; i++)
            {
                if (!_arena.Boss.Hitstop.IsFrozen && _arena.Boss.StrikeFrame + 1 == _arena.Boss.Strike.StartupFrames)
                {
                    _arena.Player.Release(PlayerCommand.Guard);
                    _arena.Player.Press(PlayerCommand.Guard);
                }
                Step(1);
            }
            Assert.That(_arena.Boss.CanExecute, Is.True);
            Assert.That(_cues.FindAll(e => e.Type == CombatCueType.Parry).Count, Is.EqualTo(4));
            Press(PlayerCommand.Finisher);
            Step(14);
            Assert.That(_arena.FinalExecution, Is.True);
            Assert.That(_arena.Outcome, Is.EqualTo(EncounterOutcome.Victory));
            Assert.That(_arena.Player.Hp, Is.EqualTo(100));
        }

        [Test]
        public void DefeatStopsTheClockAndResetReplacesActorsAndRestoresTheWholeArena()
        {
            PhaseTwo();
            _arena.TryBreakVat(0);
            _arena.SetPositions(KuaihuolinLayout.Stool(1), new ArenaPoint(0, 1));
            Press(PlayerCommand.Interact);
            _arena.Boss.NotifyPlayerFeintSuccess();
            _arena.Player.AddDrunk(86);
            _arena.Player.Press(PlayerCommand.Drink);
            _arena.Player.TryTakeDamage(new DamageInfo(500));
            Assert.That(_arena.Outcome, Is.EqualTo(EncounterOutcome.Defeat));
            Assert.That(_cues[_cues.Count - 1].Type, Is.EqualTo(CombatCueType.Defeat));
            Assert.That(_arena.TickFrame(), Is.False);
            Assert.That(_arena.TryBreakVat(1), Is.False);
            var oldBoss = _arena.Boss;

            _arena.Reset();
            Assert.That(_arena.Cues.CurrentFrame, Is.Empty);
            Assert.That(_arena.Frame, Is.Zero);
            Assert.That(_arena.Outcome, Is.EqualTo(EncounterOutcome.Fighting));
            Assert.That(_arena.Boss.CurrentPhase, Is.EqualTo(BossPhase.P1));
            Assert.That(_arena.Boss.Hp, Is.EqualTo(1200));
            Assert.That(_arena.Boss.Suspicion, Is.Zero);
            Assert.That(_arena.Boss.WetZoneCount, Is.Zero);
            Assert.That(_arena.Player.Hp, Is.EqualTo(100));
            Assert.That(_arena.Player.Drunk, Is.Zero);
            Assert.That(_arena.Player.PendingBleed, Is.Zero);
            Assert.That(_arena.Player.GourdCharges, Is.EqualTo(4));
            Assert.That(_arena.Player.HasTemporaryWeapon, Is.False);
            Assert.That(_arena.Player.ExecutionTarget, Is.SameAs(_arena.Boss));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(_arena.IsVatBroken(i), Is.False);
                Assert.That(_arena.IsTableFlipped(i), Is.False);
                Assert.That(_arena.IsPropAvailable(PropKind.Stool, i), Is.True);
                Assert.That(_arena.IsPropAvailable(PropKind.WineJar, i), Is.True);
            }
            _cues.Clear();
            oldBoss.TryTakeDamage(new DamageInfo(900));
            Step(1);
            Assert.That(_arena.Player.State, Is.EqualTo(PlayerStateType.Locomotion));
            Assert.That(_cues, Is.Empty);
            _arena.Player.AddDrunk(100);
            Step(48);
            Assert.That(_cues.Count, Is.EqualTo(1));
            Assert.That(_cues[0].Type, Is.EqualTo(CombatCueType.Hiccup));
            Assert.That(_cues[0].Sequence, Is.EqualTo(1));
            Assert.That(_cues[0].DurationFrames, Is.EqualTo(48));
            Assert.That(_arena.Player.Drunk, Is.EqualTo(85));
        }

        [Test]
        public void RepeatedRoundsCanHitTheSameTargetOnSwingOne()
        {
            for (int i = 0; i < 3; i++)
            {
                FaceOff();
                Press(PlayerCommand.Light);
                Step(7);
                Assert.That(_arena.Boss.Hp, Is.EqualTo(1182));
                _arena.Boss.TryTakeDamage(new DamageInfo(1200));
                Assert.That(_arena.Outcome, Is.EqualTo(EncounterOutcome.Victory));
                Assert.That(_arena.FinalExecution, Is.False);
                _arena.Reset();
            }
            Assert.That(_cues.Count, Is.EqualTo(3));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void ChargeWarnsOnceThenStrikesOnlyTheNearbyPillarForFortyTwoFrames(int index)
        {
            PhaseTwo();
            ArenaPoint pillar = KuaihuolinLayout.Pillar(index);
            _arena.SetPositions(new ArenaPoint(pillar.X, pillar.Z - 2), new ArenaPoint(pillar.X, pillar.Z + 1));
            _cues.Clear();
            Assert.That(_arena.Boss.TryStartAttack(BossMove.Charge), Is.True);
            Step(31);
            Assert.That(_arena.TryHitPillar(index), Is.False);
            Assert.That(_arena.Boss.UnblockableWarning, Is.True);
            Step(1);
            Assert.That(_arena.Boss.State, Is.EqualTo(BossState.PillarStun));
            Assert.That(_arena.Boss.UnblockableWarning, Is.False);
            Assert.That(_arena.Player.Hp, Is.EqualTo(100));
            Assert.That(_cues.Count, Is.EqualTo(2));
            Assert.That(_cues[0].Type, Is.EqualTo(CombatCueType.DangerWarning));
            Assert.That(_cues[0].Move, Is.EqualTo(BossMove.Charge));
            Assert.That(_cues[0].DurationFrames, Is.EqualTo(32));
            Assert.That(_cues[1].Type, Is.EqualTo(CombatCueType.PillarStun));
            Assert.That(_cues[1].ObjectIndex, Is.EqualTo(index));
            Assert.That(_cues[1].Frame - _cues[0].Frame, Is.EqualTo(32));
            Step(41);
            Assert.That(_arena.Boss.State, Is.EqualTo(BossState.PillarStun));
            Step(1);
            Assert.That(_arena.Boss.State, Is.EqualTo(BossState.Idle));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void MeleeBreaksVatOnceAndTheThreeMetreEdgeExpiresAtStep720(int index)
        {
            ArenaPoint vat = KuaihuolinLayout.Vat(index);
            _arena.SetPositions(vat, new ArenaPoint(vat.X, vat.Z - 3f));
            Press(PlayerCommand.Light);
            Step(7);
            Assert.That(_arena.TryBreakVat(index), Is.False);
            Assert.That(_arena.IsVatBroken(1 - index), Is.False);
            Assert.That(_arena.Boss.WetZoneCount, Is.EqualTo(1));
            Assert.That(_cues[0].Type, Is.EqualTo(CombatCueType.VatBroken));
            Assert.That(_cues[1].Type, Is.EqualTo(CombatCueType.WineSplash));
            Assert.That(_cues[1].DurationFrames, Is.EqualTo(720));
            Assert.That(_cues[1].ObjectIndex, Is.EqualTo(index));
            _arena.Boss.TryTakeDamage(new DamageInfo(1, 10, kind: HitKind.Heavy));
            Assert.That(_arena.Boss.Posture, Is.EqualTo(28));
            Assert.That(_arena.Boss.State, Is.EqualTo(BossState.Slipping));
            Step(719);
            Assert.That(_arena.Boss.WetZoneCount, Is.EqualTo(1));
            Step(1);
            Assert.That(_arena.Boss.WetZoneCount, Is.Zero);
            Assert.That(_arena.Boss.NotifyAbruptStop(), Is.False);
        }

        [TestCase(PropKind.Stool)]
        [TestCase(PropKind.WineJar)]
        public void InteractPicksUpOneItemWithThreeSmashesAndASeparateThrow(PropKind kind)
        {
            Assert.That(_arena.TryPickUp(kind, 0), Is.False);
            ArenaPoint spot = kind == PropKind.Stool ? KuaihuolinLayout.Stool(0) : KuaihuolinLayout.Jar(0);
            _arena.SetPositions(spot, new ArenaPoint(0, 0));
            Press(PlayerCommand.Interact);
            Assert.That(_arena.Player.WeaponKind, Is.EqualTo(kind));
            Assert.That(_arena.IsPropAvailable(kind, 0), Is.False);
            Assert.That(_arena.IsPropAvailable(kind, 1), Is.True);
            for (int use = 0; use < 3; use++)
            {
                Press(PlayerCommand.Heavy);
                Step(14);
                Assert.That(_arena.Player.SmashesRemaining, Is.EqualTo(2 - use));
                Step(26);
            }
            Assert.That(_arena.Player.HasTemporaryWeapon, Is.True);
            Press(PlayerCommand.Interact);
            Step(12);
            Assert.That(_arena.Boss.Hp, Is.EqualTo(1176));
            Assert.That(_arena.Boss.WetZoneCount, Is.EqualTo(kind == PropKind.WineJar ? 1 : 0));
            Assert.That(_arena.Player.Courage.Current, Is.EqualTo(15));
            Assert.That(_arena.Player.HasTemporaryWeapon, Is.False);
            Assert.That(_cues[0].Type, Is.EqualTo(CombatCueType.PropPickedUp));
            Assert.That(_cues[1].Type, Is.EqualTo(CombatCueType.PropThrown));
            Assert.That(_cues[1].Prop, Is.EqualTo(kind));
            Step(15);
            Press(PlayerCommand.Interact);
            Assert.That(_arena.Player.HasTemporaryWeapon, Is.False);
        }

        [Test]
        public void ParryOnFirstActiveStepEmitsOneClangAndFreezesThePunch()
        {
            FaceOff();
            _arena.Boss.TryStartAttack(BossMove.TriplePunch);
            Step(15);
            Press(PlayerCommand.Guard);
            Step(6);
            Assert.That(_arena.Boss.StrikeFrame, Is.EqualTo(16));
            Assert.That(_arena.Player.Hp, Is.EqualTo(100));
            Assert.That(_arena.Boss.Posture, Is.EqualTo(26));
            Step(3);
            Assert.That(_cues.Count, Is.EqualTo(1));
            Assert.That(_cues[0].Type, Is.EqualTo(CombatCueType.Parry));
            Assert.That(_cues[0].Frame, Is.EqualTo(16));
            Assert.That(_cues[0].HitstopFrames, Is.EqualTo(6));
        }

        [Test]
        public void BaitThenBufferedKickGivesTwoConfirmedImpactsInFixedStepOrder()
        {
            FaceOff();
            _arena.Player.Courage.Add(145);
            _arena.Boss.TryStartAttack(BossMove.StraightPunch);
            Press(PlayerCommand.FeintDrunk);
            Step(16);
            Press(PlayerCommand.Dodge);
            Assert.That(_arena.Player.State, Is.EqualTo(PlayerStateType.CounterSuccess));
            Assert.That(_arena.Boss.Suspicion, Is.EqualTo(0.4f));
            Press(PlayerCommand.Finisher);
            Step(7);
            Assert.That(_arena.Player.StateFrame, Is.Zero);
            Step(13);
            Assert.That(_arena.Boss.Hp, Is.EqualTo(1110));
            Assert.That(_arena.Boss.Hitstop.RemainingFrames, Is.EqualTo(4));
            Assert.That(_arena.Player.Hitstop.RemainingFrames, Is.EqualTo(4));
            Step(8);
            Assert.That(_arena.Boss.Hp, Is.EqualTo(995));
            Assert.That(_arena.Boss.Hitstop.RemainingFrames, Is.EqualTo(10));
            Assert.That(_arena.Player.Hitstop.RemainingFrames, Is.EqualTo(10));
            Step(14);
            Assert.That(_cues.ConvertAll(e => e.Type), Is.EqualTo(new[]
                { CombatCueType.FeintCounter, CombatCueType.FirstKick, CombatCueType.SecondKick }));
            Assert.That(_cues.ConvertAll(e => e.HitstopFrames), Is.EqualTo(new[] { 8, 4, 10 }));
            Assert.That(_cues.ConvertAll(e => e.Frame), Is.EqualTo(new[] { 18, 39, 47 }));
        }

        [Test]
        public void WhiffAndRejectedContactsNeverProduceKickCues()
        {
            _arena.Player.Courage.Add(200);
            Press(PlayerCommand.Finisher);
            Step(16);
            Assert.That(_cues, Is.Empty);
            Assert.That(_arena.Boss.Hp, Is.EqualTo(1200));
            Assert.That(_arena.Player.Hitstop.IsFrozen, Is.False);
        }

        [Test]
        public void SubscriptionsAreRemovableAndReentrantCuesKeepTheSameOrderForEveryListener()
        {
            _arena.Cues.Emitted += cue =>
            {
                if (cue.Type == CombatCueType.Hiccup)
                    _arena.TryBreakVat(1);
            };
            var second = new List<CombatCueEvent>();
            _arena.Cues.Emitted += second.Add;
            _arena.Player.AddDrunk(100);
            Assert.That(second.ConvertAll(e => e.Type), Is.EqualTo(new[]
                { CombatCueType.Hiccup, CombatCueType.VatBroken, CombatCueType.WineSplash }));
            Assert.That(second, Is.EqualTo(_cues));
            _arena.Cues.Emitted -= second.Add;
            _arena.TryBreakVat(0);
            Assert.That(second.Count, Is.EqualTo(3));
            Assert.That(_cues.Count, Is.EqualTo(5));
        }

        [Test]
        public void AutomaticDecisionsCloseTheGapAndEndTheDuelIfPlayerDoesNothing()
        {
            for (int i = 0; i < 3000 && !_arena.IsComplete; i++)
                _arena.TickFrame();
            Assert.That(_arena.Outcome, Is.EqualTo(EncounterOutcome.Defeat));
            Assert.That(_arena.Player.Hp, Is.Zero);
            Assert.That(_cues[_cues.Count - 1].Type, Is.EqualTo(CombatCueType.Defeat));
        }

        [Test]
        public void KillingJarImpactEmitsSplashBeforeVictoryAndNoFurtherGameplayCues()
        {
            _arena.Boss.TryTakeDamage(new DamageInfo(1180));
            Step(JiangMenshenStateMachine.TransitionFrames);
            _arena.SetPositions(KuaihuolinLayout.Jar(1), KuaihuolinLayout.BossSpawn);
            Press(PlayerCommand.Interact);
            _cues.Clear();
            Press(PlayerCommand.Interact);
            Step(12);
            Assert.That(_arena.Outcome, Is.EqualTo(EncounterOutcome.Victory));
            _arena.Player.AddDrunk(100);
            Assert.That(_cues.ConvertAll(e => e.Type), Is.EqualTo(new[]
                { CombatCueType.PropThrown, CombatCueType.WineSplash, CombatCueType.Victory }));
        }

        [Test]
        public void RestartRequestedByCueCannotSplitVatContactAcrossRounds()
        {
            _arena.Cues.Emitted += cue =>
            {
                if (cue.Type == CombatCueType.VatBroken)
                    _arena.Reset();
            };
            Step(3);
            _arena.TryBreakVat(0);
            Assert.That(_cues.ConvertAll(cue => cue.Frame), Is.EqualTo(new[] { 3, 3 }));
            Step(1);
            Assert.That(_arena.Frame, Is.EqualTo(1));
            Assert.That(_arena.IsVatBroken(0), Is.False);
            Assert.That(_arena.Boss.WetZoneCount, Is.Zero);
            Assert.That(_arena.Cues.CurrentFrame, Is.Empty);
        }

        [Test]
        public void ParrySubscriberCanReadThePostureBreakOnTheContactFrame()
        {
            FaceOff();
            _arena.Boss.TryTakeDamage(new DamageInfo(0, 74));
            Assert.That(_arena.Boss.TryStartAttack(BossMove.StraightPunch), Is.True);
            HudViewState atParry = default;
            _arena.Cues.Emitted += cue =>
            {
                if (cue.Type == CombatCueType.Parry)
                    atParry = CombatHudPresenter.Present(CombatHudPresenter.Capture(_arena.Player, _arena.Boss));
            };
            Step(17);
            Press(PlayerCommand.Guard);
            Assert.That(atParry.BossPosture, Is.EqualTo(100));
            Assert.That(atParry.CanExecute, Is.True);
        }

        [Test]
        public void KickSubscribersSeeBothFrozenClocksAndResetClearsPendingLaunch()
        {
            FaceOff();
            var clocks = new List<int>();
            _arena.Cues.Emitted += cue =>
            {
                clocks.Add(_arena.Player.Hitstop.RemainingFrames);
                clocks.Add(_arena.Boss.Hitstop.RemainingFrames);
            };
            _arena.Player.Courage.Add(200);
            Press(PlayerCommand.Finisher);
            Step(20);
            Assert.That(clocks, Is.EqualTo(new[] { 4, 4, 10, 10 }));
            _arena.Reset();
            Step(12);
            Assert.That(_arena.BossPosition, Is.EqualTo(KuaihuolinLayout.BossSpawn));
            Assert.That(_arena.Boss.Hitstop.IsFrozen, Is.False);
        }

        [Test]
        public void ExecutionAndVictoryObserversSeeThePaidDrunkCost()
        {
            _arena.Boss.TryTakeDamage(new DamageInfo(850));
            Step(JiangMenshenStateMachine.TransitionFrames);
            _arena.Boss.TryTakeDamage(new DamageInfo(0, 100));
            _arena.Player.AddDrunk(40);
            var readings = new List<float>();
            _arena.Cues.Emitted += cue => readings.Add(_arena.Player.Drunk);
            _arena.Finished += outcome => readings.Add(_arena.Player.Drunk);
            Press(PlayerCommand.Finisher);
            Step(8);
            Assert.That(readings, Is.EqualTo(new[] { 15f, 15f, 15f }));
        }

        [Test]
        public void NestedVictoryWaitsForBothVatCuesAndPrecedesFinished()
        {
            var order = new List<string>();
            _arena.Cues.Emitted += cue =>
            {
                if (cue.Type == CombatCueType.VatBroken)
                    _arena.Boss.TryTakeDamage(new DamageInfo(1200));
            };
            _arena.Cues.Emitted += cue => order.Add(cue.Type.ToString());
            _arena.Finished += outcome => order.Add("Finished");
            Assert.That(_arena.TryBreakVat(1), Is.True);
            Assert.That(order, Is.EqualTo(new[] { "VatBroken", "WineSplash", "Victory", "Finished" }));
        }

        [Test]
        public void ChargeCannotReachThroughThePillarOneStepBeforeBodyContact()
        {
            PhaseTwo();
            _arena.SetPositions(new ArenaPoint(4.5f, -2.33f), new ArenaPoint(4.5f, -0.16f));
            Assert.That(_arena.Boss.TryStartAttack(BossMove.Charge), Is.True);
            Step(32);
            Assert.That(_arena.Player.Hp, Is.EqualTo(100));
            Step(1);
            Assert.That(_arena.Boss.State, Is.EqualTo(BossState.PillarStun));
            Assert.That(_arena.Player.Hp, Is.EqualTo(100));
        }

        [Test]
        public void DefeatSubscribersSeeTheLethalPunchFreezeOnBothSides()
        {
            FaceOff();
            _arena.Player.TryTakeDamage(new DamageInfo(90));
            Step(30);
            var clocks = new List<int>();
            _arena.Finished += outcome =>
            {
                clocks.Add(_arena.Player.Hitstop.RemainingFrames);
                clocks.Add(_arena.Boss.Hitstop.RemainingFrames);
            };
            Assert.That(_arena.Boss.TryStartAttack(BossMove.StraightPunch), Is.True);
            Step(18);
            Assert.That(_arena.Outcome, Is.EqualTo(EncounterOutcome.Defeat));
            Assert.That(clocks, Is.EqualTo(new[] { 4, 4 }));
        }

        [Test]
        public void SimultaneousLethalContactsResolvePlayerFirstAndCloseTheOtherSwing()
        {
            _arena.Boss.TryTakeDamage(new DamageInfo(1182));
            Step(JiangMenshenStateMachine.TransitionFrames);
            _arena.Player.TryTakeDamage(new DamageInfo(90));
            Step(30);
            FaceOff();
            Assert.That(_arena.Boss.TryStartAttack(BossMove.StraightPunch), Is.True);
            Step(10);
            Press(PlayerCommand.Light);
            Step(7);
            Assert.That(_arena.Outcome, Is.EqualTo(EncounterOutcome.Victory));
            Assert.That(_arena.Player.Hp, Is.EqualTo(10));
        }

        [Test]
        public void SidesteppingDuringChargeWarningLeavesThePillarOnTheOriginalLine()
        {
            PhaseTwo();
            ArenaPoint pillar = KuaihuolinLayout.Pillar(1);
            var boss = new ArenaPoint(pillar.X, pillar.Z + 3f);
            _arena.SetPositions(new ArenaPoint(pillar.X, pillar.Z + 1.5f), boss);
            Assert.That(_arena.Boss.TryStartAttack(BossMove.Charge), Is.True);
            Step(12);
            _arena.SetPositions(new ArenaPoint(pillar.X - 5f, pillar.Z), boss);
            Step(32);
            Assert.That(_arena.Boss.State, Is.EqualTo(BossState.PillarStun));
            Assert.That(_arena.Player.Hp, Is.EqualTo(100));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void SecondKickLaunchesAfterHitstopAndBreaksTheVatInItsPath(int index)
        {
            float x = KuaihuolinLayout.Vat(index).X;
            _arena.SetPositions(new ArenaPoint(x, 0), new ArenaPoint(x, 1));
            _arena.Player.Courage.Add(200);
            Press(PlayerCommand.Finisher);
            Step(12 + 4 + 4);
            Assert.That(_cues[1].Type, Is.EqualTo(CombatCueType.SecondKick));
            Step(10);
            Assert.That(_arena.BossPosition.Z, Is.EqualTo(1f));
            Assert.That(_arena.IsVatBroken(index), Is.False);
            Step(12);
            Assert.That(_arena.BossPosition.Z, Is.EqualTo(6.5f).Within(0.001f));
            Assert.That(_arena.IsVatBroken(index), Is.True);
            Assert.That(_arena.Boss.WetZoneCount, Is.EqualTo(1));
            Assert.That(_cues.ConvertAll(cue => cue.Type), Is.EqualTo(new[]
                { CombatCueType.FirstKick, CombatCueType.SecondKick, CombatCueType.VatBroken, CombatCueType.WineSplash }));
        }

        [Test]
        public void BreakingOnlyAVatDoesNotAwardACombatHit()
        {
            _arena.SetPositions(KuaihuolinLayout.Vat(0), KuaihuolinLayout.BossSpawn);
            Press(PlayerCommand.Light);
            Step(7);
            Assert.That(_arena.IsVatBroken(0), Is.True);
            Assert.That(_arena.Player.Courage.Current, Is.Zero);
            Assert.That(_arena.Player.Hitstop.IsFrozen, Is.False);
        }

        [Test]
        public void VictorySubscriberSeesCourageAndHitstopOfTheKillingBlow()
        {
            _arena.Boss.TryTakeDamage(new DamageInfo(1182));
            Step(JiangMenshenStateMachine.TransitionFrames);
            FaceOff();
            float courage = 0;
            int hitstop = 0;
            _arena.Finished += result =>
            {
                courage = _arena.Player.Courage.Current;
                hitstop = _arena.Player.Hitstop.RemainingFrames;
            };
            Press(PlayerCommand.Light);
            Step(7);
            Assert.That(_arena.Outcome, Is.EqualTo(EncounterOutcome.Victory));
            Assert.That(courage, Is.EqualTo(8));
            Assert.That(hitstop, Is.EqualTo(3));
            Assert.That(_arena.Player.Courage.Current, Is.EqualTo(8));
        }

        [Test]
        public void HudCaptureFreezesBothCombatantsAndUsesLivePostureCaps()
        {
            var player = new PlayerStateMachine(maxHp: 200f);
            player.AddDrunk(85);
            player.TryTakeDamage(new DamageInfo(100, 25));
            var boss = new JiangMenshenStateMachine();
            boss.TryTakeDamage(new DamageInfo(600));
            for (int i = 0; i < JiangMenshenStateMachine.TransitionFrames; i++)
                boss.TickFrame(hasTarget: false);
            boss.NotifyPlayerFeintSuccess();
            boss.TryStartAttack(BossMove.Charge);
            boss.TryTakeDamage(new DamageInfo(0, 30));
            CombatSnapshot snapshot = CombatHudPresenter.Capture(player, boss);
            boss.TryTakeDamage(new DamageInfo(0, 90));
            HudViewState hud = CombatHudPresenter.Present(snapshot);
            Assert.That(hud.PlayerHp, Is.EqualTo(130));
            Assert.That(hud.PlayerMaxHp, Is.EqualTo(200));
            Assert.That(hud.PlayerHpFill, Is.EqualTo(0.65f));
            Assert.That(hud.PendingBleed, Is.EqualTo(30));
            Assert.That(hud.PendingBleedFill, Is.EqualTo(0.15f));
            Assert.That(hud.PendingBleedEdge, Is.EqualTo(0.8f).Within(0.0001f));
            Assert.That(hud.ShowPendingBleed, Is.True);
            Assert.That(hud.PendingBleedPulseSeconds, Is.EqualTo(0.36f));
            Assert.That(hud.PlayerPosture, Is.EqualTo(25));
            Assert.That(hud.PlayerPostureMax, Is.EqualTo(100));
            Assert.That(hud.PlayerPostureFill, Is.EqualTo(0.25f));
            Assert.That(hud.ShowPlayerPosture, Is.True);
            Assert.That(hud.GourdCharges, Is.EqualTo(4));
            Assert.That(hud.BossName, Is.EqualTo("快活林 · 蒋忠（蒋门神）"));
            Assert.That(hud.BossPhase, Is.EqualTo(2));
            Assert.That(hud.BossPhaseDots, Is.EqualTo(2));
            Assert.That(hud.BossHp, Is.EqualTo(600));
            Assert.That(hud.BossMaxHp, Is.EqualTo(1200));
            Assert.That(hud.BossHpFill, Is.EqualTo(0.5f));
            Assert.That(hud.BossPosture, Is.EqualTo(30));
            Assert.That(hud.BossPostureMax, Is.EqualTo(120));
            Assert.That(hud.BossPostureFill, Is.EqualTo(0.25f));
            Assert.That(hud.Suspicion, Is.EqualTo(0.4f));
            Assert.That(hud.UnblockableWarning, Is.True);
            Assert.That(hud.CanExecute, Is.False);
            HudViewState broken = CombatHudPresenter.Present(CombatHudPresenter.Capture(player, boss));
            Assert.That(broken.UnblockableWarning, Is.False);
            Assert.That(broken.CanExecute, Is.True);
        }

        [TestCase(24, DrunkTier.Sober, "清醒", "#C8BFAA", "#ECE5D5", 0f)]
        [TestCase(25, DrunkTier.Tipsy, "微醺", "#C6822A", "#F4CE88", 0f)]
        [TestCase(59, DrunkTier.Tipsy, "微醺", "#C6822A", "#F4CE88", 0f)]
        [TestCase(60, DrunkTier.Exhilarated, "酣畅 ★", "#D97B1E", "#FFD886", 2.6f)]
        [TestCase(84, DrunkTier.Exhilarated, "酣畅 ★", "#D97B1E", "#FFD886", 2.6f)]
        [TestCase(85, DrunkTier.Wasted, "烂醉", "#8F241B", "#E96A5B", 1.4f)]
        public void HudLiquidUsesTierPalette(int amount, DrunkTier tier, string label, string bottom, string top, float pulse)
        {
            var player = new PlayerStateMachine();
            player.AddDrunk(amount);
            var snapshot = CombatHudPresenter.Capture(player, new JiangMenshenStateMachine());
            var hud = CombatHudPresenter.Present(snapshot);
            Assert.That(hud.Drunk, Is.EqualTo(amount));
            Assert.That(hud.DrunkFill, Is.EqualTo(amount / 100f));
            Assert.That(hud.DrunkTier, Is.EqualTo(tier));
            Assert.That(hud.DrunkLabel, Is.EqualTo(label));
            Assert.That(hud.DrunkBottomColor, Is.EqualTo(bottom));
            Assert.That(hud.DrunkTopColor, Is.EqualTo(top));
            Assert.That(hud.DrunkVignettePulseSeconds, Is.EqualTo(pulse));
            Assert.That(hud.DrunkSway, Is.EqualTo(amount > 24));
            Assert.That(CombatHudPresenter.Present(snapshot, drunkSwayEnabled: false).DrunkSway, Is.False);
        }

        [TestCase(37, 0, 37, 0, 0, false)]
        [TestCase(199, 1, 100, 99, 0, false)]
        [TestCase(200, 2, 100, 100, 0, true)]
        [TestCase(278, 2, 100, 100, 78, true)]
        [TestCase(300, 3, 100, 100, 100, true)]
        public void HudCourageSegmentsAndReadyPulse(int value, int slots, int first, int second, int third, bool ready)
        {
            var hud = CombatHudPresenter.Present(new CombatSnapshot(100, 0, 0, value, 0, DrunkTier.Sober,
                4, "Boss", 1200, 0, 1, false));
            Assert.That(hud.Courage, Is.EqualTo(value));
            Assert.That(hud.CourageSlots, Is.EqualTo(slots));
            Assert.That(hud.CourageBead1, Is.EqualTo(first));
            Assert.That(hud.CourageBead2, Is.EqualTo(second));
            Assert.That(hud.CourageBead3, Is.EqualTo(third));
            Assert.That(hud.IsKickReady, Is.EqualTo(ready));
            Assert.That(hud.PulseCourage, Is.EqualTo(ready));
            Assert.That(hud.CouragePulseSeconds, Is.EqualTo(ready ? 1.3f : 0f));
        }

        [Test]
        public void HudThresholdsAndReducedMotionKeepPromptsVisibleWithoutPulses()
        {
            var low = CombatHudPresenter.Present(new CombatSnapshot(100, 0.2f, 1, 0, 0, DrunkTier.Sober,
                2, "Boss", 800, 100, 2, false, suspicion: 0.599f));
            Assert.That(low.ShowPlayerPosture, Is.False);
            Assert.That(low.ShowPendingBleed, Is.False);
            Assert.That(low.IsSuspicious, Is.False);
            Assert.That(low.SuspicionColor, Is.EqualTo("#E2A458"));
            Assert.That(low.CanExecute, Is.False);
            var reduced = CombatHudPresenter.Present(new CombatSnapshot(99, 20, 1.1f, 200, 90, DrunkTier.Wasted,
                1, "Boss", 0, 100, 3, false, suspicion: 0.6f), reducedMotion: true);
            Assert.That(reduced.ShowPendingBleed, Is.True);
            Assert.That(reduced.PendingBleedEdge, Is.EqualTo(1f));
            Assert.That(reduced.PendingBleedPulseSeconds, Is.Zero);
            Assert.That(reduced.IsKickReady, Is.True);
            Assert.That(reduced.PulseCourage, Is.False);
            Assert.That(reduced.DrunkSway, Is.False);
            Assert.That(reduced.DrunkVignettePulseSeconds, Is.Zero);
            Assert.That(reduced.IsSuspicious, Is.True);
            Assert.That(reduced.SuspicionColor, Is.EqualTo("#D4473A"));
            Assert.That(reduced.BossPhaseDots, Is.Zero);
            Assert.That(reduced.CanExecute, Is.False);
        }

        [TestCase(PropKind.Stool)]
        [TestCase(PropKind.WineJar)]
        public void HudThrowRemainsAvailableAtZeroDurability(PropKind kind)
        {
            var player = new PlayerStateMachine();
            var boss = new JiangMenshenStateMachine();
            var prop = new PropDurability(kind);
            player.TryEquipWeapon(prop);
            for (int uses = 0; uses <= 3; uses++)
            {
                var held = CombatHudPresenter.Present(CombatHudPresenter.Capture(player, boss));
                Assert.That(held.WeaponKind, Is.EqualTo(kind));
                Assert.That(held.HasTemporaryWeapon, Is.True);
                Assert.That(held.SmashesRemaining, Is.EqualTo(3 - uses));
                Assert.That(held.CanThrow, Is.True);
                if (uses < 3)
                    prop.TrySmash();
            }
            player.Press(PlayerCommand.Interact);
            for (int i = 0; i <= 12; i++)
                player.TickFrame();
            var empty = CombatHudPresenter.Present(CombatHudPresenter.Capture(player, boss));
            Assert.That(empty.WeaponKind, Is.Null);
            Assert.That(empty.HasTemporaryWeapon, Is.False);
            Assert.That(empty.CanThrow, Is.False);
        }
    }
}

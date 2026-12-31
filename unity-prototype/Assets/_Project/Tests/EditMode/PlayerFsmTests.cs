using System;
using System.Collections.Generic;
using NUnit.Framework;
using Xingzhe.Combat;
using Xingzhe.Player;

namespace Xingzhe.Tests.EditMode
{
    public sealed class PlayerFsmTests
    {
        private const float Tolerance = 0.0001f;
        private PlayerStateMachine _player;

        [SetUp]
        public void SetUp()
        {
            _player = new PlayerStateMachine();
        }

        private void Step(int count)
        {
            for (int i = 0; i < count; i++)
                _player.TickFrame();
        }

        private void PressAndStep(PlayerCommand command)
        {
            _player.Press(command);
            _player.TickFrame();
        }

        [Test]
        public void StateOrderMatchesAllTenPriorities()
        {
            Assert.That(Enum.GetValues(typeof(PlayerStateType)), Is.EqualTo(new[]
            {
                PlayerStateType.Dead, PlayerStateType.Staggered, PlayerStateType.Finisher,
                PlayerStateType.CounterSuccess, PlayerStateType.GuardOrParry, PlayerStateType.Dodge,
                PlayerStateType.Attack, PlayerStateType.Drink, PlayerStateType.FeintDrunk,
                PlayerStateType.Locomotion
            }));
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Locomotion));
        }

        [TestCase(0f, PlayerStateType.GuardOrParry)]
        [TestCase(200f, PlayerStateType.Finisher)]
        public void HighestAffordableCommandWinsAndClearsTheRest(float courage, PlayerStateType expected)
        {
            _player.Courage.Add(courage);
            _player.Press(PlayerCommand.FeintDrunk);
            _player.Press(PlayerCommand.Drink);
            _player.Press(PlayerCommand.Light);
            _player.Press(PlayerCommand.Dodge);
            _player.Press(PlayerCommand.Guard);
            PressAndStep(PlayerCommand.Finisher);
            Assert.That(_player.State, Is.EqualTo(expected));

            _player.Release(PlayerCommand.Guard);
            Step(1);
            Assert.That(_player.State, Is.EqualTo(courage == 0f ? PlayerStateType.Locomotion : expected));
        }

        [Test]
        public void BreakInterruptsArmoredFinisherAndDeathOverridesStagger()
        {
            _player.Courage.Add(300f);
            PressAndStep(PlayerCommand.Finisher);
            Assert.That(_player.TryTakeDamage(new DamageInfo(40f)), Is.False);
            Step(12);
            Assert.That(_player.IsInvulnerable, Is.False);
            _player.TryTakeDamage(new DamageInfo(10f, 100f));
            Assert.That(_player.Posture.IsBroken, Is.True);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Staggered));
            PressAndStep(PlayerCommand.Guard);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Staggered));
            _player.TryTakeDamage(new DamageInfo(90f));
            PressAndStep(PlayerCommand.Light);
            Assert.That(_player.Hp, Is.Zero);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Dead));
            Assert.That(_player.TryTakeDamage(new DamageInfo(10f)), Is.False);
        }

        [Test]
        public void CatalogOverrideDrivesCancellationAndActiveFramesWithoutJson()
        {
            var catalog = new PlayerAttackCatalog();
            PlayerMove move = catalog.FindById("wusong_light_1");
            catalog.Override(new PlayerAttack(move, "wusong_light_1", 4, 2, 7, 7, 23f, 6f, 9f, 0f));
            _player = new PlayerStateMachine(catalog: catalog);
            PressAndStep(PlayerCommand.Light);
            Step(4);
            Assert.That(_player.CurrentHit.damage, Is.EqualTo(23f));
            _player.ConfirmHit();
            Assert.That(_player.Courage.Current, Is.EqualTo(9f));
            Step(1);
            PressAndStep(PlayerCommand.Heavy);
            Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.Light1));
            Step(1);
            Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.Heavy));
        }

        [Test]
        public void BrokenPosturePreemptsBufferedCommandsEvenOutsideDamageResolution()
        {
            _player.Courage.Add(200f);
            _player.Posture.AddPosture(_player.Posture.Max);
            PressAndStep(PlayerCommand.Finisher);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Staggered));
            Assert.That(_player.Courage.Current, Is.EqualTo(200f));
            Step(14);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Locomotion));
            Assert.That(_player.Posture.Current, Is.Zero);
        }

        [Test]
        public void FourLightsCancelAtTheirOwnWindowsAndTheLastOneEndsTheCombo()
        {
            PressAndStep(PlayerCommand.Light);
            int[] cancelFrames = { 14, 12, 15, 37 };
            PlayerMove[] moves = { PlayerMove.Light1, PlayerMove.Light2, PlayerMove.Light3, PlayerMove.Light4 };
            for (int stage = 0; stage < moves.Length; stage++)
            {
                Assert.That(_player.Attack.Move, Is.EqualTo(moves[stage]));
                Assert.That(_player.StateFrame, Is.Zero);
                int swing = _player.SwingId;
                Step(cancelFrames[stage] - 2);
                PressAndStep(PlayerCommand.Light);
                Assert.That(_player.StateFrame, Is.EqualTo(cancelFrames[stage] - 1));
                Assert.That(_player.SwingId, Is.EqualTo(swing));
                Step(1);
                Assert.That(_player.SwingId, Is.Not.EqualTo(swing));
            }
            Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.Light1));
        }

        [TestCase(PlayerCommand.Guard, PlayerStateType.GuardOrParry)]
        [TestCase(PlayerCommand.Dodge, PlayerStateType.Dodge)]
        public void DefenseCanCancelFrameTwoButNotFrameThree(PlayerCommand command, PlayerStateType expected)
        {
            PressAndStep(PlayerCommand.Light);
            Step(1);
            PressAndStep(command);
            Assert.That(_player.State, Is.EqualTo(expected));

            _player = new PlayerStateMachine();
            PressAndStep(PlayerCommand.Light);
            Step(2);
            PressAndStep(command);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Attack));
            Assert.That(_player.StateFrame, Is.EqualTo(3));
            Step(11);
            Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.Light1));
        }

        [TestCase(9, PlayerMove.Light2)]
        [TestCase(10, PlayerMove.Light1)]
        public void InputAgeAtCancelFrameIncludesNineButExpiresAtTen(int age, PlayerMove expected)
        {
            PressAndStep(PlayerCommand.Light);
            Step(14 - age - 1);
            _player.Press(PlayerCommand.Light);
            Step(age + 1);
            Assert.That(_player.Attack.Move, Is.EqualTo(expected));
        }

        [Test]
        public void OnlyDefenseCanCancelEarlyAndOnlyCombatCommandsCanCancelRecovery()
        {
            _player.Courage.Add(200f);
            PressAndStep(PlayerCommand.Light);
            PressAndStep(PlayerCommand.Finisher);
            Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.Light1));
            Step(12);
            PressAndStep(PlayerCommand.Drink);
            Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.Light1));
            PressAndStep(PlayerCommand.Finisher);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Finisher));
            Assert.That(_player.Courage.Current, Is.Zero);
            Step(22);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Finisher));
            Step(15);
            PressAndStep(PlayerCommand.Dodge);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Finisher));
            Step(3);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Dodge));
        }

        [TestCase(99f, PlayerMove.Heavy, 99f, 20f)]
        [TestCase(100f, PlayerMove.SwitchHeavy, 0f, 12f)]
        [TestCase(225f, PlayerMove.SwitchHeavy, 125f, 12f)]
        public void HeavySwitchesAtOneSlotAndPaysOnce(float courage, PlayerMove move, float remaining, float drunk)
        {
            _player.Courage.Add(courage);
            _player.AddDrunk(20f);
            PressAndStep(PlayerCommand.Light);
            Step(13);
            PressAndStep(PlayerCommand.Heavy);
            Assert.That(_player.Attack.Move, Is.EqualTo(move));
            Step(1);
            Assert.That(_player.Courage.Current, Is.EqualTo(remaining));
            Assert.That(_player.Drunk, Is.EqualTo(drunk));
        }

        [TestCase(84f, 0f, 44)]
        [TestCase(85f, 0f, 48)]
        [TestCase(85f, 100f, 39)]
        public void WastedHeavyLocksExtraRecoveryAtStartup(float drunk, float courage, int total)
        {
            _player.Courage.Add(courage);
            _player.AddDrunk(drunk);
            PressAndStep(PlayerCommand.Heavy);
            Step(total - 2);
            PressAndStep(PlayerCommand.Dodge);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Attack));
            Step(1);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Dodge));
        }

        [Test]
        public void GuardParriesThroughFrameNineAndCanBranchToLightTwo()
        {
            DamageInfo counter = default;
            int target = 0;
            _player.CounterHit += (id, hit) => { target = id; counter = hit; };
            PressAndStep(PlayerCommand.Guard);
            Step(9);
            _player.TryTakeDamage(new DamageInfo(20f, attackerId: 25));
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.CounterSuccess));
            Assert.That(_player.Hp, Is.EqualTo(100f));
            Assert.That(_player.Courage.Current, Is.EqualTo(35f));
            Assert.That(target, Is.EqualTo(25));
            Assert.That(counter.postureDamage, Is.EqualTo(26f));
            Assert.That(_player.Hitstop.RemainingFrames, Is.EqualTo(6));
            _player.Press(PlayerCommand.Light);
            Step(7);
            Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.Light2));
        }

        [TestCase(10, true)]
        [TestCase(0, false)]
        public void OrdinaryBlockReducesDamageAndHoldingDoesNotRefreshParry(int frame, bool parryable)
        {
            PressAndStep(PlayerCommand.Guard);
            Step(frame);
            _player.TryTakeDamage(new DamageInfo(20f, isParryable: parryable));
            Assert.That(_player.Hp, Is.EqualTo(96f));
            Assert.That(_player.Posture.Current, Is.EqualTo(16f));
            Assert.That(_player.Courage.Current, Is.EqualTo(5f));
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Staggered));
            Step(14);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.GuardOrParry));
            _player.TryTakeDamage(new DamageInfo(20f));
            Assert.That(_player.Hp, Is.EqualTo(92f));
        }

        [Test]
        public void UnblockableIgnoresGuardAndBrokenPostureRecoversAfterStagger()
        {
            PressAndStep(PlayerCommand.Guard);
            _player.TryTakeDamage(new DamageInfo(20f, 100f, isUnblockable: true));
            Assert.That(_player.Hp, Is.EqualTo(80f));
            Assert.That(_player.Posture.IsBroken, Is.True);
            Step(14);
            Assert.That(_player.Posture.Current, Is.Zero);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Locomotion));
        }

        [TestCase(24f, 11)]
        [TestCase(25f, 13)]
        [TestCase(85f, 13)]
        public void DodgeStartsAfterOneFrameWithOneNearMissReward(float drunk, int frames)
        {
            _player.AddDrunk(drunk);
            PressAndStep(PlayerCommand.Dodge);
            Assert.That(_player.IsInvulnerable, Is.False);
            for (int i = 0; i < frames; i++)
            {
                Step(1);
                Assert.That(_player.IsInvulnerable, Is.True);
                Assert.That(_player.TryTakeDamage(new DamageInfo(20f)), Is.False);
            }
            Assert.That(_player.Courage.Current, Is.EqualTo(25f));
            Step(1);
            Assert.That(_player.IsInvulnerable, Is.False);
            Assert.That(_player.TryTakeDamage(new DamageInfo(20f)), Is.True);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Staggered));
        }

        private void ArmFeint(PlayerCommand reply)
        {
            PressAndStep(PlayerCommand.FeintDrunk);
            Step(5);
            Assert.That(_player.IsBaiting, Is.False);
            PressAndStep(reply);
            Assert.That(_player.IsBaiting, Is.True);
        }

        [TestCase(0f, 9, true)]
        [TestCase(0f, 10, false)]
        [TestCase(25f, 11, true)]
        [TestCase(25f, 12, false)]
        public void FeintAnswerHasItsOwnWindowIndependentOfNineFrameBuffer(float drunk, int age, bool success)
        {
            _player.AddDrunk(drunk);
            ArmFeint(PlayerCommand.Dodge);
            Step(age);
            _player.TryTakeDamage(new DamageInfo(20f));
            Assert.That(_player.State, Is.EqualTo(success ? PlayerStateType.CounterSuccess : PlayerStateType.Staggered));
            Assert.That(_player.Hp, Is.EqualTo(success ? 100f : 77f).Within(Tolerance));
            Assert.That(_player.Courage.Current, Is.EqualTo(success ? 55f : 0f));
        }

        [Test]
        public void FeintExitDoesNotResumeBaitingOnRepress()
        {
            PressAndStep(PlayerCommand.FeintDrunk);
            Step(6);
            _player.Release(PlayerCommand.FeintDrunk);
            Step(1);
            PressAndStep(PlayerCommand.FeintDrunk);
            Assert.That(_player.IsBaiting, Is.False);
            Step(7);
            Assert.That(_player.StateFrame, Is.Zero);
            Assert.That(_player.IsBaiting, Is.False);
            Step(6);
            Assert.That(_player.IsBaiting, Is.True);
        }

        [TestCase(0, true)]
        [TestCase(9, true)]
        [TestCase(10, false)]
        public void SuccessfulFeintChainsDirectlyDuringFirstTenUnfrozenDecisions(int delay, bool chains)
        {
            _player.Courage.Add(150f);
            _player.AddDrunk(60f);
            ArmFeint(PlayerCommand.Heavy);
            int counters = 0;
            _player.CounterHit += (id, hit) =>
            {
                counters++;
                Assert.That(id, Is.EqualTo(2));
                Assert.That(hit.damage, Is.EqualTo(35f * 1.3f).Within(Tolerance));
                Assert.That(hit.postureDamage, Is.EqualTo(38f * 1.35f).Within(Tolerance));
            };
            _player.TryTakeDamage(new DamageInfo(10f, attackerId: 2));
            Assert.That(counters, Is.EqualTo(1));
            Assert.That(_player.Courage.Current, Is.EqualTo(218.75f));
            Assert.That(_player.Drunk, Is.EqualTo(40f));
            Assert.That(_player.Hitstop.RemainingFrames, Is.EqualTo(8));
            Step(8 + delay);
            PressAndStep(PlayerCommand.Finisher);
            Assert.That(_player.State, Is.EqualTo(chains ? PlayerStateType.Finisher : PlayerStateType.CounterSuccess));
            Assert.That(_player.Courage.Current, Is.EqualTo(chains ? 18.75f : 218.75f));
            Assert.That(_player.Drunk, Is.EqualTo(chains ? 20f : 40f));
            if (chains)
            {
                Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.YuanyangKick));
                Assert.That(_player.StateFrame, Is.Zero);
            }
        }

        [Test]
        public void CounterDoesNotWaiveFinisherCost()
        {
            ArmFeint(PlayerCommand.Guard);
            _player.TryTakeDamage(new DamageInfo(20f));
            _player.Press(PlayerCommand.Finisher);
            Step(9);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.CounterSuccess));
            Assert.That(_player.Courage.Current, Is.EqualTo(55f));
        }

        [Test]
        public void InterruptedDrinkNeverHealsOrConsumesACharge()
        {
            PressAndStep(PlayerCommand.Drink);
            Step(15);
            _player.TryTakeDamage(new DamageInfo(50f));
            Step(40);
            Assert.That(_player.Hp, Is.EqualTo(50f));
            Assert.That(_player.Drunk, Is.Zero);
            Assert.That(_player.GourdCharges, Is.EqualTo(4));
        }

        [Test]
        public void DrinkAppliesOnceAtSixteenAndFullDrunkWaitsUntilLocomotion()
        {
            _player.TryTakeDamage(new DamageInfo(50f));
            Step(14);
            _player.AddDrunk(72f);
            PressAndStep(PlayerCommand.Drink);
            Step(15);
            Assert.That(_player.Hp, Is.EqualTo(50f));
            Step(1);
            Assert.That(_player.Hp, Is.EqualTo(85f));
            Assert.That(_player.Drunk, Is.EqualTo(100f));
            Assert.That(_player.GourdCharges, Is.EqualTo(3));
            Step(21);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Drink));
            Assert.That(_player.IsHiccupActive, Is.False);
            PressAndStep(PlayerCommand.Light);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Staggered));
            Assert.That(_player.IsHiccupActive, Is.True);
            Assert.That(_player.Hp, Is.EqualTo(85f));
        }

        [Test]
        public void FullDrunkStartsImmediatelyWhenAlreadyInLocomotionOrRecovery()
        {
            _player.AddDrunk(100f);
            Assert.That(_player.IsHiccupActive, Is.True);
            Step(48);
            PressAndStep(PlayerCommand.Light);
            Step(11);
            _player.AddDrunk(15f);
            Assert.That(_player.IsHiccupActive, Is.True);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Staggered));
            Assert.That(_player.UsesMeleeHitbox, Is.False);
        }

        [Test]
        public void FullDrunkWaitsForFirstRecoveryFrameAndLocksForFortyEightFrames()
        {
            PressAndStep(PlayerCommand.Light);
            _player.AddDrunk(100f);
            Step(10);
            Assert.That(_player.IsHiccupActive, Is.False);
            Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.Light1));
            PressAndStep(PlayerCommand.Guard);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Staggered));
            Assert.That(_player.IsHiccupActive, Is.True);
            _player.ConsumeDrunk(20f);
            Step(47);
            Assert.That(_player.IsHiccupActive, Is.True);
            Assert.That(_player.Drunk, Is.EqualTo(100f));
            Step(1);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Locomotion));
            Assert.That(_player.Drunk, Is.EqualTo(85f));
        }

        [Test]
        public void PendingHiccupCanBeCancelledBeforeRecovery()
        {
            PressAndStep(PlayerCommand.Heavy);
            _player.AddDrunk(100f);
            _player.ConsumeDrunk(20f);
            Step(22);
            Assert.That(_player.IsHiccupActive, Is.False);
            Assert.That(_player.Drunk, Is.EqualTo(80f));
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Attack));
        }

        [Test]
        public void SwitchHeavyTakesPriorityOverStoolAndKeepsItsDurability()
        {
            Assert.That(_player.TryEquipWeapon(), Is.True);
            _player.Courage.Add(100f);
            PressAndStep(PlayerCommand.Heavy);
            Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.SwitchHeavy));
            Assert.That(_player.Courage.Current, Is.Zero);
            Assert.That(_player.SmashesRemaining, Is.EqualTo(3));
        }

        [Test]
        public void ThrowOnlyReleasesAProjectileAndCannotAlsoConfirmAMeleeHit()
        {
            Assert.That(_player.TryEquipWeapon(throwableOnly: true), Is.True);
            Assert.That(_player.SmashesRemaining, Is.Zero);
            int releases = 0;
            _player.WeaponThrown += hit => releases++;
            PressAndStep(PlayerCommand.Interact);
            Step(12);
            Assert.That(releases, Is.EqualTo(1));
            Assert.That(_player.UsesMeleeHitbox, Is.False);
            _player.ConfirmHit();
            Assert.That(_player.Courage.Current, Is.Zero);
        }

        [Test]
        public void TemporaryWeaponSupportsThreeSmashesThenOneThrow()
        {
            _player.PickupRequested += () => _player.TryEquipWeapon();
            PressAndStep(PlayerCommand.Interact);
            Assert.That(_player.SmashesRemaining, Is.EqualTo(3));
            for (int use = 1; use <= 3; use++)
            {
                PressAndStep(PlayerCommand.Heavy);
                Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.StoolSmash));
                Step(14);
                Assert.That(_player.SmashesRemaining, Is.EqualTo(3 - use));
                Step(26);
            }
            Assert.That(_player.TryEquipWeapon(), Is.False);
            int throws = 0;
            _player.WeaponThrown += hit =>
            {
                throws++;
                Assert.That(hit.damage, Is.EqualTo(24f));
            };
            PressAndStep(PlayerCommand.Interact);
            Step(11);
            Assert.That(throws, Is.Zero);
            Step(16);
            Assert.That(throws, Is.EqualTo(1));
            Assert.That(_player.HasTemporaryWeapon, Is.False);
            PressAndStep(PlayerCommand.Heavy);
            Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.Heavy));
        }

        [Test]
        public void HitstopTakesMaximumAndFreezesTheLastFrameAndInputAge()
        {
            PressAndStep(PlayerCommand.Light);
            Step(4);
            _player.Press(PlayerCommand.Light);
            _player.Hitstop.Request(5);
            _player.Hitstop.Request(12);
            _player.Hitstop.Request(3);
            Assert.That(_player.Hitstop.RemainingFrames, Is.EqualTo(12));
            for (int i = 0; i < 12; i++)
            {
                Assert.That(_player.TickFrame(), Is.False);
                Assert.That(_player.StateFrame, Is.EqualTo(4));
            }
            Assert.That(_player.Hitstop.IsFrozen, Is.False);
            Step(10);
            Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.Light2));
        }

        [Test]
        public void PressingGuardAgainDuringHitstopStartsAFreshParryWindowOnThaw()
        {
            PressAndStep(PlayerCommand.Guard);
            Step(10);
            _player.Hitstop.Request(3);
            _player.Release(PlayerCommand.Guard);
            Step(1);
            _player.Press(PlayerCommand.Guard);
            Step(2);
            Assert.That(_player.StateFrame, Is.EqualTo(10));
            Step(1);
            Assert.That(_player.StateFrame, Is.Zero);
            _player.TryTakeDamage(new DamageInfo(20f));
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.CounterSuccess));
        }

        [Test]
        public void ReleasingFeintDuringHitstopOnlyAffectsTheFirstUnfrozenFrame()
        {
            ArmFeint(PlayerCommand.Dodge);
            _player.Hitstop.Request(3);
            _player.Release(PlayerCommand.FeintDrunk);
            Step(3);
            Assert.That(_player.StateFrame, Is.EqualTo(6));
            Assert.That(_player.IsBaiting, Is.True);
            Step(1);
            Assert.That(_player.IsBaiting, Is.False);
            Step(8);
            Assert.That(_player.State, Is.EqualTo(PlayerStateType.Locomotion));
        }

        [Test]
        public void FinisherPressedDuringCounterHitstopRunsOnceOnFirstUnfrozenFrame()
        {
            _player.Courage.Add(145f);
            ArmFeint(PlayerCommand.Heavy);
            _player.TryTakeDamage(new DamageInfo(12f));
            Step(2);
            _player.Press(PlayerCommand.Finisher);
            Step(6);
            Assert.That(_player.StateFrame, Is.Zero);
            Assert.That(_player.Courage.Current, Is.EqualTo(200f));
            Step(1);
            Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.YuanyangKick));
            Assert.That(_player.StateFrame, Is.Zero);
            Assert.That(_player.Courage.Current, Is.Zero);
        }

        [TestCase(9, PlayerMove.Light2)]
        [TestCase(10, PlayerMove.Light1)]
        public void HitstopInsideComboDoesNotMoveTheFrameFourteenBoundary(int age, PlayerMove expected)
        {
            PressAndStep(PlayerCommand.Light);
            int pressFrame = 14 - age;
            Step(pressFrame - 1);
            _player.Press(PlayerCommand.Light);
            Step(7 - _player.StateFrame);
            Assert.That(_player.StateFrame, Is.EqualTo(7));
            _player.ConfirmHit();
            Step(3);
            Assert.That(_player.StateFrame, Is.EqualTo(7));
            Step(6);
            Assert.That(_player.StateFrame, Is.EqualTo(13));
            Assert.That(_player.Attack.Move, Is.EqualTo(PlayerMove.Light1));
            Step(1);
            Assert.That(_player.Attack.Move, Is.EqualTo(expected));
        }

        [Test]
        public void LocalHitstopDoesNotAdvanceBleedOrFreezeAnotherActor()
        {
            var other = new PlayerStateMachine(2);
            _player.AddDrunk(85f);
            _player.TryTakeDamage(new DamageInfo(40f, hitstopFrames: 4, attackerId: 2));
            other.Press(PlayerCommand.Light);
            Step(4);
            Assert.That(other.TickFrame(), Is.True);
            Assert.That(_player.Hp, Is.EqualTo(72f));
            Assert.That(_player.PendingBleed, Is.EqualTo(12f));
            Assert.That(_player.StateFrame, Is.Zero);
            Step(1);
            Assert.That(_player.PendingBleed, Is.LessThan(12f));
            Assert.That(_player.StateFrame, Is.EqualTo(1));
        }

        private sealed class Target : IDamageable
        {
            public int TargetId { get; }
            public readonly List<DamageInfo> Hits = new List<DamageInfo>();

            public Target(int id) => TargetId = id;

            public bool TryTakeDamage(DamageInfo hit, IDamageable attacker = null)
            {
                Hits.Add(hit);
                return true;
            }
        }

        [Test]
        public void OrdinaryHitstopAllowsMoreTargetsInTheSameSwingButOnlyOneReward()
        {
            PressAndStep(PlayerCommand.Light);
            Step(7);
            var window = new HitboxWindow();
            window.SetFrame(_player.SwingId, _player.StateFrame, 7, 4);
            var first = new Target(2);
            var second = new Target(3);
            Assert.That(window.TryHit(first, _player.CurrentHit, _player), Is.True);
            _player.ConfirmHit();
            Assert.That(_player.Hitstop.IsFrozen, Is.True);
            Assert.That(window.TryHit(first, _player.CurrentHit, _player), Is.False);
            Assert.That(window.TryHit(second, _player.CurrentHit, _player), Is.True);
            _player.ConfirmHit();
            Assert.That(_player.Courage.Current, Is.EqualTo(8f));
        }

        [TestCase(false, 0f)]
        [TestCase(true, 0f)]
        [TestCase(true, 60f)]
        public void InterruptedSwingCannotHitAnotherTargetInTheSameFrame(bool feint, float attackerDrunk)
        {
            if (feint)
                ArmFeint(PlayerCommand.Heavy);
            else
                PressAndStep(PlayerCommand.Guard);

            var attacker = new PlayerStateMachine(2);
            attacker.AddDrunk(attackerDrunk);
            attacker.Press(PlayerCommand.Light);
            for (int i = 0; i <= 7; i++)
                attacker.TickFrame();

            var window = new HitboxWindow();
            window.SetFrame(attacker.SwingId, attacker.StateFrame, 7, 4);
            DamageInfo originalHit = attacker.CurrentHit;
            Assert.That(window.TryHit(_player, originalHit, attacker), Is.True);
            Assert.That(attacker.State, Is.EqualTo(PlayerStateType.Staggered));
            Assert.That(window.IsActive, Is.False);
            attacker.ConfirmHit();
            Assert.That(attacker.Courage.Current, Is.Zero);
            Assert.That(attacker.Hp, Is.EqualTo(feint ? 65f : 100f));
            Assert.That(attacker.Posture.Current, Is.EqualTo(feint ? 38f : 26f));
            var bystander = new Target(3);
            Assert.That(window.TryHit(bystander, originalHit, attacker), Is.False);
            Assert.That(bystander.Hits, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CounterFreezesBothParticipantsForTheLongerHitstop(bool feint)
        {
            if (feint)
                ArmFeint(PlayerCommand.Dodge);
            else
                PressAndStep(PlayerCommand.Guard);
            var attacker = new PlayerStateMachine(2);
            _player.TryTakeDamage(new DamageInfo(18f, hitstopFrames: 11, attackerId: 2), attacker);
            Assert.That(_player.Hitstop.RemainingFrames, Is.EqualTo(11));
            Assert.That(attacker.Hitstop.RemainingFrames, Is.EqualTo(11));
        }

        [Test]
        public void ParryingAHitboxReturnsPostureDamageToOnlyTheAttackingOwner()
        {
            PressAndStep(PlayerCommand.Guard);
            var source = new Target(9);
            var window = new HitboxWindow();
            window.SetFrame(1, 0, 0, 2);
            var hit = new DamageInfo(18f, attackerId: source.TargetId);
            Assert.That(window.TryHit(_player, hit, source), Is.True);
            Assert.That(window.TryHit(_player, hit, source), Is.False);
            Assert.That(source.Hits.Count, Is.EqualTo(1));
            Assert.That(source.Hits[0].postureDamage, Is.EqualTo(26f));
            Assert.That(source.Hits[0].attackerId, Is.EqualTo(_player.TargetId));
        }

        [Test]
        public void HitboxIsHalfOpenRejectsSelfAndDeduplicatesByOwnerUntilNewSwing()
        {
            var window = new HitboxWindow();
            var self = new Target(1);
            var target = new Target(2);
            var sameOwner = new Target(2);
            var second = new Target(3);
            var hit = new DamageInfo(18f, attackerId: 1);
            for (int frame = 0; frame < 22; frame++)
            {
                window.SetFrame(1, frame, 7, 4);
                Assert.That(window.IsActive, Is.EqualTo(frame >= 7 && frame < 11));
                Assert.That(window.TryHit(self, hit), Is.False);
                Assert.That(window.TryHit(target, hit), Is.EqualTo(frame == 7));
                Assert.That(window.TryHit(sameOwner, hit), Is.False);
                Assert.That(window.TryHit(second, hit), Is.EqualTo(frame == 7));
            }
            window.SetFrame(2, 7, 7, 4);
            Assert.That(window.TryHit(target, hit), Is.True);
            window.Close();
            Assert.That(window.TryHit(target, hit), Is.False);
            window.SetFrame(2, 8, 7, 4);
            Assert.That(window.TryHit(target, hit), Is.False);
            Assert.That(target.Hits.Count, Is.EqualTo(2));
        }

        [Test]
        public void HitConfirmationGrantsCourageOnceAndRequestsAttackHitstop()
        {
            PressAndStep(PlayerCommand.Light);
            _player.ConfirmHit();
            Assert.That(_player.Courage.Current, Is.Zero);
            Step(7);
            _player.ConfirmHit();
            _player.ConfirmHit();
            Assert.That(_player.Courage.Current, Is.EqualTo(8f));
            Assert.That(_player.Hitstop.RemainingFrames, Is.EqualTo(3));
            Step(3);
            Assert.That(_player.StateFrame, Is.EqualTo(7));
        }

        [Test]
        public void YuanyangKickHitsOncePerLegAndOnlyLastKickLaunches()
        {
            var window = new HitboxWindow();
            var target = new Target(5);
            _player.Courage.Add(200f);
            PressAndStep(PlayerCommand.Finisher);
            for (int frame = 0; frame < 21; frame++)
            {
                PlayerAttack attack = _player.Attack;
                window.SetFrame(_player.SwingId, _player.StateFrame, attack.StartupFrames, attack.ActiveFrames);
                if (window.TryHit(target, _player.CurrentHit))
                    _player.ConfirmHit();
                Assert.That(target.Hits.Count, Is.EqualTo(frame < 12 ? 0 : frame < 16 ? 1 : 2));
                if (frame == 16)
                    Step(10);
                Step(1);
            }
            Assert.That(target.Hits[0].damage, Is.EqualTo(55f).Within(Tolerance));
            Assert.That(target.Hits[0].knockbackDistance, Is.Zero);
            Assert.That(target.Hits[1].damage, Is.EqualTo(115f).Within(Tolerance));
            Assert.That(target.Hits[1].knockbackDistance, Is.EqualTo(5.5f));
        }
    }
}

using System;
using NUnit.Framework;
using Xingzhe.Arena;
using Xingzhe.Boss;
using Xingzhe.Combat;
using Xingzhe.Environment;
using Xingzhe.Player;
using Xingzhe.Presentation;
using Xingzhe.Progression;
using Xingzhe.Weapons;

namespace Xingzhe.Tests.EditMode
{
    public sealed class Pack6M3Tests
    {
        private PlayerSaveData _save;
        private KuaihuolinEncounter _chapter;
        private PlayerStateMachine Player => _chapter.Player;
        private WusanguowangOpening Opening => _chapter.Opening;

        [SetUp]
        public void SetUp()
        {
            _save = new PlayerSaveData();
            _chapter = new KuaihuolinEncounter(_save);
        }

        private void Steps(int frames)
        {
            for (int i = 0; i < frames; i++)
                Assert.That(_chapter.TickFrame(false), Is.True);
        }

        private void DefeatGuard()
        {
            Assert.That(Opening.Guard.TryTakeDamage(new DamageInfo(150)), Is.True);
            Steps(1);
        }

        [TestCase(0, 0)]
        [TestCase(1, 20)]
        [TestCase(2, 40)]
        [TestCase(3, 56)]
        public void BowlsAreOptionalAndSeparateFromTheGourd(int count, int expected)
        {
            int drinks = 0;
            _chapter.Cues.Emitted += cue => { if (cue.Type == CombatCueType.Drink) drinks++; };
            for (int i = 0; i < count; i++)
                Assert.That(Opening.TryDrinkBowl(), Is.True);
            if (count == 3)
                Assert.That(Opening.TryDrinkBowl(), Is.False);
            Steps(240);
            Assert.That(Opening.StartWarmup(), Is.True);
            Assert.That(Opening.StartWarmup(), Is.False);
            Assert.That(Opening.TryDrinkBowl(), Is.False);
            Assert.That(Opening.SelectWeapon(WeaponStyle.Blade), Is.False);
            Assert.That(drinks, Is.EqualTo(count));
            Assert.That(Player.Drunk, Is.EqualTo(expected));
            Assert.That(Player.GourdCharges, Is.EqualTo(4));
            Assert.That(_chapter.Boss.StateFrame, Is.Zero);
            Assert.That(Opening.Capture().bossMaxHp, Is.EqualTo(72));
        }

        [Test]
        public void RealInputsBeatBothGuardsAndFinishAllPhasesWithoutDirectDamageCalls()
        {
            var original = Player;
            Opening.TryDrinkBowl();
            Opening.TryDrinkBowl();
            Opening.TryDrinkBowl();
            Opening.StartWarmup();
            bool stool = false;
            for (int i = 0; i < 900 && _chapter.InOpening; ++i)
            {
                stool |= Opening.Guard.HasStool;
                if (Player.State == PlayerStateType.Locomotion && !Player.Hitstop.IsFrozen)
                    Player.Press(Opening.Guard.CanExecute ? PlayerCommand.Finisher : PlayerCommand.Heavy);
                Steps(1);
                Assert.That(_chapter.Boss.StateFrame, Is.Zero);
            }
            Assert.That(stool, Is.True);
            Assert.That(Opening.Stage, Is.EqualTo(OpeningStage.Boss));
            Assert.That(Player, Is.SameAs(original));
            Assert.That(_save.Mastery.Points(WeaponStyle.Unarmed), Is.Positive);
            Assert.That(Player.ExecutionTarget, Is.SameAs(_chapter.Boss));
            Assert.That(_chapter.HasDroppedStool, Is.True);
            Assert.That(Player.Courage.Current, Is.Positive);
            Assert.That(Player.Drunk, Is.Positive);

            // Hold the duel at contact distance with decisions off, using real damage and break rules.
            _chapter.SetPositions(new ArenaPoint(0, -1), default);
            bool p2 = false, p3 = false;
            for (int i = 0; i < 2200 && !_chapter.IsComplete; i++)
            {
                p2 |= _chapter.Boss.CurrentPhase == BossPhase.P2;
                p3 |= _chapter.Boss.CurrentPhase == BossPhase.P3;
                if (Player.State == PlayerStateType.Locomotion && _chapter.Boss.State != BossState.PhaseTransition)
                    Player.Press(_chapter.Boss.CanExecute ? PlayerCommand.Finisher : PlayerCommand.Heavy);
                Steps(1);
            }
            Assert.That(p2 && p3, Is.True);
            Assert.That(_chapter.Outcome, Is.EqualTo(EncounterOutcome.Victory));
            Assert.That(_chapter.Rating.Title, Is.Not.Null);
            Assert.That(_chapter.Rating.ElapsedFrames, Is.EqualTo(_chapter.Frame));
            Assert.That(_save.Moves.IsUnlocked("wusong_drunken_sidestep"), Is.True);
            Assert.That(_save.Gourd.Capacity, Is.EqualTo(5));
            Assert.That(_save.CompleteChapter(3), Is.False);
            Assert.That(_chapter.TickFrame(), Is.False);
            _chapter.Reset();
            Assert.That(Opening.InShops, Is.True);
            Assert.That(Player.GourdCharges, Is.EqualTo(5));
            Assert.That(_chapter.HasDroppedStool, Is.False);
            Assert.That(_chapter.Rating.Title, Is.Null);
        }

        [Test]
        public void WarmupPatrolIsVisibleAndTelegraphsBothAttacksBeforeContact()
        {
            Opening.StartWarmup();
            foreach (string move in new[] { "轻击", "横抡" })
            {
                var spawn = Opening.GuardPosition;
                Steps(10);
                Assert.That(Opening.Guard.State, Is.EqualTo(GuardMinionState.Patrol));
                Assert.That(Opening.GuardPosition.X, Is.Not.EqualTo(spawn.X));
                for (int frame = 0; frame < 100 && Opening.Guard.SwingId == 0; frame++)
                    Steps(1);
                Assert.That(Opening.Capture().bossName, Does.Contain(move));
                Assert.That(Opening.Guard.TryGetActiveHit(out _), Is.False);
                Steps(move == "轻击" ? 15 : 23);
                Assert.That(Opening.Capture().bossName, Does.Not.Contain(move));
                DefeatGuard();
                Steps(4);
            }
        }

        [Test]
        public void GuardParryFreezesBothClocksAndCountsOneContact()
        {
            Opening.StartWarmup();
            for (int i = 0; i < 120 && Opening.Guard.State != GuardMinionState.LightAttack; ++i)
                Steps(1);
            Steps(14);
            Player.Press(PlayerCommand.Guard);
            Steps(1);
            Assert.That(_chapter.Rating.Parries, Is.EqualTo(1));
            Assert.That(Player.Hp, Is.EqualTo(100));
            Assert.That(Opening.Guard.State, Is.EqualTo(GuardMinionState.Staggered));
            Steps(6);
            Assert.That(Opening.Guard.StateFrame, Is.Zero);
            Assert.That(Player.StateFrame, Is.Zero);
            Steps(1);
            Assert.That(Opening.Guard.StateFrame, Is.EqualTo(1));
            Assert.That(Player.StateFrame, Is.EqualTo(1));
            Assert.That(_chapter.Rating.Parries, Is.EqualTo(1));
        }

        [Test]
        public void GuardExecutionCannotApproachTheInactiveBossOrRetargetTheSecondGuard()
        {
            Opening.StartWarmup();
            Steps(60);
            var position = _chapter.PlayerPosition;
            Opening.Guard.TryTakeDamage(new DamageInfo(0, 40));
            Assert.That(Opening.Capture().canExecute, Is.True);
            Player.Press(PlayerCommand.Finisher);
            Steps(8);
            Assert.That(Opening.Stage, Is.EqualTo(OpeningStage.Boxer));
            Steps(1);
            Assert.That(Opening.Stage, Is.EqualTo(OpeningStage.StoolGuard));
            Assert.That(Opening.Capture().bossHp, Is.EqualTo(100));
            Assert.That(_chapter.PlayerPosition.DistanceSquared(position), Is.Zero);
            Assert.That(_chapter.Boss.Hp, Is.EqualTo(1200));
            Steps(20);
            Assert.That(Opening.Guard.Hp, Is.EqualTo(100));
        }

        [Test]
        public void OpeningPuddlesExpireInCombatTimeWithoutStartingTheDuel()
        {
            Opening.StartWarmup();
            _chapter.TryBreakVat(0);
            Player.Hitstop.Request(4);
            // Keep the guard in patrol while the spill ages.
            _chapter.SetPositions(new ArenaPoint(10, 7), default);
            Steps(4 + 719);
            Assert.That(_chapter.Boss.WetZoneCount, Is.EqualTo(1));
            Steps(1);
            Assert.That(_chapter.Boss.WetZoneCount, Is.Zero);
            Assert.That(_chapter.Boss.StateFrame, Is.Zero);
            Assert.That(_chapter.Boss.SwingId, Is.Zero);
        }

        [Test]
        public void UnarmedLightWithAPropStillTrainsFistsOnce()
        {
            Opening.StartWarmup();
            Steps(58);
            Assert.That(Player.TryEquipWeapon(), Is.True);
            Player.Press(PlayerCommand.Light);
            Steps(8);
            Player.ConfirmHit();
            Assert.That(Player.SmashesRemaining, Is.EqualTo(3));
            Assert.That(_save.Mastery.Points(WeaponStyle.Unarmed), Is.EqualTo(1));
        }

        [Test]
        public void GuardThrowCannotDamageBossAndCourtyardRefillPreservesPlayerAndDrop()
        {
            _save.Gourd.TryUpgrade();
            _chapter.Reset();
            Opening.StartWarmup();
            var point = KuaihuolinLayout.Jar(0);
            _chapter.SetPositions(point, _chapter.BossPosition);
            Assert.That(_chapter.TryPickUp(PropKind.WineJar, 0), Is.True);
            Player.Press(PlayerCommand.Interact);
            Steps(13);
            Assert.That(Opening.Guard.Hp, Is.EqualTo(48));
            Assert.That(_chapter.Boss.WetZoneCount, Is.EqualTo(1));
            Assert.That(_chapter.Boss.IsWineSoaked, Is.False);
            Assert.That(_chapter.Boss.Hp, Is.EqualTo(1200));
            Steps(20);
            Player.Press(PlayerCommand.Drink);
            Steps(39);
            Assert.That(Player.GourdCharges, Is.EqualTo(4));
            DefeatGuard();
            Player.TryTakeDamage(new DamageInfo(12));
            DefeatGuard();
            Assert.That(Player.Hp, Is.EqualTo(88));
            Assert.That(Player.GourdCharges, Is.EqualTo(5));
            Assert.That(Player.Drunk, Is.EqualTo(28));
            Assert.That(Player.StateFrame, Is.EqualTo(1));
            Assert.That(_chapter.Boss.StateFrame, Is.Zero);
            _chapter.SetPositions(_chapter.StoolDrop, _chapter.BossPosition);
            Steps(14);
            Player.Press(PlayerCommand.Interact);
            Steps(1);
            Assert.That(_chapter.HasDroppedStool, Is.False);
            Assert.That(Player.WeaponKind, Is.EqualTo(PropKind.Stool));
            Assert.That(Player.SmashesRemaining, Is.EqualTo(3));
            Steps(300);
            Assert.That(_chapter.Boss.WetZoneCount, Is.Zero);
        }

        [Test]
        public void GuardDefeatEndsRunWithoutChapterRewardsOrLeakedBindings()
        {
            var oldOpening = Opening;
            Opening.TryDrinkBowl();
            Opening.StartWarmup();
            for (int i = 0; i < 1200 && !_chapter.IsComplete; i++)
                _chapter.TickFrame();
            Assert.That(_chapter.Outcome, Is.EqualTo(EncounterOutcome.Defeat));
            Assert.That(_chapter.Rating.Title, Is.EqualTo("醉卧沙场"));
            Assert.That(_save.Moves.UnlockedIds, Is.Empty);
            Assert.That(_chapter.TickFrame(), Is.False);
            _chapter.Reset();
            Assert.That(Opening.Bowls, Is.Zero);
            Assert.That(oldOpening.TryDrinkBowl(), Is.False);
            oldOpening.Guard.TryTakeDamage(new DamageInfo(0, 26, kind: HitKind.Parry));
            Assert.That(_chapter.Rating.Parries, Is.Zero);
            Assert.That(Player.Hp, Is.EqualTo(100));
            Assert.That(_chapter.Rating.ElapsedFrames, Is.Zero);
        }

        [TestCase(0, 4, 35)]
        [TestCase(1, 5, 40)]
        [TestCase(2, 6, 45)]
        public void SavedGourdActuallyChangesChargesAndSip(int level, int charges, int heal)
        {
            for (int i = 0; i < level; i++)
                _save.Gourd.TryUpgrade();
            _chapter = new KuaihuolinEncounter(PlayerSaveData.FromJson(_save.ToJson()));
            Opening.StartWarmup();
            Player.TryTakeDamage(new DamageInfo(60));
            Steps(14);
            Player.Press(PlayerCommand.Drink);
            Steps(16);
            Assert.That(Player.GourdCharges, Is.EqualTo(charges));
            Steps(1);
            Assert.That(Player.GourdCharges, Is.EqualTo(charges - 1));
            Assert.That(Player.Hp, Is.EqualTo(40 + heal));
        }

        [TestCase(WeaponStyle.Staff, 16.2f, 12f)]
        [TestCase(WeaponStyle.Blade, 19.8f, 8f)]
        public void StyleIsLockedDuringAttackAndMasteryCountsOnlyConfirmedSwings(
            WeaponStyle weapon, float damage, float posture)
        {
            Assert.That(Opening.SelectWeapon(weapon), Is.True);
            Opening.StartWarmup();
            Steps(58);
            Assert.That(Player.TrySwitchWeapon(), Is.True);
            Player.Press(PlayerCommand.Light);
            Steps(8);
            Assert.That(Player.CurrentHit.damage, Is.EqualTo(damage).Within(0.001f));
            Assert.That(Player.CurrentHit.postureDamage, Is.EqualTo(posture).Within(0.001f));
            Assert.That(Player.Loadout.Cooldown, Is.EqualTo(4));
            Steps(3);
            Assert.That(Player.Loadout.Cooldown, Is.EqualTo(4));
            Steps(4);
            Assert.That(Player.TrySwitchWeapon(), Is.False);
            Assert.That(_save.Mastery.Points(weapon), Is.EqualTo(1));
            Assert.That(_save.Mastery.Points(WeaponStyle.Unarmed), Is.Zero);
        }

        [Test]
        public void TwoSlotsLockForTwelveStepsAndStaffBreakFallsBackOnce()
        {
            var kit = new WeaponLoadout();
            Assert.That(kit.TrySwitch(), Is.True);
            for (int i = 0; i < 11; i++)
                kit.TickFrame();
            Assert.That(kit.TrySwitch(), Is.False);
            kit.TickFrame();
            Assert.That(kit.TrySwitch(), Is.True);
            Assert.That(kit.Current, Is.EqualTo(WeaponStyle.Unarmed));
            Assert.That(kit.TryBreakStaff(), Is.False);
            int broken = 0;
            Player.Loadout.StaffBroke += () => broken++;
            Assert.That(Player.TrySwitchWeapon(), Is.True);
            Assert.That(Player.Loadout.TryBreakStaff(), Is.True);
            Assert.That(Player.Loadout.TryBreakStaff(), Is.False);
            Assert.That(Player.Loadout.Current, Is.EqualTo(WeaponStyle.Unarmed));
            Assert.That(Player.Loadout.TrySwitch(), Is.False);
            Assert.That(broken, Is.EqualTo(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WeaponLoadout(WeaponStyle.Unarmed));
            Assert.That(Player.TryEquipWeapon(), Is.True);
            Assert.That(Player.TrySwitchWeapon(), Is.False);
        }

        [TestCase(0, 0, "过关行者", 20)]
        [TestCase(2, 1, "过关行者", 44)]
        [TestCase(3, 1, "饮酒豪侠", 50)]
        [TestCase(6, 2, "打虎英雄", 80)]
        [TestCase(30, 2, "打虎英雄", 100)]
        public void RatingFreezesAtVictoryAndCapsAtOneHundred(int parries, int counters, string title, int cheers)
        {
            var rating = new CombatRating();
            for (int i = 0; i < parries; i++) rating.Record(CombatCueType.Parry);
            for (int i = 0; i < counters; i++) rating.Record(CombatCueType.FeintCounter);
            rating.Record(CombatCueType.Victory);
            rating.Record(CombatCueType.Defeat);
            rating.Record(CombatCueType.VatBroken);
            Assert.That(rating.Title, Is.EqualTo(title));
            Assert.That(rating.Cheers, Is.EqualTo(cheers));
            Assert.That(rating.BrokenVats, Is.Zero);
        }

        [Test]
        public void RatingConsumesLiveEnvironmentCuesOnceAndIncludesOpeningTime()
        {
            Steps(1800);
            Assert.That(_chapter.Rating.Cheers, Is.EqualTo(19));
            Opening.StartWarmup();
            DefeatGuard();
            DefeatGuard();
            Assert.That(_chapter.TryBreakVat(0), Is.True);
            Assert.That(_chapter.TryBreakVat(0), Is.False);
            _chapter.Boss.TryTakeDamage(new DamageInfo(400));
            Steps(60);
            _chapter.SetPositions(default, KuaihuolinLayout.Pillar(0));
            Assert.That(_chapter.Boss.TryStartAttack(BossMove.Charge), Is.True);
            for (int i = 0; i < 40 && _chapter.Rating.PillarStuns == 0; ++i)
                Steps(1);
            Assert.That(_chapter.Rating.PillarStuns, Is.EqualTo(1));
            Assert.That(_chapter.Rating.BrokenVats, Is.EqualTo(1));
            Assert.That(_chapter.Rating.Cheers, Is.EqualTo(41));
            Assert.That(_chapter.Rating.ElapsedSeconds, Is.EqualTo(_chapter.Frame / 60f));
        }
    }
}

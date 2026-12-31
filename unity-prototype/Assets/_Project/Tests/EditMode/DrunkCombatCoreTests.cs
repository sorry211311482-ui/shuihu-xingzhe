using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Xingzhe.Combat;
using Xingzhe.Player;

namespace Xingzhe.Tests.EditMode
{
    public sealed class DrunkCombatCoreTests
    {
        private const float FrameSeconds = 1f / 60f;
        private const float Tolerance = 0.0001f;

        [System.Serializable]
        private sealed class AttackList
        {
            public AttackRow[] attacks = null;
        }

        [System.Serializable]
        private sealed class AttackRow
        {
            public string id = null;
            public float drunkDelta = 0f;
        }

        [TestCase(0f, DrunkTier.Sober)]
        [TestCase(24f, DrunkTier.Sober)]
        [TestCase(24.999f, DrunkTier.Sober)]
        [TestCase(25f, DrunkTier.Tipsy)]
        [TestCase(59f, DrunkTier.Tipsy)]
        [TestCase(60f, DrunkTier.Exhilarated)]
        [TestCase(84f, DrunkTier.Exhilarated)]
        [TestCase(85f, DrunkTier.Wasted)]
        [TestCase(99f, DrunkTier.Wasted)]
        [TestCase(100f, DrunkTier.Wasted)]
        public void DrunkTierUsesInclusiveLowerThresholds(float amount, DrunkTier expectedTier)
        {
            var drunk = new DrunkSystem();
            drunk.AddDrunk(amount);

            Assert.That(drunk.CurrentTier, Is.EqualTo(expectedTier));
            Assert.That(drunk.IsHiccupActive, Is.EqualTo(amount == 100f));
        }

        [Test]
        public void TierChangeEventFiresOnlyWhenCrossingABoundary()
        {
            var drunk = new DrunkSystem();
            var changes = new List<DrunkTier>();
            drunk.OnTierChanged += changes.Add;

            drunk.AddDrunk(25f);
            drunk.AddDrunk(1f);
            drunk.ConsumeDrunk(2f);

            Assert.That(changes, Is.EqualTo(new[] { DrunkTier.Tipsy, DrunkTier.Sober }));
        }

        [TestCase(0f, 1f, 1f, 11, 10)]
        [TestCase(25f, 1.15f, 1.20f, 13, 12)]
        [TestCase(60f, 1.30f, 1.35f, 13, 12)]
        [TestCase(85f, 1.45f, 1.35f, 13, 12)]
        public void DrunkTierProvidesDamagePostureAndWindowModifiers(
            float amount, float damage, float posture, int dodgeFrames, int counterFrames)
        {
            var drunk = new DrunkSystem();
            drunk.AddDrunk(amount);

            DrunkModifiers modifiers = drunk.Modifiers;
            Assert.That(modifiers.DamageMultiplier, Is.EqualTo(damage).Within(Tolerance));
            Assert.That(modifiers.PostureDamageMultiplier, Is.EqualTo(posture).Within(Tolerance));
            Assert.That(modifiers.DodgeInvulnerabilityFrames, Is.EqualTo(dodgeFrames));
            Assert.That(modifiers.FeintCounterWindowFrames, Is.EqualTo(counterFrames));
            Assert.That(modifiers.DodgeInvulnerabilityMultiplier, Is.EqualTo(dodgeFrames / 11f).Within(Tolerance));
            Assert.That(modifiers.FeintCounterWindowMultiplier, Is.EqualTo(counterFrames / 10f).Within(Tolerance));
        }

        [Test]
        public void ConsumingTwentyDrunkClampsAtZero()
        {
            var drunk = new DrunkSystem();
            drunk.AddDrunk(12f);
            drunk.ConsumeDrunk(20f);
            drunk.ConsumeDrunk(20f);

            Assert.That(drunk.CurrentDrunk, Is.Zero);
            Assert.That(drunk.CurrentTier, Is.EqualTo(DrunkTier.Sober));
        }

        [TestCase("wusong_feint_counter")]
        [TestCase("wusong_yuanyangjiao")]
        public void WusongAttackTemplateSpendsTwentyDrunkAndClampsAtZero(string attackId)
        {
            string path = Path.Combine(Application.dataPath, "_Project/Data/Attacks/wusong-attacks.json");
            // Wrap the template's top-level array for JsonUtility.
            string json = "{\"attacks\":" + File.ReadAllText(path) + "}";
            AttackList template = JsonUtility.FromJson<AttackList>(json);
            AttackRow[] matches = System.Array.FindAll(template.attacks, row => row.id == attackId);
            Assert.That(matches, Has.Length.EqualTo(1), attackId);
            float delta = matches[0].drunkDelta;
            Assert.That(delta, Is.EqualTo(-20f), attackId);

            var drunk = new DrunkSystem();
            drunk.AddDrunk(35f);
            drunk.ConsumeDrunk(-delta);
            Assert.That(drunk.CurrentDrunk, Is.EqualTo(15f));
            drunk.ConsumeDrunk(-delta);
            Assert.That(drunk.CurrentDrunk, Is.Zero);
        }

        [TestCase(84f, 40f, 0f)]
        [TestCase(85f, 28f, 12f)]
        public void OnlyWastedDefersThirtyPercent(float amount, float immediate, float deferred)
        {
            var drunk = new DrunkSystem();
            drunk.AddDrunk(amount);

            Assert.That(drunk.ApplyIncomingDamage(40f), Is.EqualTo(immediate).Within(Tolerance));
            Assert.That(drunk.PendingBleed, Is.EqualTo(deferred).Within(Tolerance));
        }

        [Test]
        public void AlternatingTickOverloadsSettleOnlyTheBleedDueInEachStep()
        {
            var drunk = new DrunkSystem();
            drunk.AddDrunk(100f);
            drunk.ApplyIncomingDamage(40f);

            Assert.That(drunk.Tick(0f), Is.Zero);
            Assert.That(drunk.Tick(0.5f), Is.EqualTo(1.5f).Within(Tolerance));
            Assert.That(drunk.HiccupFramesRemaining, Is.EqualTo(18));
            Assert.That(drunk.PendingBleed, Is.EqualTo(10.5f).Within(Tolerance));
            Assert.That(drunk.Tick(0.5f, 10f), Is.EqualTo(8.5f).Within(Tolerance));
            Assert.That(drunk.CurrentDrunk, Is.EqualTo(85f));
            Assert.That(drunk.PendingBleed, Is.EqualTo(9f).Within(Tolerance));
            Assert.That(drunk.Tick(4f), Is.EqualTo(9f).Within(Tolerance));
            Assert.That(drunk.PendingBleed, Is.Zero);
            Assert.That(drunk.Tick(1f), Is.Zero);
            Assert.That(drunk.Tick(1f, 10f), Is.EqualTo(10f));
        }

        [Test]
        public void InvalidTickArgumentsLeaveBothTimersUntouched()
        {
            var drunk = new DrunkSystem();
            drunk.AddDrunk(100f);
            drunk.ApplyIncomingDamage(40f);

            Assert.Throws<System.ArgumentOutOfRangeException>(() => drunk.Tick(-1f));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => drunk.Tick(1f, float.NaN));
            Assert.That(drunk.HiccupFramesRemaining, Is.EqualTo(48));
            Assert.That(drunk.PendingBleed, Is.EqualTo(12f).Within(Tolerance));
        }

        [Test]
        public void OverlappingBleedsKeepIndependentFourSecondSchedules()
        {
            var drunk = new DrunkSystem();
            drunk.AddDrunk(85f);

            float hp = 100f - drunk.ApplyIncomingDamage(40f);
            hp = drunk.Tick(1f, hp);
            Assert.That(hp, Is.EqualTo(69f).Within(Tolerance));
            Assert.That(drunk.PendingBleed, Is.EqualTo(9f).Within(Tolerance));

            hp -= drunk.ApplyIncomingDamage(20f);
            drunk.ConsumeDrunk(20f);
            hp = drunk.Tick(3f, hp);
            Assert.That(hp, Is.EqualTo(41.5f).Within(Tolerance));
            Assert.That(drunk.PendingBleed, Is.EqualTo(1.5f).Within(Tolerance));

            hp = drunk.Tick(1f, hp);
            Assert.That(hp, Is.EqualTo(40f).Within(Tolerance));
            Assert.That(drunk.PendingBleed, Is.Zero);
        }

        [Test]
        public void BleedFinishesOnTheTwoHundredFortiethCombatFrame()
        {
            var drunk = new DrunkSystem();
            drunk.AddDrunk(85f);
            float hp = 170f - drunk.ApplyIncomingDamage(100f);

            for (int frame = 0; frame < 239; frame++)
                hp = drunk.Tick(FrameSeconds, hp);

            Assert.That(drunk.PendingBleed, Is.EqualTo(0.125f).Within(Tolerance));
            hp = drunk.Tick(FrameSeconds, hp);
            Assert.That(hp, Is.EqualTo(70f).Within(Tolerance));
            Assert.That(drunk.PendingBleed, Is.Zero);
        }

        [Test]
        public void DelayedBleedLeavesOneHpAndExpiresEvenAtTheFloor()
        {
            var drunk = new DrunkSystem();
            drunk.AddDrunk(85f);

            float hp = 80f - drunk.ApplyIncomingDamage(100f);
            hp = drunk.Tick(2f, hp);
            Assert.That(hp, Is.EqualTo(1f));
            Assert.That(drunk.PendingBleed, Is.EqualTo(15f).Within(Tolerance));

            hp = drunk.Tick(2f, hp);
            Assert.That(hp, Is.EqualTo(1f));
            Assert.That(drunk.PendingBleed, Is.Zero);
        }

        [TestCase(0f)]
        [TestCase(0.5f)]
        public void DelayedBleedDoesNotRaiseHpBelowOne(float hp)
        {
            var drunk = new DrunkSystem();
            drunk.AddDrunk(85f);
            drunk.ApplyIncomingDamage(40f);

            Assert.That(drunk.Tick(4f, hp), Is.EqualTo(hp));
            Assert.That(drunk.PendingBleed, Is.Zero);
        }

        [Test]
        public void HiccupLastsFortyEightFramesThenReturnsToEightyFive()
        {
            var drunk = new DrunkSystem();
            int triggers = 0;
            drunk.OnHiccupTriggered += () => triggers++;

            drunk.AddDrunk(99f);
            Assert.That(triggers, Is.Zero);

            drunk.AddDrunk(10f);
            Assert.That(drunk.CurrentDrunk, Is.EqualTo(100f));
            Assert.That(drunk.HiccupFramesRemaining, Is.EqualTo(48));
            Assert.That(triggers, Is.EqualTo(1));

            for (int frame = 0; frame < 47; frame++)
                drunk.Tick(FrameSeconds, 100f);

            drunk.AddDrunk(28f);
            Assert.That(triggers, Is.EqualTo(1));
            Assert.That(drunk.IsHiccupActive, Is.True);
            Assert.That(drunk.HiccupFramesRemaining, Is.EqualTo(1));
            Assert.That(drunk.CurrentDrunk, Is.EqualTo(100f));

            drunk.Tick(FrameSeconds, 100f);
            Assert.That(drunk.IsHiccupActive, Is.False);
            Assert.That(drunk.HiccupFramesRemaining, Is.Zero);
            Assert.That(drunk.CurrentDrunk, Is.EqualTo(85f));
            Assert.That(drunk.CurrentTier, Is.EqualTo(DrunkTier.Wasted));

            drunk.AddDrunk(15f);
            Assert.That(triggers, Is.EqualTo(2));
        }

        [Test]
        public void ActiveHiccupLocksSpendingUntilFrameFortyEightThenReturnsToEightyFive()
        {
            var drunk = new DrunkSystem();
            drunk.AddDrunk(100f, canStartHiccup: false);
            Assert.That(drunk.TryStartHiccup(), Is.True);
            drunk.ConsumeDrunk(20f);
            Assert.That(drunk.CurrentDrunk, Is.EqualTo(100f));

            for (int frame = 0; frame < 47; frame++)
                drunk.Tick(FrameSeconds, 100f);

            drunk.ConsumeDrunk(20f);
            Assert.That(drunk.HiccupFramesRemaining, Is.EqualTo(1));
            Assert.That(drunk.CurrentDrunk, Is.EqualTo(100f));
            drunk.Tick(FrameSeconds, 100f);
            Assert.That(drunk.IsHiccupActive, Is.False);
            Assert.That(drunk.CurrentDrunk, Is.EqualTo(85f));

            drunk.ConsumeDrunk(20f);
            Assert.That(drunk.CurrentDrunk, Is.EqualTo(65f));
        }

        [Test]
        public void PendingHiccupWaitsUntilThePlayerStateAllowsIt()
        {
            var drunk = new DrunkSystem();
            drunk.AddDrunk(100f, canStartHiccup: false);
            drunk.Tick(1f, 100f);

            Assert.That(drunk.IsHiccupPending, Is.True);
            Assert.That(drunk.IsHiccupActive, Is.False);
            Assert.That(drunk.TryStartHiccup(), Is.True);
            Assert.That(drunk.HiccupFramesRemaining, Is.EqualTo(48));
            Assert.That(drunk.TryStartHiccup(), Is.False);
        }

        [Test]
        public void SpendingBelowFullDrunkCancelsAPendingHiccup()
        {
            var drunk = new DrunkSystem();
            drunk.AddDrunk(100f, canStartHiccup: false);
            drunk.ConsumeDrunk(20f);

            Assert.That(drunk.CurrentDrunk, Is.EqualTo(80f));
            Assert.That(drunk.IsHiccupPending, Is.False);
            Assert.That(drunk.TryStartHiccup(), Is.False);
        }

        [TestCase(59f, 35f)]
        [TestCase(60f, 43.75f)]
        [TestCase(84f, 43.75f)]
        [TestCase(85f, 35f)]
        public void CourageGainGetsTwentyFivePercentBonusOnlyWhileExhilarated(float amount, float expected)
        {
            var drunk = new DrunkSystem();
            var courage = new CourageSystem(drunk);
            drunk.AddDrunk(amount);

            courage.Add(35f);

            Assert.That(courage.Current, Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void CourageCapsAtThreeSlotsAndSpendingUsesFaceValue()
        {
            var drunk = new DrunkSystem();
            var courage = new CourageSystem(drunk);
            courage.Add(99f);
            Assert.That(courage.FilledSlots, Is.Zero);
            Assert.That(courage.TrySpend(100f), Is.False);
            Assert.That(courage.Current, Is.EqualTo(99f));

            courage.Add(1f);
            Assert.That(courage.FilledSlots, Is.EqualTo(1));
            courage.Add(100f);
            Assert.That(courage.FilledSlots, Is.EqualTo(2));
            drunk.AddDrunk(60f);
            Assert.That(courage.TrySpend(200f), Is.True);
            Assert.That(courage.Current, Is.Zero);

            courage.Add(500f);
            Assert.That(courage.FilledSlots, Is.EqualTo(3));
            Assert.That(courage.Current, Is.EqualTo(300f));
        }

        [Test]
        public void PostureDecaysToZeroAndLatchesAtMaxUntilReset()
        {
            var posture = new PostureSystem(max: 120f, decayPerSecond: 20f);
            int breaks = 0;
            posture.OnPostureBroken += () => breaks++;

            posture.AddPosture(10f);
            posture.TickDecay(0.25f);
            Assert.That(posture.Current, Is.EqualTo(5f).Within(Tolerance));
            posture.TickDecay(1f);
            Assert.That(posture.Current, Is.Zero);

            posture.AddPosture(120f);
            posture.AddPosture(10f);
            posture.TickDecay(1f);
            Assert.That(posture.Current, Is.EqualTo(120f));
            Assert.That(posture.IsBroken, Is.True);
            Assert.That(breaks, Is.EqualTo(1));

            posture.ResetAfterBreak();
            Assert.That(posture.Current, Is.Zero);
            Assert.That(posture.IsBroken, Is.False);
            posture.AddPosture(200f);
            Assert.That(posture.Current, Is.EqualTo(120f));
            Assert.That(breaks, Is.EqualTo(2));
        }

        [TestCase(8, true)]
        [TestCase(9, true)]
        [TestCase(10, false)]
        public void InputBufferKeepsCommandsThroughFrameNine(int frames, bool shouldConsume)
        {
            var buffer = new InputBuffer();
            buffer.Push(PlayerCommand.Light);
            for (int frame = 0; frame < frames; frame++)
                buffer.Tick(FrameSeconds);

            Assert.That(buffer.TryConsume(_ => true, out PlayerCommand command), Is.EqualTo(shouldConsume));
            Assert.That(command, Is.EqualTo(shouldConsume ? PlayerCommand.Light : PlayerCommand.None));
        }

        [TestCase(0.15f, true)]
        [TestCase(0.150001f, false)]
        public void InputBufferAlsoSupportsElapsedSeconds(float seconds, bool shouldConsume)
        {
            var buffer = new InputBuffer();
            buffer.Push(PlayerCommand.Light);
            buffer.Tick(seconds);

            Assert.That(buffer.TryConsume(_ => true, out _), Is.EqualTo(shouldConsume));
        }

        [Test]
        public void ExpiredCommandsCannotWinOverMoreRecentInputs()
        {
            var buffer = new InputBuffer();
            buffer.Push(PlayerCommand.Finisher);
            buffer.Tick(0.100f);
            buffer.Push(PlayerCommand.Light);
            buffer.Tick(0.051f);

            Assert.That(buffer.TryConsume(_ => true, out PlayerCommand command), Is.True);
            Assert.That(command, Is.EqualTo(PlayerCommand.Light));
        }

        [TestCase(PlayerCommand.Finisher, PlayerCommand.Guard)]
        [TestCase(PlayerCommand.Guard, PlayerCommand.Dodge)]
        [TestCase(PlayerCommand.Dodge, PlayerCommand.Heavy)]
        [TestCase(PlayerCommand.Heavy, PlayerCommand.Drink)]
        [TestCase(PlayerCommand.Drink, PlayerCommand.FeintDrunk)]
        [TestCase(PlayerCommand.Light, PlayerCommand.Heavy)]
        public void InputBufferConsumesByPriorityAndUsesFifoForTies(PlayerCommand first, PlayerCommand second)
        {
            var buffer = new InputBuffer();
            buffer.Push(first);
            buffer.Push(second);

            Assert.That(buffer.TryConsume(_ => true, out PlayerCommand command), Is.True);
            Assert.That(command, Is.EqualTo(first));
            Assert.That(buffer.TryConsume(_ => true, out _), Is.False);
        }

        [Test]
        public void InputBufferPreservesInputsUntilOneIsEligibleThenClearsTheQueue()
        {
            var buffer = new InputBuffer();
            buffer.Push(PlayerCommand.Dodge);
            buffer.Push(PlayerCommand.Finisher);
            buffer.Push(PlayerCommand.Guard);

            Assert.That(buffer.TryConsume(_ => false, out PlayerCommand rejected), Is.False);
            Assert.That(rejected, Is.EqualTo(PlayerCommand.None));
            Assert.That(buffer.TryConsume(input => input != PlayerCommand.Finisher, out PlayerCommand accepted), Is.True);
            Assert.That(accepted, Is.EqualTo(PlayerCommand.Guard));
            Assert.That(buffer.TryConsume(_ => true, out _), Is.False);
        }

        [Test]
        public void AttackDataReadsSignedDeltasAndLowPoiseThresholdFromJson()
        {
            var attack = ScriptableObject.CreateInstance<AttackDataSO>();
            try
            {
                const string json = "{\"startupFrames\":12,\"courageDelta\":-200,\"drunkDelta\":-20,"
                    + "\"hasLowPoise\":true,\"lowPoiseMinTier\":1}";
                JsonUtility.FromJsonOverwrite(json, attack);

                Assert.That(attack.startupFrames, Is.EqualTo(12));
                Assert.That(attack.courageDelta, Is.EqualTo(-200f));
                Assert.That(attack.drunkDelta, Is.EqualTo(-20f));
                Assert.That(attack.HasLowPoiseAt(DrunkTier.Sober), Is.False);
                Assert.That(attack.HasLowPoiseAt(DrunkTier.Tipsy), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(attack);
            }
        }
    }
}

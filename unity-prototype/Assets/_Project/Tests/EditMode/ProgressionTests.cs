using System;
using System.Linq;
using NUnit.Framework;
using Xingzhe.Progression;
using Xingzhe.Weapons;

namespace Xingzhe.Tests.EditMode
{
    public sealed class ProgressionTests
    {
        [Test]
        public void FirstClearsUnlockOneMoveEachEvenWhenStartingAtChapterThree()
        {
            var save = new PlayerSaveData();
            Assert.That(save.Gourd.Capacity, Is.EqualTo(4));
            Assert.That(save.Gourd.HealPerSip, Is.EqualTo(35));
            Assert.That(save.Moves.UnlockedIds, Is.Empty);

            Assert.That(save.CompleteChapter(3), Is.True);
            Assert.That(save.Moves.UnlockedIds.Single(), Is.EqualTo("wusong_drunken_sidestep"));
            Assert.That(save.Moves.IsUnlocked("wusong_drunken_sidestep"), Is.True);
            Assert.That(save.Moves.IsUnlocked("wusong_shackle_fury"), Is.False);
            Assert.That(save.CompleteChapter(3), Is.False);
            Assert.That(save.Gourd.Capacity, Is.EqualTo(5));
            Assert.That(save.Gourd.HealPerSip, Is.EqualTo(40));

            foreach (int chapter in new[] { 4, 2, 1, 5 })
                Assert.That(save.CompleteChapter(chapter), Is.True);
            Assert.That(save.Moves.UnlockedIds.Distinct().Count(), Is.EqualTo(5));
            Assert.That(save.Gourd.Capacity, Is.EqualTo(6));
            Assert.That(save.Gourd.HealPerSip, Is.EqualTo(45));
            Assert.That(save.Gourd.TryUpgrade(), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => save.CompleteChapter(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => save.CompleteChapter(6));
        }

        [Test]
        public void MasteryIsLinearIndependentAndCapped()
        {
            var mastery = new WeaponMastery();
            for (int i = 0; i < 9; i++)
                mastery.Gain(WeaponStyle.Staff);
            Assert.That(mastery.Level(WeaponStyle.Staff), Is.Zero);
            mastery.Gain(WeaponStyle.Staff);
            Assert.That(mastery.Level(WeaponStyle.Staff), Is.EqualTo(1));
            for (int i = 0; i < 150; i++)
                mastery.Gain(WeaponStyle.Blade);
            Assert.That(mastery.Points(WeaponStyle.Blade), Is.EqualTo(100));
            Assert.That(mastery.Level(WeaponStyle.Blade), Is.EqualTo(10));
            Assert.That(mastery.Points(WeaponStyle.Unarmed), Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(() => mastery.Gain((WeaponStyle)99));
        }

        [Test]
        public void SaveRoundTripPreservesCellarRewardSublevelProgressAndFirstClearMask()
        {
            var save = new PlayerSaveData();
            save.Gourd.TryUpgrade();
            save.CompleteChapter(3);
            save.Mastery.Gain(WeaponStyle.Unarmed);
            save.Mastery.Gain(WeaponStyle.Staff);
            save.Mastery.Gain(WeaponStyle.Staff);
            for (int i = 0; i < 15; i++)
                save.Mastery.Gain(WeaponStyle.Blade);

            var restored = PlayerSaveData.FromJson(save.ToJson());
            Assert.That(restored.CompleteChapter(3), Is.False);
            Assert.That(restored.Gourd.Capacity, Is.EqualTo(6));
            Assert.That(restored.Moves.UnlockedIds, Is.EqualTo(save.Moves.UnlockedIds));
            Assert.That(restored.Mastery.Points(WeaponStyle.Unarmed), Is.EqualTo(1));
            Assert.That(restored.Mastery.Points(WeaponStyle.Staff), Is.EqualTo(2));
            Assert.That(restored.Mastery.Points(WeaponStyle.Blade), Is.EqualTo(15));
            Assert.That(restored.ToJson(), Is.EqualTo(save.ToJson()));
            Assert.That(restored.CompleteChapter(2), Is.True);
            Assert.That(save.Moves.UnlockedIds.Count(), Is.EqualTo(1));
        }

        [Test]
        public void V1AcceptsReorderedFieldsAndJsonWhitespace()
        {
            const string text = @" {
                ""blade"":1, ""gourd"":1, ""staff"":3,
                ""unarmed"":4, ""chapters"" : 4, ""version"":1
            } ";
            var save = PlayerSaveData.FromJson(text);
            Assert.That(save.Moves.UnlockedIds.Single(), Is.EqualTo("wusong_drunken_sidestep"));
            Assert.That(save.Mastery.Points(WeaponStyle.Staff), Is.EqualTo(3));
            Assert.That(save.Gourd.Capacity, Is.EqualTo(5));
        }

        [Test]
        public void CorruptionNeverPartiallyAppliesRewardsOrMastery()
        {
            var save = new PlayerSaveData();
            save.CompleteChapter(3);
            save.Mastery.Gain(WeaponStyle.Staff);
            string json = save.ToJson();
            string defaults = new PlayerSaveData().ToJson();
            foreach (string invalid in new[]
            {
                null, "", "{}", "[]", "null", json.Substring(0, json.Length - 1),
                json + "garbage", json + json, json.Replace("}", ",}"),
                json.Replace(@"""version"":1", @"""version"":2"),
                json.Replace(@"""version"":1", @"""version"":""1"""),
                json.Replace(@"""blade"":0", @"""staff"":1"),
                json.Replace(@"""blade"":0", @"""extra"":0"),
                json.Replace(@"""staff"":1,", ""),
                json.Replace(@"""chapters"":4", @"""chapters"":32"),
                json.Replace(@"""gourd"":1", @"""gourd"":0"),
                json.Replace(@"""gourd"":1", @"""gourd"":3"),
                json.Replace(@"""staff"":1", @"""staff"":-1"),
                json.Replace(@"""staff"":1", @"""staff"":01"),
                json.Replace(@"""staff"":1", @"""staff"":1.0"),
                json.Replace(@"""staff"":1", @"""staff"":101"),
                json.Replace(@"""staff"":1", @"""staff"":999999999999999")
            })
                Assert.That(PlayerSaveData.FromJson(invalid).ToJson(), Is.EqualTo(defaults), invalid);
        }
    }
}

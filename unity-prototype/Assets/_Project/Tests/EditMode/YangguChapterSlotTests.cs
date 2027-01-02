using System;
using System.IO;
using NUnit.Framework;
using Xingzhe.Progression;

public sealed class YangguChapterSlotTests
{
    string folder;
    string SaveFile => Path.Combine(folder, "mainline-v1.json");

    [SetUp]
    public void SetUp()
    {
        folder = Path.Combine(Path.GetTempPath(), "xingzhe-slot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(folder, true);

    [TestCase("1|4155", false, false)]
    [TestCase("2|4155|1|0|0", false, false)]
    [TestCase("2|28923|2|3|1|18", true, true)]
    [TestCase("2|4155|2|0|1|0", true, false)]
    public void ImportsLegacyWithoutChangingItsBytes(string legacy, bool finished, bool delivered)
    {
        var raw = legacy + "\n";
        var legacyFile = Path.Combine(folder, "legacy-yanggu.txt");
        File.WriteAllText(legacyFile, raw);
        var chapters = new PlayerSaveData();
        chapters.CompleteChapter(2);
        var legacyChapters = Path.Combine(folder, "legacy-kuaihuolin.json");
        File.WriteAllText(legacyChapters, chapters.ToJson());

        string migrated;
        using (var slot = new YangguMainlineSlot(folder))
        {
            var journey = slot.Open();
            Assert.That(journey.Finished, Is.EqualTo(finished));
            Assert.That(journey.Delivered, Is.EqualTo(delivered));
            Assert.That(journey.Chapters.Moves.IsUnlocked("wusong_blade_reversal"));
            Assert.That(slot.Handoff, Is.EqualTo(CaseHandoff.None));
            migrated = journey.Save();
        }

        Assert.That(File.ReadAllText(legacyFile), Is.EqualTo(raw));
        Assert.That(File.ReadAllText(legacyChapters), Is.EqualTo(chapters.ToJson()));
        File.WriteAllText(legacyFile, "1|1");
        using var reopened = new YangguMainlineSlot(folder);
        Assert.That(reopened.Open().Save(), Is.EqualTo(migrated), "An imported slot is authoritative on later loads");
    }

    [Test]
    public void HandoffRequiresExitAndDoesNotGoBackwards()
    {
        using var slot = new YangguMainlineSlot(folder);
        slot.Open();
        var journey = YangguJourney.Load("2|28923|2|3|0|18");
        Assert.That(journey.Posts, Is.EqualTo(Highway.Count));
        Assert.Throws<InvalidDataException>(() => slot.Write(journey, CaseHandoff.Pending));
        Assert.That(journey.Finish());
        slot.Write(journey, CaseHandoff.Pending);
        var pending = File.ReadAllText(SaveFile);
        Assert.Throws<InvalidDataException>(() => slot.Write(journey, CaseHandoff.None));
        Assert.Throws<InvalidDataException>(() => slot.Write(journey, CaseHandoff.Opened));
        Assert.That(File.ReadAllText(SaveFile), Is.EqualTo(pending));
    }

    [Test]
    public void PracticeKeepsLoadoutAndReceivesNoMilestoneRewards()
    {
        const string finished = "2|28923|2|3|1|18";
        var official = YangguJourney.Load(finished);
        var practice = official.CreateHighwayPractice();
        Assert.That(practice.Staff && practice.Saber && practice.Braced && practice.Delivered);
        Assert.That(practice.Rank(2), Is.EqualTo(2));
        Assert.That(practice.Xp, Is.EqualTo(300));
        Assert.That(practice.Posts, Is.Zero);
        for (int i = 0; i < Highway.Count; i++)
        {
            Assert.That(practice.Secure(i));
            Assert.That(practice.Xp, Is.EqualTo(300));
            Assert.That(practice.Collect(i), Is.False);
            Assert.That(practice.Improve(i), Is.False);
        }
        Assert.That(practice.Finish());
        Assert.That(practice.Wear(1), Is.False);
        Assert.That(official.Save(), Is.EqualTo(finished));
    }

    [Test]
    public void MalformedMainlineIsKeptAndASecondWriterCannotOpenTheSlot()
    {
        using (var slot = new YangguMainlineSlot(folder))
        {
            slot.Open();
            using var competing = new YangguMainlineSlot(folder);
            Assert.Throws<IOException>(() => competing.Open());
        }

        const string corrupt = "{\"version\":99,\"journey\":\"1|4155\"}";
        File.WriteAllText(SaveFile, corrupt);
        using var reader = new YangguMainlineSlot(folder);
        Assert.Throws<InvalidDataException>(() => reader.Open());
        Assert.That(File.ReadAllText(SaveFile), Is.EqualTo(corrupt));
    }
}

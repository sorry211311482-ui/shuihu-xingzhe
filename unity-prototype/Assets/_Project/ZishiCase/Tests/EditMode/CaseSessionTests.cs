using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Xingzhe.ZishiCase.Tests
{
    public sealed class CaseSessionTests
    {
        const string Shoe = "evidence.shoe_yun_location";
        const string Slip = "evidence.funeral_slip";
        const string He = "zone.he_workbench";
        const string Court = "zone.county_desk";
        const string Steps = "zone.county_steps";

        static TestCaseData[] Routes()
        {
            var orders = new[] { "WYH", "WHY", "YWH", "YHW", "HWY", "HYW" };
            return (from cake in new[] { false, true }
                    from order in orders
                    select new TestCaseData(cake, order).SetName($"{(cake ? "Delivered" : "Undelivered")}_{order}")).ToArray();
        }

        [TestCaseSource(nameof(Routes))]
        public void ThreeWitnessesCanBeInterviewedInAnyOrder(bool cake, string order)
        {
            var session = StartInvestigation(cake);
            session.ChangeZone("zone.shoemaker");
            Assert.That(session.Subtitle?.Id, Is.EqualTo(cake ? "line.shoe_hail" : null));
            Assert.That(session.HasEvidence(Shoe), Is.False);
            Assert.That(session.Interact().Accepted, Is.EqualTo(cake));
            Assert.That(session.HasEvidence(Shoe), Is.EqualTo(cake));
            Assert.That(Visit(session, Steps).Accepted, Is.False);

            foreach (var witness in order)
            {
                Assert.That(Visit(session, Court).Accepted, Is.False);
                Interview(session, witness);
            }
            CloseCase(session);
            Assert.That(session.EvidenceCount, Is.EqualTo(cake ? 8 : 7));
        }

        [Test]
        public void TravelAndDoorAreExplicitActions()
        {
            var session = new CaseSession(CaseData.Load(), false);
            Assert.That(session.Objective.id, Is.EqualTo("objective.tokyo"));
            Assert.That(Visit(session, CaseSession.TokyoGate).Accepted, Is.False);
            Assert.That(session.ChangeZone(CaseSession.EnterStreet), Is.False);
            Assert.That(session.Subtitle, Is.Null);
            Assert.That(Visit(session, CaseSession.TokyoDesk).EventId, Is.EqualTo("preview.deliver_warrant"));
            Assert.That(session.Objective.id, Is.EqualTo("objective.return_yanggu"));
            Assert.That(session.Interact().Accepted, Is.False);
            Assert.That(Visit(session, CaseSession.TokyoGate).EventId, Is.EqualTo("preview.return_to_yanggu"));

            Assert.That(Visit(session, "zone.wu_door").Accepted, Is.False);
            Assert.That(session.ChangeZone(CaseSession.EnterStreet), Is.True);
            session.ChangeZone("zone.wu_door");
            Assert.That(session.Subtitle, Is.Null);
            Assert.That(session.Prompt(), Is.EqualTo("敲门"));
            Assert.That(session.Interact().EventId, Is.EqualTo("event.knock"));
            Assert.That(session.HasFlag(CaseSession.Reported), Is.False);
            Assert.That(session.Interact().EventId, Is.EqualTo("event.ask_pan"));
            Assert.That(session.Subtitle?.Id, Is.EqualTo("line.pan_breaks_news"));
        }

        [Test]
        public void CanIgnoreShoemakerEvenAfterDelivery()
        {
            var session = StartInvestigation(true);
            session.ChangeZone("zone.shoemaker");
            Assert.That(session.Subtitle?.Id, Is.EqualTo("line.shoe_hail"));
            session.ChangeZone(null);
            Assert.That(session.Subtitle, Is.Null);
            session.ChangeZone("zone.shoemaker");
            Assert.That(session.Subtitle?.Id, Is.EqualTo("line.shoe_hail"));
            foreach (var witness in "HWY") Interview(session, witness);
            Assert.That(session.HasEvidence(Shoe), Is.False);
            CloseCase(session);
        }

        [Test]
        public void SaveAndResumeDuringAnInterruptedInterview()
        {
            var data = CaseData.Load();
            var session = StartInvestigation(true);
            Interview(session, 'W');
            Interview(session, 'Y');
            Assert.That(Visit(session, He).NewEvidence, Is.EqualTo(1));
            Assert.That(session.PendingSubtitles, Is.EqualTo(3));
            session.AdvanceSubtitles(2.72f);
            Assert.That(session.Subtitle?.Id, Is.EqualTo("line.he_hurry"));
            session.ChangeZone(null);
            Assert.That(session.PendingSubtitles, Is.Zero);
            Assert.That(session.HasEvidence(Slip), Is.False);
            Assert.That(Visit(session, Court).Accepted, Is.False);

            var temp = Path.Combine(Path.GetTempPath(), "zishi-edit-" + Guid.NewGuid().ToString("N"));
            try
            {
                var save = new CaseSave(Path.Combine(temp, "preview.json"));
                session.ChangeZone(He);
                Assert.That(session.Interact(1).EventId, Is.EqualTo("event.ask_he"));
                Assert.That(session.PendingSubtitles, Is.GreaterThan(0));
                save.Write(session, new Vector2(3.75f, 22.2f));
                Assert.That(save.TryRestore(data, out var loaded, out var at, out var notice), Is.True, notice);
                Assert.That(at, Is.EqualTo(new Vector2(3.75f, 22.2f)));
                Assert.That(loaded.Subtitle, Is.Null);
                Assert.That(loaded.CakeDelivered, Is.True);
                Assert.That(Visit(loaded, He).EventId, Is.EqualTo("event.inspect_slip"));
                CloseCase(loaded);
                save.Write(loaded, at);

                Assert.That(save.TryRestore(data, out var completed, out _, out notice), Is.True, notice);
                Assert.That(completed.Objective.id, Is.EqualTo("objective.lion_lead"));
                var before = completed.EvidenceCount;
                foreach (var point in new[] { "zone.wang_tea", He, Steps })
                {
                    var replay = Visit(completed, point);
                    Assert.That(replay.Accepted, Is.True, point);
                    Assert.That(replay.NeedsSave, Is.False, point);
                    Assert.That(replay.NewEvidence + replay.NewRewards, Is.Zero, point);
                }
                Assert.That(completed.EvidenceCount, Is.EqualTo(before));
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        }

        [Test]
        public void ImportedResourceContainsSeparateEvidenceKindsAndUniqueReferences()
        {
            var data = CaseData.Load();
            Assert.That(data.dialogue.Length, Is.EqualTo(30));
            Assert.That(data.events.Length, Is.EqualTo(12));
            var rows = data.facts.Concat(data.flags).Concat(data.gates).Concat(data.zones).Concat(data.speakers)
                .Concat(data.evidence).Concat(data.rewards).Concat(data.dialogue).Concat(data.events).Concat(data.objectives).ToArray();
            Assert.That(rows.Select(row => row.id).Distinct().Count(), Is.EqualTo(90));
            Assert.That(data.evidence.Select(item => item.KindLabel).Distinct(), Is.EquivalentTo(new[] { "所见", "传闻", "物证" }));
            foreach (var item in data.events)
            {
                Assert.That(data.zones.Any(zone => zone.id == item.zone), Is.True, item.zone);
                foreach (var id in item.lines) Assert.That(data.dialogue.Any(line => line.id == id), Is.True, id);
            }
        }

        static CaseSession StartInvestigation(bool cake)
        {
            var session = new CaseSession(CaseData.Load(), cake);
            Assert.That(Visit(session, CaseSession.TokyoDesk).NeedsSave, Is.True);
            Assert.That(Visit(session, CaseSession.TokyoGate).NeedsSave, Is.True);
            Assert.That(session.ChangeZone(CaseSession.EnterStreet), Is.True);
            Assert.That(Visit(session, "zone.wu_door").EventId, Is.EqualTo("event.knock"));
            Assert.That(session.Interact().EventId, Is.EqualTo("event.ask_pan"));
            return session;
        }

        static CaseInteraction Visit(CaseSession session, string zone)
        {
            session.ChangeZone(zone);
            return session.Interact();
        }

        static void Interview(CaseSession session, char name)
        {
            var zone = name == 'W' ? "zone.wang_tea" : name == 'Y' ? "zone.yun_lane" : He;
            Assert.That(Visit(session, zone).NewEvidence, Is.GreaterThan(0));
            if (name == 'H') Assert.That(session.Interact().EventId, Is.EqualTo("event.inspect_slip"));
        }

        static void CloseCase(CaseSession session)
        {
            Assert.That(Visit(session, Court).EventId, Is.EqualTo("event.file_complaint"));
            Assert.That(session.HasFlag(CaseSession.Blocked), Is.True);
            Assert.That(Visit(session, Steps).NewRewards, Is.EqualTo(1));
            Assert.That(session.Objective.id, Is.EqualTo("objective.lion_lead"));
            Assert.That(session.Interact().NeedsSave, Is.False);
            Assert.That(session.Interact().NewRewards, Is.Zero);
        }
    }
}

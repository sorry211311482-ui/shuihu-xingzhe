using System;
using System.Collections.Generic;
using System.Linq;

namespace Xingzhe.ZishiCase
{
    public enum CaseTravel { TokyoDesk, TokyoExit, Yanggu }

    public readonly struct CaseSubtitle
    {
        public readonly string Id;
        public readonly string Speaker;
        public readonly string Text;
        public readonly float Seconds;

        internal CaseSubtitle(string id, string speaker, string text, float seconds)
        {
            Id = id;
            Speaker = speaker;
            Text = text;
            Seconds = seconds;
        }
    }

    public readonly struct CaseInteraction
    {
        public readonly string EventId;
        public readonly bool NeedsSave;
        public readonly int NewEvidence;
        public readonly int NewRewards;
        public bool Accepted => EventId != null;

        internal CaseInteraction(string id, bool save, int newEvidence = 0, int newRewards = 0)
        {
            EventId = id;
            NeedsSave = save;
            NewEvidence = newEvidence;
            NewRewards = newRewards;
        }
    }

    public sealed class CaseSession
    {
        public const string TokyoDesk = "preview.tokyo_desk";
        public const string TokyoGate = "preview.tokyo_gate";
        public const string EnterStreet = "zone.street_entry";
        public const string Knocked = "flag.knocked";
        public const string Reported = "flag.death_reported";
        public const string Blocked = "flag.complaint_blocked";
        public const string Lead = "reward.lion_tower_lead";

        readonly CaseCatalog catalog;
        readonly HashSet<string> flags = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> evidence = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> rewards = new HashSet<string>(StringComparer.Ordinal);
        readonly Queue<CaseSubtitle> subtitles = new Queue<CaseSubtitle>();
        float remaining;

        public CaseTravel Travel { get; private set; }
        public bool CakeDelivered { get; }
        public string Zone { get; private set; }
        public int PendingSubtitles => subtitles.Count;
        public CaseSubtitle? Subtitle => subtitles.Count > 0 ? subtitles.Peek() : (CaseSubtitle?)null;
        public int EvidenceCount => evidence.Count;
        public bool HasFlag(string id) => flags.Contains(id);
        public bool HasEvidence(string id) => evidence.Contains(id);
        public bool HasReward(string id) => rewards.Contains(id);
        public string SpeakerName(string id) => catalog.Names[id];
        public IEnumerable<CaseEvidence> Journal => catalog.Data.evidence.Where(item => evidence.Contains(item.id));
        public CaseObjective Objective => catalog.Data.objectives.FirstOrDefault(Allowed);

        public CaseSession(CaseData data, bool cakeDelivered) : this(data, new CaseProgress { cake_delivered = cakeDelivered }) { }

        internal CaseSession(CaseData data, CaseProgress progress)
        {
            catalog = new CaseCatalog(data);
            Travel = (CaseTravel)progress.travel;
            CakeDelivered = progress.cake_delivered;
            flags.UnionWith(progress.flags);
            evidence.UnionWith(progress.evidence);
            rewards.UnionWith(progress.rewards);
        }

        bool Present(string id)
        {
            if (catalog.Gates.TryGetValue(id, out var gate)) return Allowed(gate);
            switch (id)
            {
                case "fact.warrant_issued":
                case "fact.highway_won":
                case "fact.highway_exit_to_tokyo": return true;
                case "fact.tokyo_duty_complete": return Travel >= CaseTravel.TokyoExit;
                case "fact.returned_to_yanggu": return Travel == CaseTravel.Yanggu;
                case "fact.cake_delivered": return CakeDelivered;
                default: return flags.Contains(id) || evidence.Contains(id) || rewards.Contains(id);
            }
        }

        bool Allowed(CaseCondition condition) =>
            (condition.requires == null || condition.requires.All(Present)) &&
            (condition.unless == null || !condition.unless.Any(Present));

        public bool ChangeZone(string id)
        {
            if (id == Zone) return false;
            Zone = id;
            ClearSubtitles();
            if (Travel != CaseTravel.Yanggu || id == null) return false;
            var entry = catalog.Events[id].FirstOrDefault(item => item.trigger == "enter" && Allowed(item));
            return entry != null && Apply(entry).NeedsSave;
        }

        public string Prompt(int option = 0)
        {
            if (option == 0 && Travel == CaseTravel.TokyoDesk && Zone == TokyoDesk) return "交付差牒";
            if (option == 0 && Travel == CaseTravel.TokyoExit && Zone == TokyoGate) return "返回阳谷";
            return Action(option)?.prompt;
        }

        CaseEvent Action(int option)
        {
            if (Travel != CaseTravel.Yanggu || Zone == null) return null;
            // 问话和查签共用同一地点。先显示仍能推进的动作，两个动作都可复查。
            return catalog.Events[Zone].Where(item => item.trigger == "interact" && Allowed(item))
                .OrderByDescending(item => AddsProgress(item.effects)).ElementAtOrDefault(option);
        }

        bool AddsProgress(CaseEffects effects) => effects != null &&
            (HasMissing(effects.flags, flags) || HasMissing(effects.evidence, evidence) || HasMissing(effects.rewards, rewards));

        static bool HasMissing(string[] ids, HashSet<string> known) => ids != null && ids.Any(id => !known.Contains(id));

        public CaseInteraction Interact(int option = 0)
        {
            if (option == 0 && Travel == CaseTravel.TokyoDesk && Zone == TokyoDesk)
            {
                Travel = CaseTravel.TokyoExit;
                ClearSubtitles();
                Enqueue(new CaseSubtitle("preview.receipt", "差吏", "差牒收了，回阳谷去吧。", 2.5f));
                return new CaseInteraction("preview.deliver_warrant", true);
            }
            if (option == 0 && Travel == CaseTravel.TokyoExit && Zone == TokyoGate)
            {
                Travel = CaseTravel.Yanggu;
                ChangeZone(null);
                return new CaseInteraction("preview.return_to_yanggu", true);
            }
            var action = Action(option);
            return action == null ? default : Apply(action);
        }

        CaseInteraction Apply(CaseEvent action)
        {
            var addedFlags = Add(action.effects?.flags, flags);
            var addedEvidence = Add(action.effects?.evidence, evidence);
            var addedRewards = Add(action.effects?.rewards, rewards);
            ClearSubtitles();
            foreach (var id in action.lines)
            {
                var line = catalog.Lines[id];
                Enqueue(new CaseSubtitle(id, SpeakerName(line.speaker), line.text, line.duration_ms / 1000f));
            }
            return new CaseInteraction(action.id, addedFlags + addedEvidence + addedRewards > 0, addedEvidence, addedRewards);
        }

        static int Add(string[] ids, HashSet<string> known)
        {
            var size = known.Count;
            if (ids != null) known.UnionWith(ids);
            return known.Count - size;
        }

        void ClearSubtitles()
        {
            subtitles.Clear();
            remaining = 0f;
        }

        void Enqueue(CaseSubtitle line)
        {
            if (subtitles.Count == 0) remaining = line.Seconds;
            subtitles.Enqueue(line);
        }

        public void AdvanceSubtitles(float seconds)
        {
            while (subtitles.Count > 0 && seconds >= remaining)
            {
                seconds -= remaining;
                subtitles.Dequeue();
                remaining = subtitles.Count > 0 ? subtitles.Peek().Seconds : 0;
            }
            if (subtitles.Count > 0) remaining -= seconds;
        }

        internal CaseProgress Snapshot(float x, float z) => new CaseProgress
        {
            version = 1,
            quest = CaseData.QuestId,
            travel = (int)Travel,
            cake_delivered = CakeDelivered,
            x = x,
            z = z,
            flags = flags.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            evidence = evidence.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            rewards = rewards.OrderBy(id => id, StringComparer.Ordinal).ToArray()
        };
    }
}

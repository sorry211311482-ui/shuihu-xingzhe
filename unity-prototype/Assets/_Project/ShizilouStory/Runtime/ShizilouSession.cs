using System;
using System.Collections.Generic;
using System.Linq;
using Xingzhe.Progression;

namespace Xingzhe.ShizilouStory
{
    public enum ShizilouEntryMode
    {
        PreviewDefault = 0,
        Mainline = 1,
        PracticeReplay = 2
    }

    public readonly struct ShizilouSubtitleItem
    {
        public readonly string LineId;
        public readonly string Speaker;
        public readonly string Text;
        public readonly int DurationMs;
        public readonly string PriorityName;

        public float DurationSeconds => DurationMs / 1000f;
        public string FormattedDisplay => string.IsNullOrEmpty(Speaker) ? Text : $"{Speaker}    {Text}";

        public ShizilouSubtitleItem(string lineId, string speaker, string text, int durationMs, string priorityName)
        {
            LineId = lineId;
            Speaker = speaker;
            Text = text;
            DurationMs = durationMs;
            PriorityName = priorityName;
        }
    }

    public readonly struct ShizilouEventOutcome
    {
        public readonly string EventId;
        public readonly string TriggeredCutsceneId;
        public readonly IReadOnlyCollection<string> AddedFlags;
        public readonly IReadOnlyCollection<string> AddedCheckpoints;
        public readonly IReadOnlyCollection<string> AddedRewards;

        public bool Accepted => !string.IsNullOrEmpty(EventId);
        public bool NeedsSave => (AddedFlags?.Count ?? 0) + (AddedCheckpoints?.Count ?? 0) + (AddedRewards?.Count ?? 0) > 0;

        public ShizilouEventOutcome(
            string eventId,
            string triggeredCutsceneId,
            IReadOnlyCollection<string> addedFlags,
            IReadOnlyCollection<string> addedCheckpoints,
            IReadOnlyCollection<string> addedRewards)
        {
            EventId = eventId;
            TriggeredCutsceneId = triggeredCutsceneId;
            AddedFlags = addedFlags ?? Array.Empty<string>();
            AddedCheckpoints = addedCheckpoints ?? Array.Empty<string>();
            AddedRewards = addedRewards ?? Array.Empty<string>();
        }
    }

    public readonly struct ShizilouStateSnapshot : IEquatable<ShizilouStateSnapshot>
    {
        public readonly string Spot;
        public readonly string FloorLayer;
        public readonly bool UpperFloorLocked;
        public readonly string HeroWeapon;
        public readonly string BossWeapon;
        public readonly string MainTable;
        public readonly string StairGate;
        public readonly string WindowFrame;
        public readonly string AwningMat;
        public readonly string StreetBarriers;
        public readonly string PetitionPaper;
        public readonly string OfficerBadge;
        public readonly bool CangueLocked;
        public readonly string ChapterTitleCard;
        public readonly string[] Flags;
        public readonly string[] Checkpoints;
        public readonly string[] Rewards;

        public ShizilouStateSnapshot(
            string spot,
            string floorLayer,
            bool upperFloorLocked,
            string heroWeapon,
            string bossWeapon,
            string mainTable,
            string stairGate,
            string windowFrame,
            string awningMat,
            string streetBarriers,
            string petitionPaper,
            string officerBadge,
            bool cangueLocked,
            string chapterTitleCard,
            string[] flags,
            string[] checkpoints,
            string[] rewards)
        {
            Spot = spot ?? string.Empty;
            FloorLayer = floorLayer ?? string.Empty;
            UpperFloorLocked = upperFloorLocked;
            HeroWeapon = heroWeapon ?? string.Empty;
            BossWeapon = bossWeapon ?? string.Empty;
            MainTable = mainTable ?? string.Empty;
            StairGate = stairGate ?? string.Empty;
            WindowFrame = windowFrame ?? string.Empty;
            AwningMat = awningMat ?? string.Empty;
            StreetBarriers = streetBarriers ?? string.Empty;
            PetitionPaper = petitionPaper ?? string.Empty;
            OfficerBadge = officerBadge ?? string.Empty;
            CangueLocked = cangueLocked;
            ChapterTitleCard = chapterTitleCard ?? string.Empty;
            Flags = flags ?? Array.Empty<string>();
            Checkpoints = checkpoints ?? Array.Empty<string>();
            Rewards = rewards ?? Array.Empty<string>();
        }

        public bool Equals(ShizilouStateSnapshot other) =>
            Spot == other.Spot &&
            FloorLayer == other.FloorLayer &&
            UpperFloorLocked == other.UpperFloorLocked &&
            HeroWeapon == other.HeroWeapon &&
            BossWeapon == other.BossWeapon &&
            MainTable == other.MainTable &&
            StairGate == other.StairGate &&
            WindowFrame == other.WindowFrame &&
            AwningMat == other.AwningMat &&
            StreetBarriers == other.StreetBarriers &&
            PetitionPaper == other.PetitionPaper &&
            OfficerBadge == other.OfficerBadge &&
            CangueLocked == other.CangueLocked &&
            ChapterTitleCard == other.ChapterTitleCard &&
            Flags.SequenceEqual(other.Flags, StringComparer.Ordinal) &&
            Checkpoints.SequenceEqual(other.Checkpoints, StringComparer.Ordinal) &&
            Rewards.SequenceEqual(other.Rewards, StringComparer.Ordinal);

        public override bool Equals(object obj) => obj is ShizilouStateSnapshot other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Spot, FloorLayer, UpperFloorLocked, HeroWeapon, BossWeapon, CangueLocked);

        public override string ToString() =>
            $"Spot={Spot}, Floor={FloorLayer}, Lock2F={UpperFloorLocked}, HeroWpn={HeroWeapon}, BossWpn={BossWeapon}, " +
            $"Table={MainTable}, Gate={StairGate}, Win={WindowFrame}, Cangue={CangueLocked}, " +
            $"Flags=[{string.Join(",", Flags)}], CPs=[{string.Join(",", Checkpoints)}], Rewards=[{string.Join(",", Rewards)}]";
    }

    /// <summary>
    /// Core story state machine for Chapter 2 《狮子楼 · 血债还》:
    /// spot progression (SZ01-SZ05 + SZ01A/SZ01B), priority subtitle queue with instant danger/finisher silence,
    /// atomic cutscene end-state convergence, dual-key release debounce, A/B checkpoints, and reward deduplication.
    /// </summary>
    public sealed class ShizilouSession
    {
        readonly ShizilouCatalog catalog;
        readonly Dictionary<string, bool> facts = new Dictionary<string, bool>(StringComparer.Ordinal);
        readonly HashSet<string> flags = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> checkpoints = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> rewards = new HashSet<string>(StringComparer.Ordinal);
        readonly List<ShizilouSubtitleItem> subtitleQueue = new List<ShizilouSubtitleItem>(4);

        int queuePriorityRank;
        float remainingSubtitleMs;

        public ShizilouCatalog Catalog => catalog;
        public ShizilouEntryMode EntryMode { get; }
        public ShizilouLoadout Loadout { get; }

        public bool IsolatesFormalSave =>
            facts.TryGetValue("fact.preview_default", out var preview) && preview ||
            facts.TryGetValue("fact.practice_replay", out var practice) && practice;

        public string CurrentSpot { get; private set; }
        public string FloorLayer { get; private set; } = "1F_street";
        public bool UpperFloorLocked { get; private set; }
        public string HeroWeaponState { get; private set; } = "sheathed";
        public string BossWeaponState { get; private set; } = "unarmed";
        public string MainTableState { get; private set; } = "intact";
        public string StairGateState { get; private set; } = "open";
        public string WindowFrameState { get; private set; } = "open_intact";
        public string AwningMatState { get; private set; } = "intact";
        public string StreetBarriersState { get; private set; } = "open";
        public string PetitionPaperState { get; private set; } = "in_pocket";
        public string OfficerBadgeState { get; private set; } = "worn_on_waist";
        public bool CangueLocked { get; private set; }
        public string ChapterTitleCard { get; private set; } = string.Empty;

        public bool AwaitInputRelease { get; private set; }
        public bool IsDangerOrFinisherActive { get; private set; }
        public int PendingSubtitleCount => subtitleQueue.Count;
        public ShizilouSubtitleItem? VisibleSubtitle =>
            !IsDangerOrFinisherActive && subtitleQueue.Count > 0 ? subtitleQueue[0] : (ShizilouSubtitleItem?)null;

        public ShizilouObjective Objective => catalog.Data.objectives.FirstOrDefault(IsAllowed);

        public static ShizilouSession CreatePreviewDefault(ShizilouData data, bool cakeDelivered = false) =>
            new ShizilouSession(new ShizilouCatalog(data), ShizilouEntryMode.PreviewDefault,
                hasLionTowerLead: false, cakeDelivered: cakeDelivered);

        public static ShizilouSession CreateMainline(ShizilouData data, bool hasLionTowerLead, bool cakeDelivered = false,
            PlayerSaveData progression = null, IEnumerable<string> existingRewards = null) =>
            new ShizilouSession(new ShizilouCatalog(data), ShizilouEntryMode.Mainline,
                hasLionTowerLead: hasLionTowerLead, cakeDelivered: cakeDelivered,
                progression: progression, initialRewards: existingRewards);

        public static ShizilouSession CreatePracticeReplay(ShizilouData data, bool cakeDelivered = false,
            IEnumerable<string> existingRewards = null) =>
            new ShizilouSession(new ShizilouCatalog(data), ShizilouEntryMode.PracticeReplay,
                hasLionTowerLead: true, cakeDelivered: cakeDelivered, initialRewards: existingRewards);

        internal static ShizilouSession RestoreFromFormalPayload(ShizilouData data, ShizilouSavePayload payload,
            PlayerSaveData progression)
        {
            var session = new ShizilouSession(
                new ShizilouCatalog(data),
                ShizilouEntryMode.Mainline,
                hasLionTowerLead: payload.fact_lion_tower_lead,
                cakeDelivered: payload.fact_cake_delivered,
                progression: progression,
                initialFlags: payload.flags,
                initialCheckpoints: payload.checkpoints,
                initialRewards: payload.rewards);

            if (session.HasFlag("flag.cutscene_ending_done"))
            {
                session.CommitCutsceneEndState(ShizilouData.CutsceneBloodDebtPaidId);
            }
            else if (session.HasCheckpoint(ShizilouData.CheckpointStreetId))
            {
                session.CommitCutsceneEndState(ShizilouData.CutsceneBreakWindowId);
            }
            else if (session.HasCheckpoint(ShizilouData.Checkpoint2FId))
            {
                session.CommitCutsceneEndState(ShizilouData.CutsceneWindowTableId);
            }
            return session;
        }

        public ShizilouSession(
            ShizilouCatalog catalog,
            ShizilouEntryMode mode,
            bool hasLionTowerLead,
            bool cakeDelivered,
            PlayerSaveData progression = null,
            IEnumerable<string> initialFlags = null,
            IEnumerable<string> initialCheckpoints = null,
            IEnumerable<string> initialRewards = null)
        {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            EntryMode = mode;

            foreach (var fact in catalog.Facts.Keys)
                facts[fact] = false;

            facts["fact.lion_tower_lead"] = hasLionTowerLead;
            facts["fact.preview_default"] = mode == ShizilouEntryMode.PreviewDefault;
            facts["fact.cake_delivered"] = cakeDelivered;
            facts["fact.practice_replay"] = mode == ShizilouEntryMode.PracticeReplay;

            if (initialFlags != null) flags.UnionWith(initialFlags);
            if (initialCheckpoints != null) checkpoints.UnionWith(initialCheckpoints);
            if (initialRewards != null) rewards.UnionWith(initialRewards);

            if (facts["fact.preview_default"])
            {
                Loadout = catalog.Data.prerequisites.preview_default.default_loadout.Clone();
            }
            else
            {
                int gourdCap = progression != null ? Math.Max(5, progression.Gourd.Capacity) : 5;
                int gourdHeal = progression != null ? Math.Max(40, progression.Gourd.HealPerSip) : 40;
                var unlocked = progression != null && progression.Moves.UnlockedIds.Any()
                    ? progression.Moves.UnlockedIds.ToArray()
                    : new[] { "wusong_iron_elbow_counter" };
                Loadout = new ShizilouLoadout
                {
                    armor = "旧护腕",
                    weapons = new[] { "短刀", "拳脚" },
                    gourd_capacity = gourdCap,
                    gourd_heal_per_sip = gourdHeal,
                    unlocked_moves = unlocked
                };
            }
        }

        public bool IsTrue(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (id == "flag.delivered_bing") return facts["fact.cake_delivered"];
            if (catalog.Gates.TryGetValue(id, out var gate)) return IsAllowed(gate);
            if (facts.TryGetValue(id, out var factVal)) return factVal;
            return flags.Contains(id) || checkpoints.Contains(id) || rewards.Contains(id);
        }

        public bool HasFlag(string flagId) => flags.Contains(flagId);
        public bool HasCheckpoint(string checkpointId) => checkpoints.Contains(checkpointId);
        public bool HasReward(string rewardId) => rewards.Contains(rewardId);

        public bool IsAllowed(ShizilouCondition condition)
        {
            if (condition == null) return false;
            if (condition.requires != null && condition.requires.Length > 0 && !condition.requires.All(IsTrue))
                return false;
            if (condition.requires_any != null && condition.requires_any.Length > 0 && !condition.requires_any.Any(IsTrue))
                return false;
            if (condition.unless != null && condition.unless.Length > 0 && condition.unless.Any(IsTrue))
                return false;
            return true;
        }

        public void ClearSubtitles()
        {
            subtitleQueue.Clear();
            queuePriorityRank = 0;
            remainingSubtitleMs = 0f;
        }

        public void SetDangerOrFinisherActive(bool active)
        {
            IsDangerOrFinisherActive = active;
            if (IsDangerOrFinisherActive)
                ClearSubtitles();
        }

        public void ArmInputReleaseDebounce()
        {
            AwaitInputRelease = true;
        }

        public void NotifyActionKeysReleased()
        {
            AwaitInputRelease = false;
        }

        public void AdvanceSubtitles(float deltaSeconds)
        {
            if (deltaSeconds <= 0f || subtitleQueue.Count == 0) return;
            float ms = deltaSeconds * 1000f;
            while (subtitleQueue.Count > 0 && ms >= remainingSubtitleMs)
            {
                ms -= remainingSubtitleMs;
                subtitleQueue.RemoveAt(0);
                remainingSubtitleMs = subtitleQueue.Count > 0 ? subtitleQueue[0].DurationMs : 0f;
            }
            if (subtitleQueue.Count > 0)
                remainingSubtitleMs -= ms;
        }

        bool EnqueueLines(string[] lineIds, string priorityName)
        {
            if (lineIds == null || lineIds.Length == 0 || IsDangerOrFinisherActive)
                return false;

            int rank = catalog.Data.subtitle.priority_ranks.RankOf(priorityName);
            if (subtitleQueue.Count > 0 && rank < queuePriorityRank)
                return false;

            subtitleQueue.Clear();
            for (int i = 0; i < lineIds.Length; i++)
            {
                var line = catalog.Lines[lineIds[i]];
                var speaker = catalog.SpeakerNames[line.speaker];
                subtitleQueue.Add(new ShizilouSubtitleItem(line.id, speaker, line.text, line.duration_ms, priorityName));
            }
            queuePriorityRank = rank;
            remainingSubtitleMs = subtitleQueue[0].DurationMs;
            return true;
        }

        public bool VisitSpot(string spotId)
        {
            if (spotId != null && UpperFloorLocked && catalog.Spots.TryGetValue(spotId, out var targetSpot))
            {
                if (targetSpot.floor.StartsWith("2F", StringComparison.Ordinal))
                    return false;
            }

            if (CurrentSpot == spotId)
                return true;

            CurrentSpot = spotId;
            if (catalog.Data.subtitle.cancel_on_spot_exit)
                ClearSubtitles();

            if (spotId != null && catalog.Spots.TryGetValue(spotId, out var enteredSpot))
            {
                FloorLayer = enteredSpot.floor;
                foreach (var ev in catalog.EventsBySpot[spotId])
                {
                    if (ev.trigger == "enter" && IsAllowed(ev))
                        FireEvent(ev.id, "enter");
                }
            }
            return true;
        }

        public string GetActiveInteractionPrompt()
        {
            if (CurrentSpot == null || AwaitInputRelease) return null;
            var candidate = catalog.EventsBySpot[CurrentSpot]
                .FirstOrDefault(ev => ev.trigger == "interact" && IsAllowed(ev));
            return candidate?.prompt;
        }

        public ShizilouEventOutcome InteractCurrentSpot()
        {
            if (CurrentSpot == null || AwaitInputRelease) return default;
            var candidate = catalog.EventsBySpot[CurrentSpot]
                .FirstOrDefault(ev => ev.trigger == "interact" && IsAllowed(ev));
            return candidate == null ? default : FireEvent(candidate.id, "interact");
        }

        public ShizilouEventOutcome NotifyClimbMidStairs() =>
            FireEvent("event.sz02_stairs_overhear", "climb_mid");

        public ShizilouEventOutcome NotifyCombatStarted()
        {
            if (CurrentSpot == ShizilouMap.Spot2FWindowTable)
                return FireEvent("event.sz03_p1_start", "combat_start");
            if (CurrentSpot == ShizilouMap.SpotStreetArena)
                return FireEvent("event.sz04_p2_start", "combat_start");
            return default;
        }

        public ShizilouEventOutcome NotifyCombatSignal(string signalName)
        {
            if (CurrentSpot == null || string.IsNullOrEmpty(signalName) || AwaitInputRelease)
                return default;

            var ev = catalog.EventsBySpot[CurrentSpot]
                .FirstOrDefault(item => item.trigger == "combat_signal" && item.signal == signalName && IsAllowed(item));
            return ev == null ? default : FireEvent(ev.id, "combat_signal", signalName);
        }

        /// <summary>
        /// Fires a specific event. For cutscene events, if commitImmediately is false, returns TriggeredCutsceneId
        /// so the real-time cutscene player can run from 0..duration and call CompleteCutsceneEvent on finish or skip.
        /// </summary>
        public ShizilouEventOutcome FireEvent(string eventId, string trigger, string signal = null,
            float? skipAtSec = null, bool commitCutsceneImmediately = true)
        {
            if (AwaitInputRelease && (trigger == "interact" || trigger == "combat_signal" || trigger == "finisher"))
                return default;

            if (!catalog.EventsById.TryGetValue(eventId, out var ev))
                return default;

            if (ev.spot != CurrentSpot || ev.trigger != trigger || !IsAllowed(ev))
                return default;

            if (trigger == "combat_signal" && ev.signal != signal)
                return default;

            if (trigger == "cutscene")
            {
                var cut = catalog.Cutscenes[ev.cutscene];
                if (skipAtSec.HasValue && (skipAtSec.Value < 0f || skipAtSec.Value >= cut.duration_sec))
                    throw new ArgumentOutOfRangeException(nameof(skipAtSec), "跳过秒数必须在过场时长范围内");

                ClearSubtitles();
                if (!commitCutsceneImmediately)
                {
                    return new ShizilouEventOutcome(ev.id, cut.id, null, null, null);
                }

                return CompleteCutsceneEvent(ev.id, skipped: skipAtSec.HasValue);
            }

            var (addedFlags, addedCps, addedRewards) = ApplyEffects(ev.effects);
            EnqueueLines(ev.lines, ev.priority);
            return new ShizilouEventOutcome(ev.id, null, addedFlags, addedCps, addedRewards);
        }

        /// <summary>
        /// Atomic cutscene end-state convergence shared 100% identically between natural completion and skip at any second.
        /// </summary>
        public ShizilouEventOutcome CompleteCutsceneEvent(string eventId, bool skipped)
        {
            var ev = catalog.EventsById[eventId];
            var cut = catalog.Cutscenes[ev.cutscene];
            ClearSubtitles();
            var (addedFlags, addedCps, addedRewards) = ApplyEffects(ev.effects);
            CommitCutsceneEndState(cut.id);
            if (skipped && cut.end_state.debounce_release_required)
                AwaitInputRelease = true;
            return new ShizilouEventOutcome(ev.id, cut.id, addedFlags, addedCps, addedRewards);
        }

        public void CommitCutsceneEndState(string cutsceneId)
        {
            var cut = catalog.Cutscenes[cutsceneId];
            var end = cut.end_state;

            CurrentSpot = cut.end_spot;
            if (!string.IsNullOrEmpty(end.floor_layer))
                FloorLayer = end.floor_layer;
            if (end.upper_floor_collision == "sealed")
                UpperFloorLocked = true;
            if (!string.IsNullOrEmpty(end.hero_weapon))
                HeroWeaponState = end.hero_weapon;
            if (!string.IsNullOrEmpty(end.boss_weapon))
                BossWeaponState = end.boss_weapon;
            if (!string.IsNullOrEmpty(end.main_table))
                MainTableState = end.main_table;
            if (!string.IsNullOrEmpty(end.stair_gate))
                StairGateState = end.stair_gate;
            if (!string.IsNullOrEmpty(end.window_frame))
                WindowFrameState = end.window_frame;
            if (!string.IsNullOrEmpty(end.awning_mat))
                AwningMatState = end.awning_mat;
            if (!string.IsNullOrEmpty(end.street_barriers))
                StreetBarriersState = end.street_barriers;
            if (cutsceneId == ShizilouData.CutsceneWindowTableId)
                PetitionPaperState = "on_2f_floor";
            if (!string.IsNullOrEmpty(end.petition_paper))
                PetitionPaperState = end.petition_paper;
            if (!string.IsNullOrEmpty(end.officer_badge))
                OfficerBadgeState = end.officer_badge;
            if (end.cangue_state == "locked_on_wrists")
                CangueLocked = true;
            if (!string.IsNullOrEmpty(end.chapter_title_card))
                ChapterTitleCard = end.chapter_title_card;
        }

        public string RetryLatestCheckpoint()
        {
            ClearSubtitles();
            IsDangerOrFinisherActive = false;

            ShizilouCheckpoint cp;
            if (checkpoints.Contains(ShizilouData.CheckpointStreetId))
            {
                cp = catalog.Checkpoints[ShizilouData.CheckpointStreetId];
                UpperFloorLocked = true;
                HeroWeaponState = "short_blade_drawn";
                BossWeaponState = "twin_blades_true_stance";
                MainTableState = "overturned";
                StairGateState = "closed_locked";
                WindowFrameState = "shattered";
                AwningMatState = "collapsed";
                StreetBarriersState = "closed";
            }
            else if (checkpoints.Contains(ShizilouData.Checkpoint2FId))
            {
                cp = catalog.Checkpoints[ShizilouData.Checkpoint2FId];
                UpperFloorLocked = false;
                HeroWeaponState = "short_blade_drawn";
                BossWeaponState = "twin_blades_drawn";
                MainTableState = "overturned";
                StairGateState = "closed_locked";
                WindowFrameState = "open_intact";
            }
            else
            {
                throw new InvalidOperationException("尚未到达任何检查点，无法执行检查点重试");
            }

            if (cp.reset_transient_flags != null)
            {
                for (int i = 0; i < cp.reset_transient_flags.Length; i++)
                    flags.Remove(cp.reset_transient_flags[i]);
            }

            CurrentSpot = cp.spot;
            FloorLayer = cp.floor_layer;

            if (cp.id == ShizilouData.CheckpointStreetId)
                FireEvent("event.sz04_p2_retry_bark", "combat_retry");
            else
                FireEvent("event.sz03_p1_start", "combat_start");

            return cp.id;
        }

        (List<string> flags, List<string> checkpoints, List<string> rewards) ApplyEffects(ShizilouEffects effects)
        {
            var newFlags = AddUnique(effects?.flags, flags);
            var newCheckpoints = AddUnique(effects?.checkpoints, checkpoints);
            var newRewards = AddUnique(effects?.rewards, rewards);
            return (newFlags, newCheckpoints, newRewards);
        }

        static List<string> AddUnique(string[] source, HashSet<string> target)
        {
            var added = new List<string>();
            if (source == null) return added;
            for (int i = 0; i < source.Length; i++)
            {
                if (target.Add(source[i]))
                    added.Add(source[i]);
            }
            return added;
        }

        public ShizilouStateSnapshot CaptureSnapshot() => new ShizilouStateSnapshot(
            CurrentSpot,
            FloorLayer,
            UpperFloorLocked,
            HeroWeaponState,
            BossWeaponState,
            MainTableState,
            StairGateState,
            WindowFrameState,
            AwningMatState,
            StreetBarriersState,
            PetitionPaperState,
            OfficerBadgeState,
            CangueLocked,
            ChapterTitleCard,
            flags.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            checkpoints.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            rewards.OrderBy(id => id, StringComparer.Ordinal).ToArray());

        internal ShizilouSavePayload CreateFormalSavePayload(PlayerSaveData progression, bool clearApplied)
        {
            var clearMeta = catalog.Rewards[ShizilouData.ClearRewardId];
            return new ShizilouSavePayload
            {
                version = 1,
                quest_id = catalog.Data.quest_id,
                chapterId = catalog.Data.chapterId,
                fact_lion_tower_lead = facts["fact.lion_tower_lead"],
                fact_cake_delivered = facts["fact.cake_delivered"],
                flags = flags.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                checkpoints = checkpoints.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                rewards = rewards.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                clear_reward_applied_to_progression = clearApplied,
                unlocked_move_proposal = HasReward(ShizilouData.ClearRewardId) ? clearMeta.unlock_move_proposal : string.Empty,
                gourd_capacity_after_clear = progression?.Gourd.Capacity ?? Loadout.gourd_capacity,
                gourd_heal_after_clear = progression?.Gourd.HealPerSip ?? Loadout.gourd_heal_per_sip,
                player_save_json = progression?.ToJson() ?? string.Empty
            };
        }
    }
}

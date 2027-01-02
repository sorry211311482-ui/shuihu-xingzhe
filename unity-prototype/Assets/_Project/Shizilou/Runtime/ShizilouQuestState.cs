using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Xingzhe.Shizilou
{
    public readonly struct ShizilouSubtitleView
    {
        public string LineId { get; }
        public string Speaker { get; }
        public string Text { get; }
        public int PriorityRank { get; }
        public int RemainingMs { get; }

        public ShizilouSubtitleView(string lineId, string speaker, string text, int priorityRank, int remainingMs)
        {
            LineId = lineId;
            Speaker = speaker;
            Text = text;
            PriorityRank = priorityRank;
            RemainingMs = remainingMs;
        }
    }

    public readonly struct ShizilouEventResult
    {
        public string EventId { get; }
        public IReadOnlyCollection<string> NewFlags { get; }
        public IReadOnlyCollection<string> NewCheckpoints { get; }
        public IReadOnlyCollection<string> NewRewards { get; }

        public ShizilouEventResult(
            string eventId,
            IReadOnlyCollection<string> newFlags,
            IReadOnlyCollection<string> newCheckpoints,
            IReadOnlyCollection<string> newRewards)
        {
            EventId = eventId;
            NewFlags = newFlags;
            NewCheckpoints = newCheckpoints;
            NewRewards = newRewards;
        }
    }

    public sealed class ShizilouStateSnapshot : IEquatable<ShizilouStateSnapshot>
    {
        public string Spot;
        public string FloorLayer;
        public bool UpperFloorLocked;
        public bool LongWeaponStowed;
        public string HeroWeaponState;
        public string BossWeaponState;
        public string MainTableState;
        public string StairGateState;
        public string WindowFrameState;
        public string AwningMatState;
        public string StreetBarriersState;
        public string PetitionPaperState;
        public string OfficerBadgeState;
        public bool CangueLocked;
        public bool TitleCardVisible;
        public Vector3 HeroSpawnPosition;
        public Vector3 BossSpawnPosition;
        public string[] Flags;
        public string[] Checkpoints;
        public string[] Rewards;

        public bool Equals(ShizilouStateSnapshot other)
        {
            if (other == null) return false;
            return Spot == other.Spot &&
                   FloorLayer == other.FloorLayer &&
                   UpperFloorLocked == other.UpperFloorLocked &&
                   LongWeaponStowed == other.LongWeaponStowed &&
                   HeroWeaponState == other.HeroWeaponState &&
                   BossWeaponState == other.BossWeaponState &&
                   MainTableState == other.MainTableState &&
                   StairGateState == other.StairGateState &&
                   WindowFrameState == other.WindowFrameState &&
                   AwningMatState == other.AwningMatState &&
                   StreetBarriersState == other.StreetBarriersState &&
                   PetitionPaperState == other.PetitionPaperState &&
                   OfficerBadgeState == other.OfficerBadgeState &&
                   CangueLocked == other.CangueLocked &&
                   TitleCardVisible == other.TitleCardVisible &&
                   Vector3.Distance(HeroSpawnPosition, other.HeroSpawnPosition) < 0.001f &&
                   Vector3.Distance(BossSpawnPosition, other.BossSpawnPosition) < 0.001f &&
                   Flags.SequenceEqual(other.Flags, StringComparer.Ordinal) &&
                   Checkpoints.SequenceEqual(other.Checkpoints, StringComparer.Ordinal) &&
                   Rewards.SequenceEqual(other.Rewards, StringComparer.Ordinal);
        }

        public override bool Equals(object obj) => Equals(obj as ShizilouStateSnapshot);
        public override int GetHashCode() => HashCode.Combine(Spot, FloorLayer, UpperFloorLocked, HeroWeaponState, BossWeaponState, CangueLocked);
    }

    /// <summary>
    /// Deterministic quest, spot, four-tier subtitle, cutscene milestone/skip, A/B checkpoint, and input-debounce state machine.
    /// </summary>
    public sealed class ShizilouQuestState
    {
        public static readonly Vector3 SpawnSz01Street = new Vector3(0.0f, 0.00f, -9.5f);
        public static readonly Vector3 P1HeroStart = new Vector3(0.0f, 3.90f, 6.75f);
        public static readonly Vector3 P1BossStart = new Vector3(0.0f, 3.90f, 2.55f); // 4.20m apart on 2F
        public static readonly Vector3 P2HeroStart = new Vector3(0.0f, 0.00f, -0.80f);
        public static readonly Vector3 P2BossStart = new Vector3(0.0f, 0.00f, -5.80f); // 5.00m apart on 1F street
        public static readonly Vector3 Sz05HeroEnd = new Vector3(-4.6f, 0.00f, -6.20f);
        public static readonly Vector3 Sz05BossFallen = new Vector3(0.2f, 0.00f, -4.60f);

        private readonly Dictionary<string, bool> _facts = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly HashSet<string> _flags = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _checkpoints = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _rewards = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _subtitleQueue = new List<string>(4);

        private int _subtitlePriorityRank;
        private int _subtitleRemainingMs;
        private string _activeCutsceneEventId;
        private bool _awaitSkipReleaseOnCutsceneEntry;

        public ShizilouCatalog Catalog { get; }
        public ShizilouResolvedLoadout Loadout { get; }

        public string CurrentSpot { get; private set; }
        public string FloorLayer { get; private set; } = "1F_street";
        public bool UpperFloorLocked { get; private set; }
        public bool LongWeaponStowed { get; private set; }

        public string HeroWeaponState { get; private set; } = "sheathed";
        public string BossWeaponState { get; private set; } = "unarmed";
        public string MainTableState { get; private set; } = "intact";
        public string StairGateState { get; private set; } = "open";
        public string WindowFrameState { get; private set; } = "open_intact";
        public string AwningMatState { get; private set; } = "intact";
        public string StreetBarriersState { get; private set; } = "open";
        public string PetitionPaperState { get; private set; } = "in_robe";
        public string OfficerBadgeState { get; private set; } = "worn_on_waist";
        public bool GuestsFled { get; private set; }
        public bool BailiffsArrived { get; private set; }
        public bool CangueLocked { get; private set; }
        public bool TitleCardVisible { get; private set; }
        public Vector3 CommittedHeroPosition { get; private set; } = SpawnSz01Street;
        public Vector3 CommittedBossPosition { get; private set; } = P1BossStart;

        public bool AwaitInputRelease { get; private set; }
        public bool DangerOrFinisherActive { get; private set; }

        public string ActiveCutsceneId { get; private set; }
        public float ActiveCutsceneTime { get; private set; }
        public bool IsCutscenePlaying => !string.IsNullOrEmpty(ActiveCutsceneId);

        public IReadOnlyCollection<string> Flags => _flags;
        public IReadOnlyCollection<string> Checkpoints => _checkpoints;
        public IReadOnlyCollection<string> Rewards => _rewards;

        public bool IsolatesFormalSave =>
            IsFactTrue("fact.preview_default") || IsFactTrue("fact.practice_replay");

        public ShizilouQuestState(
            ShizilouCatalog catalog,
            IDictionary<string, bool> initialFacts,
            ShizilouResolvedLoadout? loadoutOverride = null,
            ShizilouFormalSavePayload restoredSave = null)
        {
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            foreach (string factId in catalog.Facts.Keys)
            {
                _facts[factId] = initialFacts != null && initialFacts.TryGetValue(factId, out bool val) && val;
            }

            Loadout = loadoutOverride ??
                      (IsFactTrue("fact.preview_default")
                          ? ShizilouSaveBridge.CreatePreviewDefaultLoadout(catalog)
                          : new ShizilouResolvedLoadout(true, true, true, false, true, 110, 5, 40));

            if (restoredSave != null && !IsolatesFormalSave)
            {
                if (restoredSave.flags != null)
                    foreach (string f in restoredSave.flags)
                        if (catalog.Flags.ContainsKey(f)) _flags.Add(f);
                if (restoredSave.checkpoints != null)
                    foreach (string cp in restoredSave.checkpoints)
                        if (catalog.Checkpoints.ContainsKey(cp)) _checkpoints.Add(cp);
                if (restoredSave.rewards != null)
                    foreach (string r in restoredSave.rewards)
                        if (catalog.Rewards.ContainsKey(r)) _rewards.Add(r);

                if (Loadout.HasLongWeaponToStow && (_flags.Contains("flag.lobby_entered") || _checkpoints.Count > 0))
                    LongWeaponStowed = true;

                if (_flags.Contains("flag.cutscene_ending_done"))
                    CommitCutsceneEndState(catalog.Cutscenes["cutscene.blood_debt_paid"]);
                else if (_checkpoints.Contains("checkpoint.shizilou_street"))
                    CommitCutsceneEndState(catalog.Cutscenes["checkpoint.shizilou_street" != null ? "cutscene.break_window" : "cutscene.break_window"]);
                else if (_checkpoints.Contains("checkpoint.shizilou_2f"))
                    CommitCutsceneEndState(catalog.Cutscenes["cutscene.window_table"]);
            }
        }

        public bool IsFactTrue(string factId) => _facts.TryGetValue(factId, out bool v) && v;
        public bool HasFlag(string flagId) => _flags.Contains(flagId);
        public bool HasCheckpoint(string checkpointId) => _checkpoints.Contains(checkpointId);
        public bool HasReward(string rewardId) => _rewards.Contains(rewardId);

        public bool IsTrue(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            int dot = id.IndexOf('.');
            string prefix = dot > 0 ? id.Substring(0, dot) : string.Empty;
            switch (prefix)
            {
                case "fact":
                    return IsFactTrue(id);
                case "flag":
                    return _flags.Contains(id);
                case "checkpoint":
                    return _checkpoints.Contains(id);
                case "reward":
                    return _rewards.Contains(id);
                case "gate":
                    return Catalog.Gates.TryGetValue(id, out ShizilouConditionRow gate) && IsAllowed(gate);
                default:
                    return false;
            }
        }

        public bool IsAllowed(ShizilouConditionRow condition)
        {
            if (condition == null) return false;
            if (condition.requires != null && condition.requires.Length > 0)
            {
                for (int i = 0; i < condition.requires.Length; i++)
                    if (!IsTrue(condition.requires[i])) return false;
            }
            if (condition.requires_any != null && condition.requires_any.Length > 0)
            {
                bool any = false;
                for (int i = 0; i < condition.requires_any.Length; i++)
                {
                    if (IsTrue(condition.requires_any[i]))
                    {
                        any = true;
                        break;
                    }
                }
                if (!any) return false;
            }
            if (condition.unless != null && condition.unless.Length > 0)
            {
                for (int i = 0; i < condition.unless.Length; i++)
                    if (IsTrue(condition.unless[i])) return false;
            }
            return true;
        }

        public ShizilouObjectiveRow ActiveObjective
        {
            get
            {
                for (int i = 0; i < Catalog.Objectives.Count; i++)
                {
                    ShizilouObjectiveRow item = Catalog.Objectives[i];
                    if (IsAllowed(item))
                        return item;
                }
                return null;
            }
        }

        public ShizilouSubtitleView? ActiveFieldSubtitle
        {
            get
            {
                if (IsCutscenePlaying || DangerOrFinisherActive || _subtitleQueue.Count == 0)
                    return null;
                string lineId = _subtitleQueue[0];
                ShizilouDialogueRow line = Catalog.Dialogue[lineId];
                return new ShizilouSubtitleView(
                    lineId,
                    Catalog.SpeakerName(line.speaker),
                    line.text,
                    _subtitlePriorityRank,
                    _subtitleRemainingMs);
            }
        }

        public ShizilouSrtCue? ActiveCutsceneCue =>
            IsCutscenePlaying ? Catalog.GetCutsceneCue(ActiveCutsceneId, ActiveCutsceneTime) : null;

        public string ActiveCutsceneSubtitleText =>
            ActiveCutsceneCue.HasValue ? ActiveCutsceneCue.Value.Formatted : string.Empty;

        public void ClearFieldSubtitles()
        {
            _subtitleQueue.Clear();
            _subtitlePriorityRank = 0;
            _subtitleRemainingMs = 0;
        }

        public void SetDangerOrFinisherWindow(bool active)
        {
            DangerOrFinisherActive = active;
            if (DangerOrFinisherActive)
                ClearFieldSubtitles();
        }

        public bool EnqueueFieldLines(IReadOnlyList<string> lineIds, string priorityName)
        {
            if (lineIds == null || lineIds.Count == 0 || DangerOrFinisherActive)
                return false;

            int rank = Catalog.Contract.subtitle.priority_ranks.RankOf(priorityName);
            if (_subtitleQueue.Count > 0 && rank < _subtitlePriorityRank)
                return false;

            _subtitleQueue.Clear();
            for (int i = 0; i < lineIds.Count; i++)
                _subtitleQueue.Add(lineIds[i]);
            _subtitlePriorityRank = rank;
            _subtitleRemainingMs = Catalog.Dialogue[_subtitleQueue[0]].duration_ms;
            return true;
        }

        public void AdvanceFieldSubtitlesMs(int elapsedMs)
        {
            if (elapsedMs <= 0 || _subtitleQueue.Count == 0)
                return;

            while (_subtitleQueue.Count > 0 && elapsedMs >= _subtitleRemainingMs)
            {
                elapsedMs -= _subtitleRemainingMs;
                _subtitleQueue.RemoveAt(0);
                if (_subtitleQueue.Count > 0)
                    _subtitleRemainingMs = Catalog.Dialogue[_subtitleQueue[0]].duration_ms;
                else
                    ClearFieldSubtitles();
            }

            if (_subtitleQueue.Count > 0)
                _subtitleRemainingMs -= elapsedMs;
        }

        public void AdvanceFieldSubtitles(float dtSeconds)
        {
            if (dtSeconds <= 0f) return;
            AdvanceFieldSubtitlesMs(Mathf.RoundToInt(dtSeconds * 1000f));
        }

        public void UpdateInputReleaseGate(bool skipHeld, bool attackHeld, bool interactHeld, bool finisherHeld = false)
        {
            if (!AwaitInputRelease)
                return;
            if (!skipHeld && !attackHeld && !interactHeld && !finisherHeld)
                AwaitInputRelease = false;
        }

        public void ReleaseAllKeys()
        {
            AwaitInputRelease = false;
            _awaitSkipReleaseOnCutsceneEntry = false;
        }

        public void ArmInputDebounce()
        {
            AwaitInputRelease = true;
        }

        public bool VisitSpot(string spotId)
        {
            if (IsCutscenePlaying)
                return false;

            if (!string.IsNullOrEmpty(spotId) && UpperFloorLocked)
            {
                if (Catalog.Spots.TryGetValue(spotId, out ShizilouSpotRow targetSpot) &&
                    targetSpot.floor.StartsWith("2F", StringComparison.Ordinal))
                {
                    return false;
                }
            }

            if (CurrentSpot == spotId)
                return true;

            CurrentSpot = spotId;
            if (Catalog.Contract.subtitle.cancel_on_spot_exit)
                ClearFieldSubtitles();

            if (!string.IsNullOrEmpty(spotId) && Catalog.Spots.TryGetValue(spotId, out ShizilouSpotRow spot))
            {
                FloorLayer = spot.floor;
                if (spotId == "spot.SZ02_lobby_stairs" && Loadout.HasLongWeaponToStow)
                    LongWeaponStowed = true;

                foreach (ShizilouEventRow ev in Catalog.Contract.events)
                {
                    if (ev.spot == spotId && ev.trigger == "enter")
                        FireImmediate(ev.id, "enter");
                }
            }
            return true;
        }

        public string GetActiveInteractPrompt()
        {
            if (IsCutscenePlaying || string.IsNullOrEmpty(CurrentSpot))
                return null;

            foreach (ShizilouEventRow ev in Catalog.Contract.events)
            {
                if (ev.spot == CurrentSpot && ev.trigger == "interact" && IsAllowed(ev))
                    return ev.prompt;
            }
            return null;
        }

        public ShizilouEventResult? TryInteract()
        {
            if (IsCutscenePlaying || AwaitInputRelease || string.IsNullOrEmpty(CurrentSpot))
                return null;

            foreach (ShizilouEventRow ev in Catalog.Contract.events)
            {
                if (ev.spot == CurrentSpot && ev.trigger == "interact" && IsAllowed(ev))
                    return FireImmediate(ev.id, "interact");
            }
            return null;
        }

        public ShizilouEventResult? FireImmediate(string eventId, string trigger, string signal = null, float? instantSkipAtSec = null)
        {
            if (AwaitInputRelease && (trigger == "interact" || trigger == "combat_signal" || trigger == "finisher"))
                return null;
            if (!Catalog.Events.TryGetValue(eventId, out ShizilouEventRow ev))
                return null;
            if (ev.spot != CurrentSpot || ev.trigger != trigger || !IsAllowed(ev))
                return null;
            if (trigger == "combat_signal" && ev.signal != signal)
                return null;

            if (trigger == "cutscene")
            {
                ShizilouCutsceneRow cut = Catalog.Cutscenes[ev.cutscene];
                if (instantSkipAtSec.HasValue && (instantSkipAtSec.Value < 0f || instantSkipAtSec.Value >= cut.duration_sec))
                    throw new ArgumentOutOfRangeException(nameof(instantSkipAtSec), "跳过秒数必须在过场总时长范围内");

                ClearFieldSubtitles();
                ShizilouEventResult result = ApplyEffects(ev);
                CommitCutsceneEndState(cut);
                AwaitInputRelease = instantSkipAtSec.HasValue;
                return result;
            }

            ShizilouEventResult res = ApplyEffects(ev);
            EnqueueFieldLines(ev.lines, ev.priority);
            return res;
        }

        public bool BeginCutscene(string eventId, bool skipHeldAtStart = false)
        {
            if (IsCutscenePlaying || !Catalog.Events.TryGetValue(eventId, out ShizilouEventRow ev))
                return false;
            if (ev.trigger != "cutscene" || ev.spot != CurrentSpot || !IsAllowed(ev))
                return false;

            ClearFieldSubtitles();
            SetDangerOrFinisherWindow(false);
            ActiveCutsceneId = ev.cutscene;
            ActiveCutsceneTime = 0f;
            _activeCutsceneEventId = eventId;
            _awaitSkipReleaseOnCutsceneEntry = skipHeldAtStart;
            if (skipHeldAtStart)
                AwaitInputRelease = true;
            return true;
        }

        /// <summary>
        /// Steps an active real-time cutscene. Returns non-null event result on the frame it finishes or is skipped.
        /// </summary>
        public ShizilouEventResult? StepCutscene(
            float dtSeconds,
            bool skipPressed,
            bool skipHeld = false,
            bool attackHeld = false,
            bool interactHeld = false)
        {
            if (!IsCutscenePlaying)
                return null;

            if (_awaitSkipReleaseOnCutsceneEntry && !skipHeld)
                _awaitSkipReleaseOnCutsceneEntry = false;

            bool shouldSkip = skipPressed && !_awaitSkipReleaseOnCutsceneEntry;
            ShizilouCutsceneRow cut = Catalog.Cutscenes[ActiveCutsceneId];

            if (!shouldSkip)
            {
                ActiveCutsceneTime += Mathf.Max(0f, dtSeconds);
                ApplyProgressiveCutsceneMilestones(cut.id, ActiveCutsceneTime);
                if (ActiveCutsceneTime < cut.duration_sec)
                    return null;
            }

            ShizilouEventRow ev = Catalog.Events[_activeCutsceneEventId];
            ActiveCutsceneId = null;
            ActiveCutsceneTime = 0f;
            _activeCutsceneEventId = null;
            _awaitSkipReleaseOnCutsceneEntry = false;

            ShizilouEventResult result = ApplyEffects(ev);
            CommitCutsceneEndState(cut);

            if (cut.end_state != null && cut.end_state.debounce_release_required &&
                (shouldSkip || skipHeld || attackHeld || interactHeld))
            {
                AwaitInputRelease = true;
            }

            return result;
        }

        public string RetryLatestCheckpoint()
        {
            ClearFieldSubtitles();
            DangerOrFinisherActive = false;
            ActiveCutsceneId = null;
            ActiveCutsceneTime = 0f;
            _activeCutsceneEventId = null;

            ShizilouCheckpointRow cp;
            if (_checkpoints.Contains("checkpoint.shizilou_street"))
            {
                cp = Catalog.Checkpoints["checkpoint.shizilou_street"];
                CommitCutsceneEndState(Catalog.Cutscenes["cutscene.break_window"]);
            }
            else if (_checkpoints.Contains("checkpoint.shizilou_2f"))
            {
                cp = Catalog.Checkpoints["checkpoint.shizilou_2f"];
                CommitCutsceneEndState(Catalog.Cutscenes["cutscene.window_table"]);
                UpperFloorLocked = false;
            }
            else
            {
                throw new InvalidOperationException("尚未到达任何检查点，无法执行检查点重试");
            }

            if (cp.reset_transient_flags != null)
            {
                for (int i = 0; i < cp.reset_transient_flags.Length; i++)
                    _flags.Remove(cp.reset_transient_flags[i]);
            }

            CurrentSpot = cp.spot;
            FloorLayer = cp.floor_layer;

            if (cp.id == "checkpoint.shizilou_street")
                FireImmediate("event.sz04_p2_retry_bark", "combat_retry");
            else
                FireImmediate("event.sz03_p1_start", "combat_start");

            return cp.id;
        }

        public void JumpToCheckpointForTuning(string checkpointId)
        {
            ClearFieldSubtitles();
            DangerOrFinisherActive = false;
            ActiveCutsceneId = null;
            ActiveCutsceneTime = 0f;
            _activeCutsceneEventId = null;
            AwaitInputRelease = false;

            _flags.Add("flag.shizilou_entered");
            _flags.Add("flag.lobby_entered");
            if (Loadout.HasLongWeaponToStow)
                LongWeaponStowed = true;

            if (checkpointId == "checkpoint.shizilou_2f")
            {
                _flags.Remove("flag.p1_threshold_broken");
                _flags.Remove("flag.cutscene_window_done");
                _flags.Remove("flag.p2_finisher_confirmed");
                _flags.Remove("flag.cutscene_ending_done");
                _checkpoints.Remove("checkpoint.shizilou_street");
                _flags.Add("flag.cutscene_table_done");
                _checkpoints.Add("checkpoint.shizilou_2f");

                UpperFloorLocked = false;
                WindowFrameState = "open_intact";
                AwningMatState = "intact";
                StreetBarriersState = "open";
                PetitionPaperState = "dropped_by_window";
                OfficerBadgeState = "worn_on_waist";
                CangueLocked = false;
                TitleCardVisible = false;
                BailiffsArrived = false;
                CommitCutsceneEndState(Catalog.Cutscenes["cutscene.window_table"]);
                RetryLatestCheckpoint();
            }
            else if (checkpointId == "checkpoint.shizilou_street")
            {
                _flags.Remove("flag.p2_finisher_confirmed");
                _flags.Remove("flag.cutscene_ending_done");
                _flags.Remove("flag.p2_retried_once");
                _flags.Add("flag.cutscene_table_done");
                _flags.Add("flag.p1_threshold_broken");
                _flags.Add("flag.cutscene_window_done");
                _checkpoints.Add("checkpoint.shizilou_2f");
                _checkpoints.Add("checkpoint.shizilou_street");

                OfficerBadgeState = "worn_on_waist";
                CangueLocked = false;
                TitleCardVisible = false;
                BailiffsArrived = false;
                CommitCutsceneEndState(Catalog.Cutscenes["cutscene.window_table"]);
                CommitCutsceneEndState(Catalog.Cutscenes["cutscene.break_window"]);
                foreach (string f in Catalog.Checkpoints["checkpoint.shizilou_street"].reset_transient_flags)
                    _flags.Remove(f);
                FireImmediate("event.sz04_p2_start", "combat_start");
            }
        }

        public ShizilouStateSnapshot CaptureSnapshot()
        {
            return new ShizilouStateSnapshot
            {
                Spot = CurrentSpot,
                FloorLayer = FloorLayer,
                UpperFloorLocked = UpperFloorLocked,
                LongWeaponStowed = LongWeaponStowed,
                HeroWeaponState = HeroWeaponState,
                BossWeaponState = BossWeaponState,
                MainTableState = MainTableState,
                StairGateState = StairGateState,
                WindowFrameState = WindowFrameState,
                AwningMatState = AwningMatState,
                StreetBarriersState = StreetBarriersState,
                PetitionPaperState = PetitionPaperState,
                OfficerBadgeState = OfficerBadgeState,
                CangueLocked = CangueLocked,
                TitleCardVisible = TitleCardVisible,
                HeroSpawnPosition = CommittedHeroPosition,
                BossSpawnPosition = CommittedBossPosition,
                Flags = _flags.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                Checkpoints = _checkpoints.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                Rewards = _rewards.OrderBy(x => x, StringComparer.Ordinal).ToArray()
            };
        }

        private void ApplyProgressiveCutsceneMilestones(string cutsceneId, float t)
        {
            switch (cutsceneId)
            {
                case "cutscene.window_table":
                    if (t >= 22f)
                    {
                        MainTableState = "overturned";
                        StairGateState = "closed_locked";
                        GuestsFled = true;
                    }
                    if (t >= 25f) BossWeaponState = "twin_blades_drawn";
                    if (t >= 26f)
                    {
                        HeroWeaponState = "short_blade_drawn";
                        PetitionPaperState = "dropped_by_window";
                    }
                    break;

                case "cutscene.break_window":
                    if (t >= 2f) WindowFrameState = "shattered";
                    if (t >= 5f) AwningMatState = "collapsed";
                    if (t >= 9f) StreetBarriersState = "closed";
                    if (t >= 12f)
                    {
                        UpperFloorLocked = true;
                        FloorLayer = "1F_street_arena";
                    }
                    break;

                case "cutscene.blood_debt_paid":
                    if (t >= 8f)
                    {
                        HeroWeaponState = "sheathed";
                        PetitionPaperState = "pocketed";
                    }
                    if (t >= 19f) BailiffsArrived = true;
                    if (t >= 26f) OfficerBadgeState = "placed_on_bench";
                    if (t >= 30f)
                    {
                        CangueLocked = true;
                        HeroWeaponState = "sheathed_sealed";
                    }
                    if (t >= 32f) TitleCardVisible = true;
                    break;
            }
        }

        public void CommitCutsceneEndState(ShizilouCutsceneRow cutscene)
        {
            if (cutscene == null) throw new ArgumentNullException(nameof(cutscene));
            ShizilouCutsceneEndState end = cutscene.end_state;
            CurrentSpot = cutscene.end_spot;
            if (end == null) return;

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
            if (!string.IsNullOrEmpty(end.petition_paper))
                PetitionPaperState = end.petition_paper;
            if (!string.IsNullOrEmpty(end.officer_badge))
                OfficerBadgeState = end.officer_badge;
            if (end.cangue_state == "locked_on_wrists")
                CangueLocked = true;
            if (!string.IsNullOrEmpty(end.chapter_title_card))
                TitleCardVisible = true;

            switch (cutscene.id)
            {
                case "cutscene.window_table":
                    GuestsFled = true;
                    PetitionPaperState = "dropped_by_window";
                    CommittedHeroPosition = P1HeroStart;
                    CommittedBossPosition = P1BossStart;
                    break;
                case "cutscene.break_window":
                    GuestsFled = true;
                    MainTableState = "overturned";
                    StairGateState = "closed_locked";
                    CommittedHeroPosition = P2HeroStart;
                    CommittedBossPosition = P2BossStart;
                    break;
                case "cutscene.blood_debt_paid":
                    BailiffsArrived = true;
                    CommittedHeroPosition = Sz05HeroEnd;
                    CommittedBossPosition = Sz05BossFallen;
                    break;
            }
        }

        private ShizilouEventResult ApplyEffects(ShizilouEventRow ev)
        {
            var newFlags = new List<string>();
            var newCps = new List<string>();
            var newRewards = new List<string>();

            if (ev.effects != null)
            {
                if (ev.effects.flags != null)
                {
                    foreach (string f in ev.effects.flags)
                        if (_flags.Add(f)) newFlags.Add(f);
                }
                if (ev.effects.checkpoints != null)
                {
                    foreach (string cp in ev.effects.checkpoints)
                        if (_checkpoints.Add(cp)) newCps.Add(cp);
                }
                if (ev.effects.rewards != null)
                {
                    foreach (string r in ev.effects.rewards)
                        if (_rewards.Add(r)) newRewards.Add(r);
                }
            }

            return new ShizilouEventResult(ev.id, newFlags, newCps, newRewards);
        }
    }
}

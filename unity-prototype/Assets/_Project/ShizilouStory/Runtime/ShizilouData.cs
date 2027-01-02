using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Xingzhe.ShizilouStory
{
    [Serializable]
    public class ShizilouRow
    {
        public string id;
    }

    [Serializable]
    public class ShizilouCondition : ShizilouRow
    {
        public string[] requires;
        public string[] requires_any;
        public string[] unless;
    }

    [Serializable]
    public sealed class ShizilouMainlinePrerequisite
    {
        public string upstream_quest;
        public string upstream_reward;
        public string mapped_fact;
        public string optional_cake_flag;
        public string legacy_cake_alias;
    }

    [Serializable]
    public sealed class ShizilouLoadout
    {
        public string armor;
        public string[] weapons;
        public int gourd_capacity;
        public int gourd_heal_per_sip;
        public string[] unlocked_moves;

        public ShizilouLoadout Clone() => new ShizilouLoadout
        {
            armor = armor,
            weapons = weapons != null ? (string[])weapons.Clone() : Array.Empty<string>(),
            gourd_capacity = gourd_capacity,
            gourd_heal_per_sip = gourd_heal_per_sip,
            unlocked_moves = unlocked_moves != null ? (string[])unlocked_moves.Clone() : Array.Empty<string>()
        };
    }

    [Serializable]
    public sealed class ShizilouPreviewPrerequisite
    {
        public string mode_id;
        public string mapped_fact;
        public bool isolates_formal_save;
        public ShizilouLoadout default_loadout;
    }

    [Serializable]
    public sealed class ShizilouPrerequisites
    {
        public ShizilouMainlinePrerequisite mainline;
        public ShizilouPreviewPrerequisite preview_default;
    }

    [Serializable]
    public sealed class ShizilouPriorityRanks
    {
        public int ambient;
        public int narrative;
        public int combat_cue;
        public int cutscene;

        public int RankOf(string priorityName) => priorityName switch
        {
            "ambient" => ambient,
            "narrative" => narrative,
            "combat_cue" => combat_cue,
            "cutscene" => cutscene,
            _ => throw new ArgumentException($"未知字幕优先级: {priorityName}", nameof(priorityName))
        };
    }

    [Serializable]
    public sealed class ShizilouSubtitleSpec
    {
        public string position;
        public int max_lines;
        public int max_text_chars;
        public int min_duration_ms;
        public int max_duration_ms;
        public string advance;
        public bool cancel_on_spot_exit;
        public bool blocks_input;
        public bool suppress_during_danger_or_finisher;
        public bool cutscene;
        public ShizilouPriorityRanks priority_ranks;
    }

    [Serializable]
    public sealed class ShizilouFact : ShizilouRow
    {
        public string upstream_id;
        public string source;
    }

    [Serializable]
    public sealed class ShizilouFlag : ShizilouRow
    {
        public string meaning;
    }

    [Serializable]
    public sealed class ShizilouGate : ShizilouCondition
    {
    }

    [Serializable]
    public sealed class ShizilouSpot : ShizilouRow
    {
        public string code;
        public string name;
        public string floor;
        public bool optional;
        public string anchor;
    }

    [Serializable]
    public sealed class ShizilouCheckpoint : ShizilouRow
    {
        public string code;
        public string spot;
        public string floor_layer;
        public bool locks_upper_floor;
        public string[] reset_transient_flags;
        public string rule;
    }

    [Serializable]
    public sealed class ShizilouSpeaker : ShizilouRow
    {
        public string name;
    }

    [Serializable]
    public sealed class ShizilouCutsceneEndState
    {
        public string floor_layer;
        public string upper_floor_collision;
        public string window_frame;
        public string awning_mat;
        public string street_barriers;
        public string hero_weapon;
        public string boss_weapon;
        public string main_table;
        public string stair_gate;
        public string camera_mode;
        public string petition_paper;
        public string officer_badge;
        public string cangue_state;
        public string chapter_title_card;
        public bool debounce_release_required;
    }

    [Serializable]
    public sealed class ShizilouCutsceneSpec : ShizilouRow
    {
        public string title;
        public int duration_sec;
        public int fps;
        public string srt_file;
        public string storyboard_doc;
        public string trigger_spot;
        public string end_spot;
        public string writes_checkpoint;
        public ShizilouCutsceneEndState end_state;
    }

    [Serializable]
    public sealed class ShizilouReward : ShizilouRow
    {
        public string kind;
        public string name;
        public int chapter_completed;
        public string unlock_move_proposal;
        public string unlock_move_title;
        public bool gourd_upgrade_attempt;
        public string next_chapter_id;
        public string handoff_summary;
    }

    [Serializable]
    public sealed class ShizilouLine : ShizilouRow
    {
        public string speaker;
        public string text;
        public int duration_ms;
    }

    [Serializable]
    public sealed class ShizilouEffects
    {
        public string[] flags;
        public string[] checkpoints;
        public string[] rewards;
    }

    [Serializable]
    public sealed class ShizilouEvent : ShizilouCondition
    {
        public string spot;
        public string trigger;
        public string prompt;
        public string signal;
        public string cutscene;
        public string priority;
        public string[] lines;
        public ShizilouEffects effects;
    }

    [Serializable]
    public sealed class ShizilouObjective : ShizilouCondition
    {
        public string text;
    }

    [Serializable]
    public sealed class ShizilouData
    {
        public const string ResourceName = "ShizilouStory/点位与对白";
        public const string ExpectedChapterId = "chapter.2.shizilou";
        public const string ExpectedQuestId = "quest.shizilou_blood_debt";
        public const string ExpectedTaskId = "task_3789491a7ee7";
        public const string ClearRewardId = "reward.chapter2_shizilou_clear";
        public const string Checkpoint2FId = "checkpoint.shizilou_2f";
        public const string CheckpointStreetId = "checkpoint.shizilou_street";
        public const string CutsceneWindowTableId = "cutscene.window_table";
        public const string CutsceneBreakWindowId = "cutscene.break_window";
        public const string CutsceneBloodDebtPaidId = "cutscene.blood_debt_paid";

        public int schema_version;
        public string task_id;
        public string chapterId;
        public int chapter_number;
        public string quest_id;
        public string title;
        public string adaptation;
        public ShizilouPrerequisites prerequisites;
        public ShizilouSubtitleSpec subtitle;
        public ShizilouFact[] facts;
        public ShizilouFlag[] flags;
        public ShizilouGate[] gates;
        public ShizilouSpot[] spots;
        public ShizilouCheckpoint[] checkpoints;
        public ShizilouSpeaker[] speakers;
        public ShizilouCutsceneSpec[] cutscenes;
        public ShizilouReward[] rewards;
        public ShizilouLine[] dialogue;
        public ShizilouEvent[] events;
        public ShizilouObjective[] objectives;

        public static ShizilouData Load()
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            if (!asset)
                throw new InvalidOperationException($"缺少狮子楼剧情数据资源 {ResourceName}");
            return FromJson(asset.text);
        }

        public static ShizilouData FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new InvalidOperationException("狮子楼剧情 JSON 为空");

            var data = JsonUtility.FromJson<ShizilouData>(json);
            if (data == null ||
                data.schema_version != 1 ||
                data.chapter_number != 2 ||
                data.chapterId != ExpectedChapterId ||
                data.quest_id != ExpectedQuestId ||
                data.task_id != ExpectedTaskId)
            {
                throw new InvalidOperationException("狮子楼剧情数据版本、章节 ID 或任务 ID 不符");
            }
            return data;
        }

        public IReadOnlyList<string> CollectAllUniqueIds()
        {
            var ids = new List<string>(96) { task_id, chapterId, quest_id };
            AppendRowIds(ids, facts);
            AppendRowIds(ids, flags);
            AppendRowIds(ids, gates);
            AppendRowIds(ids, spots);
            AppendRowIds(ids, checkpoints);
            AppendRowIds(ids, speakers);
            AppendRowIds(ids, cutscenes);
            AppendRowIds(ids, rewards);
            AppendRowIds(ids, dialogue);
            AppendRowIds(ids, events);
            AppendRowIds(ids, objectives);
            return ids;
        }

        static void AppendRowIds<T>(List<string> target, T[] rows) where T : ShizilouRow
        {
            if (rows == null) return;
            for (int i = 0; i < rows.Length; i++)
                target.Add(rows[i].id);
        }
    }

    public sealed class ShizilouCatalog
    {
        public ShizilouData Data { get; }
        public IReadOnlyDictionary<string, ShizilouFact> Facts { get; }
        public IReadOnlyDictionary<string, ShizilouFlag> Flags { get; }
        public IReadOnlyDictionary<string, ShizilouGate> Gates { get; }
        public IReadOnlyDictionary<string, ShizilouSpot> Spots { get; }
        public IReadOnlyDictionary<string, ShizilouCheckpoint> Checkpoints { get; }
        public IReadOnlyDictionary<string, ShizilouSpeaker> Speakers { get; }
        public IReadOnlyDictionary<string, string> SpeakerNames { get; }
        public IReadOnlyDictionary<string, ShizilouCutsceneSpec> Cutscenes { get; }
        public IReadOnlyDictionary<string, ShizilouReward> Rewards { get; }
        public IReadOnlyDictionary<string, ShizilouLine> Lines { get; }
        public IReadOnlyDictionary<string, ShizilouEvent> EventsById { get; }
        public ILookup<string, ShizilouEvent> EventsBySpot { get; }
        public IReadOnlyDictionary<string, SrtTimeline> CutsceneTimelines { get; }

        public ShizilouCatalog(ShizilouData data, bool loadSrtTimelines = true)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            Facts = data.facts.ToDictionary(item => item.id, StringComparer.Ordinal);
            Flags = data.flags.ToDictionary(item => item.id, StringComparer.Ordinal);
            Gates = data.gates.ToDictionary(item => item.id, StringComparer.Ordinal);
            Spots = data.spots.ToDictionary(item => item.id, StringComparer.Ordinal);
            Checkpoints = data.checkpoints.ToDictionary(item => item.id, StringComparer.Ordinal);
            Speakers = data.speakers.ToDictionary(item => item.id, StringComparer.Ordinal);
            SpeakerNames = data.speakers.ToDictionary(item => item.id, item => item.name, StringComparer.Ordinal);
            Cutscenes = data.cutscenes.ToDictionary(item => item.id, StringComparer.Ordinal);
            Rewards = data.rewards.ToDictionary(item => item.id, StringComparer.Ordinal);
            Lines = data.dialogue.ToDictionary(item => item.id, StringComparer.Ordinal);
            EventsById = data.events.ToDictionary(item => item.id, StringComparer.Ordinal);
            EventsBySpot = data.events.ToLookup(item => item.spot, StringComparer.Ordinal);

            var timelines = new Dictionary<string, SrtTimeline>(StringComparer.Ordinal);
            if (loadSrtTimelines)
            {
                var speakerNameSet = new HashSet<string>(SpeakerNames.Values, StringComparer.Ordinal);
                foreach (var cut in data.cutscenes)
                {
                    timelines[cut.id] = SrtParser.LoadResource(cut.srt_file, cut.duration_sec, speakerNameSet);
                }
            }
            CutsceneTimelines = timelines;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Xingzhe.Shizilou
{
    [Serializable]
    public class ShizilouIdRow
    {
        public string id;
    }

    [Serializable]
    public sealed class ShizilouMainlinePrereq
    {
        public string upstream_quest;
        public string upstream_reward;
        public string mapped_fact;
        public string optional_cake_flag;
        public string legacy_cake_alias;
    }

    [Serializable]
    public sealed class ShizilouDefaultLoadout
    {
        public string armor;
        public string[] weapons;
        public int gourd_capacity;
        public int gourd_heal_per_sip;
        public string[] unlocked_moves;
    }

    [Serializable]
    public sealed class ShizilouPreviewPrereq
    {
        public string mode_id;
        public string mapped_fact;
        public bool isolates_formal_save;
        public ShizilouDefaultLoadout default_loadout;
    }

    [Serializable]
    public sealed class ShizilouPrerequisites
    {
        public ShizilouMainlinePrereq mainline;
        public ShizilouPreviewPrereq preview_default;
    }

    [Serializable]
    public sealed class ShizilouPriorityRanks
    {
        public int ambient;
        public int narrative;
        public int combat_cue;
        public int cutscene;

        public int RankOf(string priorityName)
        {
            switch (priorityName)
            {
                case "ambient": return ambient;
                case "narrative": return narrative;
                case "combat_cue": return combat_cue;
                case "cutscene": return cutscene;
                default: throw new ArgumentException($"未知字幕优先级: {priorityName}", nameof(priorityName));
            }
        }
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
    public sealed class ShizilouFactRow : ShizilouIdRow
    {
        public string upstream_id;
        public string source;
    }

    [Serializable]
    public sealed class ShizilouFlagRow : ShizilouIdRow
    {
        public string meaning;
    }

    [Serializable]
    public class ShizilouConditionRow : ShizilouIdRow
    {
        public string[] requires;
        public string[] requires_any;
        public string[] unless;
    }

    [Serializable]
    public sealed class ShizilouSpotRow : ShizilouIdRow
    {
        public string code;
        public string name;
        public string floor;
        public bool optional;
        public string anchor;
    }

    [Serializable]
    public sealed class ShizilouCheckpointRow : ShizilouIdRow
    {
        public string code;
        public string spot;
        public string floor_layer;
        public bool locks_upper_floor;
        public string[] reset_transient_flags;
        public string rule;
    }

    [Serializable]
    public sealed class ShizilouSpeakerRow : ShizilouIdRow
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
    public sealed class ShizilouCutsceneRow : ShizilouIdRow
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
    public sealed class ShizilouRewardRow : ShizilouIdRow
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
    public sealed class ShizilouDialogueRow : ShizilouIdRow
    {
        public string speaker;
        public string text;
        public int duration_ms;
    }

    [Serializable]
    public sealed class ShizilouEventEffects
    {
        public string[] flags;
        public string[] checkpoints;
        public string[] rewards;
    }

    [Serializable]
    public sealed class ShizilouEventRow : ShizilouConditionRow
    {
        public string spot;
        public string trigger;
        public string prompt;
        public string signal;
        public string cutscene;
        public string priority;
        public string[] lines;
        public ShizilouEventEffects effects;
    }

    [Serializable]
    public sealed class ShizilouObjectiveRow : ShizilouConditionRow
    {
        public string text;
    }

    [Serializable]
    public sealed class ShizilouContractData
    {
        public const string JsonResourcePath = "Shizilou/点位与对白";
        public const string ExpectedChapterId = "chapter.2.shizilou";
        public const string ExpectedQuestId = "quest.shizilou_blood_debt";

        public int schema_version;
        public string task_id;
        public string chapterId;
        public int chapter_number;
        public string quest_id;
        public string title;
        public string adaptation;
        public ShizilouPrerequisites prerequisites;
        public ShizilouSubtitleSpec subtitle;
        public ShizilouFactRow[] facts;
        public ShizilouFlagRow[] flags;
        public ShizilouConditionRow[] gates;
        public ShizilouSpotRow[] spots;
        public ShizilouCheckpointRow[] checkpoints;
        public ShizilouSpeakerRow[] speakers;
        public ShizilouCutsceneRow[] cutscenes;
        public ShizilouRewardRow[] rewards;
        public ShizilouDialogueRow[] dialogue;
        public ShizilouEventRow[] events;
        public ShizilouObjectiveRow[] objectives;
    }

    public readonly struct ShizilouSrtCue : IEquatable<ShizilouSrtCue>
    {
        public int Index { get; }
        public int StartMs { get; }
        public int EndMs { get; }
        public string Speaker { get; }
        public string Text { get; }
        public string Formatted => string.IsNullOrEmpty(Speaker) ? Text : $"{Speaker}：{Text}";

        public ShizilouSrtCue(int index, int startMs, int endMs, string speaker, string text)
        {
            Index = index;
            StartMs = startMs;
            EndMs = endMs;
            Speaker = speaker;
            Text = text;
        }

        public bool Equals(ShizilouSrtCue other) =>
            Index == other.Index && StartMs == other.StartMs && EndMs == other.EndMs &&
            Speaker == other.Speaker && Text == other.Text;
    }

    public static class ShizilouSrtParser
    {
        private static readonly Regex TimestampRegex = new Regex(
            @"^(\d{2}):(\d{2}):(\d{2}),(\d{3})\s*-->\s*(\d{2}):(\d{2}):(\d{2}),(\d{3})$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static IReadOnlyList<ShizilouSrtCue> Parse(string rawText, int maxDurationSec, ISet<string> allowedSpeakers = null)
        {
            if (string.IsNullOrWhiteSpace(rawText))
                throw new InvalidDataException("SRT 字幕内容为空");

            string normalized = rawText.Replace("\r\n", "\n").Trim('\n');
            string[] blocks = Regex.Split(normalized, @"\n{2,}");
            var result = new List<ShizilouSrtCue>(blocks.Length);
            int prevEndMs = 0;
            int maxDurationMs = maxDurationSec * 1000;

            for (int i = 0; i < blocks.Length; i++)
            {
                int expectedIndex = i + 1;
                string[] lines = blocks[i].Split('\n');
                if (lines.Length < 3)
                    throw new InvalidDataException($"SRT 第 {expectedIndex} 条结构不完整");

                if (!int.TryParse(lines[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int idx) || idx != expectedIndex)
                    throw new InvalidDataException($"SRT 序号不连续: 期望 {expectedIndex}，实际 {lines[0]}");

                Match tsMatch = TimestampRegex.Match(lines[1].Trim());
                if (!tsMatch.Success)
                    throw new InvalidDataException($"SRT 第 {idx} 条时间戳格式非法: {lines[1]}");

                int startMs = ParseMs(tsMatch, 1);
                int endMs = ParseMs(tsMatch, 5);
                if (startMs < 0 || startMs >= endMs || startMs < prevEndMs || endMs > maxDurationMs)
                    throw new InvalidDataException($"SRT 第 {idx} 条时间轴越界或重叠 ({startMs} -> {endMs}, max={maxDurationMs})");

                var contentBuilder = new StringBuilder();
                for (int lineIdx = 2; lineIdx < lines.Length; lineIdx++)
                {
                    string trimmed = lines[lineIdx].Trim();
                    if (string.IsNullOrEmpty(trimmed))
                        throw new InvalidDataException($"SRT 第 {idx} 条包含空字幕行");
                    if (contentBuilder.Length > 0) contentBuilder.Append(' ');
                    contentBuilder.Append(trimmed);
                }

                string joined = contentBuilder.ToString();
                int colon = joined.IndexOf('：');
                if (colon <= 0 || colon >= joined.Length - 1)
                    throw new InvalidDataException($"SRT 第 {idx} 条缺少『说话人：台词』分隔符: {joined}");

                string speaker = joined.Substring(0, colon);
                string utterance = joined.Substring(colon + 1);
                if (allowedSpeakers != null && !allowedSpeakers.Contains(speaker))
                    throw new InvalidDataException($"SRT 第 {idx} 条说话人未声明: {speaker}");

                prevEndMs = endMs;
                result.Add(new ShizilouSrtCue(idx, startMs, endMs, speaker, utterance));
            }

            return result;
        }

        public static ShizilouSrtCue? FindActiveCue(IReadOnlyList<ShizilouSrtCue> cues, float elapsedSeconds)
        {
            if (cues == null || cues.Count == 0 || elapsedSeconds < 0f)
                return null;
            int ms = Mathf.FloorToInt(elapsedSeconds * 1000f + 0.01f);
            for (int i = 0; i < cues.Count; i++)
            {
                ShizilouSrtCue cue = cues[i];
                if (ms >= cue.StartMs && ms <= cue.EndMs)
                    return cue;
            }
            return null;
        }

        private static int ParseMs(Match match, int startGroup)
        {
            int h = int.Parse(match.Groups[startGroup].Value, CultureInfo.InvariantCulture);
            int m = int.Parse(match.Groups[startGroup + 1].Value, CultureInfo.InvariantCulture);
            int s = int.Parse(match.Groups[startGroup + 2].Value, CultureInfo.InvariantCulture);
            int ms = int.Parse(match.Groups[startGroup + 3].Value, CultureInfo.InvariantCulture);
            if (m >= 60 || s >= 60 || ms >= 1000)
                throw new InvalidDataException("SRT 时间戳分秒越界");
            return ((h * 3600) + (m * 60) + s) * 1000 + ms;
        }
    }

    public sealed class ShizilouCatalog
    {
        public ShizilouContractData Contract { get; }
        public IReadOnlyDictionary<string, ShizilouFactRow> Facts { get; }
        public IReadOnlyDictionary<string, ShizilouFlagRow> Flags { get; }
        public IReadOnlyDictionary<string, ShizilouConditionRow> Gates { get; }
        public IReadOnlyDictionary<string, ShizilouSpotRow> Spots { get; }
        public IReadOnlyDictionary<string, ShizilouCheckpointRow> Checkpoints { get; }
        public IReadOnlyDictionary<string, ShizilouSpeakerRow> Speakers { get; }
        public IReadOnlyDictionary<string, ShizilouCutsceneRow> Cutscenes { get; }
        public IReadOnlyDictionary<string, ShizilouRewardRow> Rewards { get; }
        public IReadOnlyDictionary<string, ShizilouDialogueRow> Dialogue { get; }
        public IReadOnlyDictionary<string, ShizilouEventRow> Events { get; }
        public IReadOnlyList<ShizilouObjectiveRow> Objectives { get; }
        public IReadOnlyDictionary<string, IReadOnlyList<ShizilouSrtCue>> SrtByCutscene { get; }

        public ShizilouCatalog(ShizilouContractData contract, IDictionary<string, string> rawSrtsByFile)
        {
            Contract = contract ?? throw new ArgumentNullException(nameof(contract));
            if (contract.schema_version != 1 ||
                contract.chapterId != ShizilouContractData.ExpectedChapterId ||
                contract.quest_id != ShizilouContractData.ExpectedQuestId)
            {
                throw new InvalidDataException("狮子楼点位与对白 JSON 版本或章节标识不匹配");
            }

            Facts = contract.facts.ToDictionary(x => x.id, StringComparer.Ordinal);
            Flags = contract.flags.ToDictionary(x => x.id, StringComparer.Ordinal);
            Gates = contract.gates.ToDictionary(x => x.id, StringComparer.Ordinal);
            Spots = contract.spots.ToDictionary(x => x.id, StringComparer.Ordinal);
            Checkpoints = contract.checkpoints.ToDictionary(x => x.id, StringComparer.Ordinal);
            Speakers = contract.speakers.ToDictionary(x => x.id, StringComparer.Ordinal);
            Cutscenes = contract.cutscenes.ToDictionary(x => x.id, StringComparer.Ordinal);
            Rewards = contract.rewards.ToDictionary(x => x.id, StringComparer.Ordinal);
            Dialogue = contract.dialogue.ToDictionary(x => x.id, StringComparer.Ordinal);
            Events = contract.events.ToDictionary(x => x.id, StringComparer.Ordinal);
            Objectives = contract.objectives;

            var allowedSpeakerNames = new HashSet<string>(contract.speakers.Select(s => s.name), StringComparer.Ordinal);
            var srts = new Dictionary<string, IReadOnlyList<ShizilouSrtCue>>(StringComparer.Ordinal);
            foreach (ShizilouCutsceneRow cut in contract.cutscenes)
            {
                if (rawSrtsByFile == null || !rawSrtsByFile.TryGetValue(cut.srt_file, out string srtText))
                    throw new InvalidDataException($"缺少过场字幕文件: {cut.srt_file}");
                srts[cut.id] = ShizilouSrtParser.Parse(srtText, cut.duration_sec, allowedSpeakerNames);
            }
            SrtByCutscene = srts;
        }

        public string SpeakerName(string speakerId) =>
            Speakers.TryGetValue(speakerId, out ShizilouSpeakerRow row) ? row.name : speakerId;

        public ShizilouSrtCue? GetCutsceneCue(string cutsceneId, float elapsedSeconds) =>
            SrtByCutscene.TryGetValue(cutsceneId, out IReadOnlyList<ShizilouSrtCue> cues)
                ? ShizilouSrtParser.FindActiveCue(cues, elapsedSeconds)
                : null;

        public static ShizilouCatalog LoadDefault()
        {
            string json = LoadTextResourceOrDocs(ShizilouContractData.JsonResourcePath, "点位与对白.json");
            var contract = JsonUtility.FromJson<ShizilouContractData>(json);
            if (contract == null || contract.cutscenes == null)
                throw new InvalidOperationException("无法解析点位与对白.json");

            var srts = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (ShizilouCutsceneRow cut in contract.cutscenes)
            {
                srts[cut.srt_file] = LoadTextResourceOrDocs("Shizilou/" + cut.srt_file, cut.srt_file);
            }
            return new ShizilouCatalog(contract, srts);
        }

        public static string ResolveDocsDirectory()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            if (string.IsNullOrEmpty(projectRoot))
                return null;
            string repoRoot = Path.GetDirectoryName(projectRoot);
            if (string.IsNullOrEmpty(repoRoot))
                return null;
            string docsDir = Path.Combine(repoRoot, "docs", "狮子楼_血债还");
            return Directory.Exists(docsDir) ? docsDir : null;
        }

        private static string LoadTextResourceOrDocs(string resourcePath, string docsFilename)
        {
            TextAsset asset = Resources.Load<TextAsset>(resourcePath);
            if (asset != null && !string.IsNullOrEmpty(asset.text))
                return asset.text;

            string docsDir = ResolveDocsDirectory();
            if (!string.IsNullOrEmpty(docsDir))
            {
                string filePath = Path.Combine(docsDir, docsFilename);
                if (File.Exists(filePath))
                    return File.ReadAllText(filePath, Encoding.UTF8);
            }

            throw new FileNotFoundException($"无法从 Resources({resourcePath}) 或 docs/狮子楼_血债还/{docsFilename} 读取契约资产");
        }
    }
}

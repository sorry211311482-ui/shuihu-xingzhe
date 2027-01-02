using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Xingzhe.ShizilouStory
{
    public readonly struct SrtCue
    {
        public readonly int Index;
        public readonly int StartMs;
        public readonly int EndMs;
        public readonly string Speaker;
        public readonly string Text;
        public readonly string RawText;

        public float StartSeconds => StartMs / 1000f;
        public float EndSeconds => EndMs / 1000f;

        public SrtCue(int index, int startMs, int endMs, string speaker, string text, string rawText)
        {
            Index = index;
            StartMs = startMs;
            EndMs = endMs;
            Speaker = speaker ?? string.Empty;
            Text = text ?? string.Empty;
            RawText = rawText ?? string.Empty;
        }

        public bool ContainsMs(int timeMs) => StartMs <= timeMs && timeMs < EndMs;

        public string FormattedDisplay =>
            string.IsNullOrEmpty(Speaker) ? Text : $"{Speaker}    {Text}";
    }

    public sealed class SrtTimeline
    {
        readonly SrtCue[] cues;

        public IReadOnlyList<SrtCue> Cues => cues;
        public int Count => cues.Length;
        public int LastEndMs => cues.Length > 0 ? cues[cues.Length - 1].EndMs : 0;

        internal SrtTimeline(SrtCue[] parsedCues)
        {
            cues = parsedCues ?? Array.Empty<SrtCue>();
        }

        /// <summary>
        /// Exact millisecond cue lookup matching start &lt;= timeMs &lt; end.
        /// </summary>
        public SrtCue? EvaluateMs(int timeMs)
        {
            if (timeMs < 0 || cues.Length == 0) return null;
            int lo = 0;
            int hi = cues.Length - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                ref readonly var cue = ref cues[mid];
                if (timeMs < cue.StartMs)
                {
                    hi = mid - 1;
                }
                else if (timeMs >= cue.EndMs)
                {
                    lo = mid + 1;
                }
                else
                {
                    return cue;
                }
            }
            return null;
        }

        public SrtCue? EvaluateSeconds(float timeSeconds)
        {
            if (timeSeconds < 0f) return null;
            int ms = (int)Math.Round(timeSeconds * 1000.0, MidpointRounding.AwayFromZero);
            return EvaluateMs(ms);
        }
    }

    public static class SrtParser
    {
        public const string ResourceDirectory = "ShizilouStory";

        static readonly Regex TimestampRangePattern = new Regex(
            @"^(\d{2}):(\d{2}):(\d{2}),(\d{3})\s*-->\s*(\d{2}):(\d{2}):(\d{2}),(\d{3})$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        static readonly Regex IndexPattern = new Regex(
            @"^[1-9][0-9]*$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        static readonly Regex BlockSplitPattern = new Regex(
            @"\n{2,}",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static SrtTimeline LoadResource(string srtFileName, int? maxDurationSec = null,
            ISet<string> allowedSpeakers = null)
        {
            if (string.IsNullOrWhiteSpace(srtFileName))
                throw new ArgumentException("SRT 文件名不能为空", nameof(srtFileName));

            var stem = Path.GetFileNameWithoutExtension(srtFileName);
            var resourceKey = $"{ResourceDirectory}/{stem}";
            var asset = Resources.Load<TextAsset>(resourceKey);
            string rawText = asset != null ? asset.text : TryReadFallbackDiskFile(srtFileName);
            if (string.IsNullOrEmpty(rawText))
                throw new InvalidOperationException($"缺少狮子楼过场字幕资源 {resourceKey} ({srtFileName})");

            return Parse(rawText, maxDurationSec, allowedSpeakers, srtFileName);
        }

        static string TryReadFallbackDiskFile(string srtFileName)
        {
            var fileName = Path.GetFileName(srtFileName);
            var diskPath = Path.Combine(Application.dataPath, "_Project/ShizilouStory/Resources/ShizilouStory", fileName);
            return File.Exists(diskPath) ? File.ReadAllText(diskPath, Encoding.UTF8) : null;
        }

        public static SrtTimeline Parse(string rawContent, int? maxDurationSec = null,
            ISet<string> allowedSpeakers = null, string label = "SRT")
        {
            if (string.IsNullOrWhiteSpace(rawContent))
                throw new FormatException($"{label} 内容为空");

            var normalized = rawContent.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n').Trim('\n');
            var blocks = BlockSplitPattern.Split(normalized);
            var entries = new List<SrtCue>(blocks.Length);
            int prevEndMs = 0;
            int? maxDurationMs = maxDurationSec.HasValue ? maxDurationSec.Value * 1000 : (int?)null;

            for (int i = 0; i < blocks.Length; i++)
            {
                int expectedIndex = i + 1;
                var lines = blocks[i].Split('\n');
                if (lines.Length < 3)
                    throw new FormatException($"{label} 第 {expectedIndex} 条块结构不完整");

                var idxToken = lines[0].Trim();
                if (!IndexPattern.IsMatch(idxToken))
                    throw new FormatException($"{label} 序号格式非法: {idxToken}");

                int idx = int.Parse(idxToken, CultureInfo.InvariantCulture);
                if (idx != expectedIndex)
                    throw new FormatException($"{label} 序号不连续: 期望 {expectedIndex}，实际 {idx}");

                var tsMatch = TimestampRangePattern.Match(lines[1].Trim());
                if (!tsMatch.Success)
                    throw new FormatException($"{label} 第 {idx} 条时间戳格式非法: {lines[1]}");

                int startMs = ParseTimestampMs(
                    tsMatch.Groups[1].Value, tsMatch.Groups[2].Value, tsMatch.Groups[3].Value, tsMatch.Groups[4].Value,
                    $"{label}#{idx}.start");
                int endMs = ParseTimestampMs(
                    tsMatch.Groups[5].Value, tsMatch.Groups[6].Value, tsMatch.Groups[7].Value, tsMatch.Groups[8].Value,
                    $"{label}#{idx}.end");

                if (startMs < 0 || startMs >= endMs)
                    throw new FormatException($"{label} 第 {idx} 条时间戳倒挂或零时长 ({startMs} >= {endMs})");
                if (startMs < prevEndMs)
                    throw new FormatException($"{label} 第 {idx} 条与上一条字幕时间重叠 ({startMs} < {prevEndMs})");
                if (maxDurationMs.HasValue && endMs > maxDurationMs.Value)
                    throw new FormatException($"{label} 第 {idx} 条末时间戳超出过场总时长 {maxDurationSec.Value}s ({endMs} > {maxDurationMs.Value})");

                var contentParts = new List<string>(lines.Length - 2);
                for (int lineIdx = 2; lineIdx < lines.Length; lineIdx++)
                {
                    var trimmed = lines[lineIdx].Trim();
                    if (string.IsNullOrEmpty(trimmed))
                        throw new FormatException($"{label} 第 {idx} 条包含空字幕行");
                    contentParts.Add(trimmed);
                }

                var joined = string.Join(" ", contentParts);
                int colonIndex = joined.IndexOf('：');
                if (colonIndex <= 0)
                    throw new FormatException($"{label} 第 {idx} 条缺少『说话人：台词』分隔符");

                var speaker = joined.Substring(0, colonIndex).Trim();
                var utterance = joined.Substring(colonIndex + 1).Trim();
                if (string.IsNullOrEmpty(utterance))
                    throw new FormatException($"{label} 第 {idx} 条台词正文为空");
                if (allowedSpeakers != null && !allowedSpeakers.Contains(speaker))
                    throw new FormatException($"{label} 第 {idx} 条说话人未在 speakers 中声明: {speaker}");

                prevEndMs = endMs;
                entries.Add(new SrtCue(idx, startMs, endMs, speaker, utterance, joined));
            }

            if (entries.Count == 0)
                throw new FormatException($"{label} 未解析出任何有效字幕");

            return new SrtTimeline(entries.ToArray());
        }

        static int ParseTimestampMs(string hh, string mm, string ss, string mmm, string label)
        {
            int h = int.Parse(hh, CultureInfo.InvariantCulture);
            int m = int.Parse(mm, CultureInfo.InvariantCulture);
            int s = int.Parse(ss, CultureInfo.InvariantCulture);
            int ms = int.Parse(mmm, CultureInfo.InvariantCulture);
            if (m >= 60 || s >= 60 || ms >= 1000)
                throw new FormatException($"{label} 时间戳分秒越界");
            return ((h * 3600) + (m * 60) + s) * 1000 + ms;
        }
    }
}

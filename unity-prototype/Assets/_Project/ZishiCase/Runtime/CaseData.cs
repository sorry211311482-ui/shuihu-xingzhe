using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Xingzhe.ZishiCase
{
    [Serializable] public class CaseRow { public string id; }

    [Serializable]
    public class CaseCondition : CaseRow
    {
        public string[] requires;
        public string[] unless;
    }

    [Serializable] public sealed class CaseSpeaker : CaseRow { public string name; }
    [Serializable] public sealed class CaseObjective : CaseCondition { public string text; }

    [Serializable]
    public sealed class CaseLine : CaseRow
    {
        public string speaker;
        public string text;
        public int duration_ms;
    }

    [Serializable]
    public sealed class CaseEvidence : CaseRow
    {
        public string kind;
        public string source;
        public string claim;
        public string limits;

        public string KindLabel => kind switch
        {
            "direct_observation" => "所见",
            "hearsay" => "传闻",
            "physical" => "物证",
            _ => kind
        };
    }

    [Serializable]
    public sealed class CaseEffects
    {
        public string[] flags;
        public string[] evidence;
        public string[] rewards;
    }

    [Serializable]
    public sealed class CaseEvent : CaseCondition
    {
        public string zone;
        public string trigger;
        public string prompt;
        public string[] lines;
        public CaseEffects effects;
    }

    [Serializable]
    public sealed class CaseData
    {
        public const string ResourceName = "ZishiCase/DialogueAndEvidence";
        public const string QuestId = "quest.zishi_case";
        public int schema_version;
        public string task_id;
        public string quest_id;
        public CaseRow[] facts;
        public CaseRow[] flags;
        public CaseCondition[] gates;
        public CaseRow[] zones;
        public CaseSpeaker[] speakers;
        public CaseEvidence[] evidence;
        public CaseRow[] rewards;
        public CaseLine[] dialogue;
        public CaseEvent[] events;
        public CaseObjective[] objectives;

        public static CaseData Load()
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            if (!asset) throw new InvalidOperationException($"缺少疑案数据 {ResourceName}");
            var data = JsonUtility.FromJson<CaseData>(asset.text);
            if (data == null || data.schema_version != 1 || data.quest_id != QuestId || data.task_id != "gtask_7cc10d1a44")
                throw new InvalidOperationException("紫石街疑案数据版本或任务 ID 不符");
            return data;
        }
    }

    internal sealed class CaseCatalog
    {
        internal readonly CaseData Data;
        internal readonly Dictionary<string, CaseCondition> Gates;
        internal readonly Dictionary<string, CaseLine> Lines;
        internal readonly Dictionary<string, string> Names;
        internal readonly ILookup<string, CaseEvent> Events;

        internal CaseCatalog(CaseData data)
        {
            Data = data;
            Gates = data.gates.ToDictionary(gate => gate.id, StringComparer.Ordinal);
            Lines = data.dialogue.ToDictionary(line => line.id, StringComparer.Ordinal);
            Names = data.speakers.ToDictionary(speaker => speaker.id, speaker => speaker.name, StringComparer.Ordinal);
            Events = data.events.ToLookup(item => item.zone, StringComparer.Ordinal);
        }
    }
}

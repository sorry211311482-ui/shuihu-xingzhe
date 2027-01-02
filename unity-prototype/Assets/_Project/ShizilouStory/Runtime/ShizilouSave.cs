using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Xingzhe.Progression;

namespace Xingzhe.ShizilouStory
{
    public readonly struct ShizilouUpstreamState
    {
        public readonly bool HasLionTowerLead;
        public readonly bool CakeDelivered;
        public readonly PlayerSaveData Progression;

        public ShizilouUpstreamState(bool hasLionTowerLead, bool cakeDelivered, PlayerSaveData progression = null)
        {
            HasLionTowerLead = hasLionTowerLead;
            CakeDelivered = cakeDelivered;
            Progression = progression ?? new PlayerSaveData();
        }
    }

    [Serializable]
    internal sealed class UpstreamZishiCaseProbe
    {
        public string quest;
        public bool cake_delivered;
        public string[] rewards;
    }

    [Serializable]
    public sealed class ShizilouSavePayload
    {
        public int version = 1;
        public string quest_id = ShizilouData.ExpectedQuestId;
        public string chapterId = ShizilouData.ExpectedChapterId;
        public bool fact_lion_tower_lead;
        public bool fact_cake_delivered;
        public string[] flags = Array.Empty<string>();
        public string[] checkpoints = Array.Empty<string>();
        public string[] rewards = Array.Empty<string>();
        public bool clear_reward_applied_to_progression;
        public string unlocked_move_proposal = string.Empty;
        public int gourd_capacity_after_clear;
        public int gourd_heal_after_clear;
        public string player_save_json = string.Empty;
    }

    /// <summary>
    /// Handles read-only compatibility with upstream ZishiCase / YangguJourney progression
    /// and isolated persistence for ShizilouStory formal mainline saves.
    /// Preview (preview_default) and Practice Replay modes never touch formal save files or PlayerPrefs.
    /// </summary>
    public sealed class ShizilouSave
    {
        public const string RelativeFormalSavePath = "Library/ShizilouStory/mainline-shizilou-v1.json";
        public const string UpstreamZishiCaseRelativePath = "Library/ZishiCasePreview/progress-v1.json";
        public const string UpstreamYangguPrefsKey = "Xingzhe.Yanggu.v1";
        public const string UpstreamProgressionPrefsKey = "Xingzhe.Kuaihuolin.Progression.v1";

        public static string DefaultEditorFormalSavePath =>
            Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", RelativeFormalSavePath);

        public static string DefaultUpstreamZishiCasePath =>
            Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", UpstreamZishiCaseRelativePath);

        readonly string formalSavePath;

        public string FormalSavePath => formalSavePath;

        public ShizilouSave(string formalSavePath)
        {
            this.formalSavePath = formalSavePath;
        }

        /// <summary>
        /// Reads upstream reward.lion_tower_lead and optional cake delivery status strictly read-only.
        /// Missing cake delivery fields always default to false.
        /// </summary>
        public static ShizilouUpstreamState ReadUpstreamReadOnly(
            string upstreamZishiCaseJsonPath = null,
            string yangguJourneyRaw = null,
            string playerProgressionJson = null)
        {
            bool hasLead = false;
            bool cakeDelivered = false;

            if (!string.IsNullOrEmpty(upstreamZishiCaseJsonPath) && File.Exists(upstreamZishiCaseJsonPath))
            {
                try
                {
                    var probe = JsonUtility.FromJson<UpstreamZishiCaseProbe>(File.ReadAllText(upstreamZishiCaseJsonPath));
                    if (probe != null && probe.quest == "quest.zishi_case")
                    {
                        if (probe.rewards != null && probe.rewards.Contains("reward.lion_tower_lead", StringComparer.Ordinal))
                            hasLead = true;
                        if (probe.cake_delivered)
                            cakeDelivered = true;
                    }
                }
                catch (Exception)
                {
                    // Treat unreadable upstream preview file as absent without modifying it.
                }
            }

            var progression = string.IsNullOrEmpty(playerProgressionJson)
                ? new PlayerSaveData()
                : PlayerSaveData.FromJson(playerProgressionJson);

            if (!string.IsNullOrEmpty(yangguJourneyRaw))
            {
                var journey = YangguJourney.Load(yangguJourneyRaw, progression);
                if (journey.Delivered)
                    cakeDelivered = true;
            }

            return new ShizilouUpstreamState(hasLead, cakeDelivered, progression);
        }

        public bool TryWriteFormal(ShizilouSession session, PlayerSaveData progression = null)
        {
            if (session == null || session.IsolatesFormalSave || string.IsNullOrEmpty(formalSavePath))
                return false;

            ShizilouSavePayload existing = null;
            if (File.Exists(formalSavePath))
            {
                try
                {
                    existing = JsonUtility.FromJson<ShizilouSavePayload>(File.ReadAllText(formalSavePath));
                }
                catch (Exception)
                {
                    existing = null;
                }
            }

            var activeProgression = progression ??
                (!string.IsNullOrEmpty(existing?.player_save_json)
                    ? PlayerSaveData.FromJson(existing.player_save_json)
                    : new PlayerSaveData());

            bool alreadyAppliedClear = existing != null && existing.clear_reward_applied_to_progression;
            bool hasClearReward = session.HasReward(ShizilouData.ClearRewardId);

            if (hasClearReward && !alreadyAppliedClear)
            {
                // Ensure Chapter 1 baseline exists if starting mainline directly at Chapter 2,
                // then apply Chapter 2 completion once (unlocks wusong_blade_reversal + Gourd.TryUpgrade()).
                if (!activeProgression.Moves.IsUnlocked("wusong_iron_elbow_counter"))
                    activeProgression.CompleteChapter(1);
                activeProgression.CompleteChapter(2);
                alreadyAppliedClear = true;
            }

            var payload = session.CreateFormalSavePayload(activeProgression, alreadyAppliedClear);

            var directory = Path.GetDirectoryName(formalSavePath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var tmp = formalSavePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tmp, JsonUtility.ToJson(payload, true));
                if (File.Exists(formalSavePath))
                    File.Replace(tmp, formalSavePath, null);
                else
                    File.Move(tmp, formalSavePath);
            }
            finally
            {
                if (File.Exists(tmp))
                    File.Delete(tmp);
            }
            return true;
        }

        public bool TryLoadFormal(ShizilouData data, out ShizilouSession session, out PlayerSaveData progression, out string error)
        {
            session = null;
            progression = null;
            error = string.Empty;

            if (string.IsNullOrEmpty(formalSavePath) || !File.Exists(formalSavePath))
                return false;

            try
            {
                var payload = JsonUtility.FromJson<ShizilouSavePayload>(File.ReadAllText(formalSavePath));
                if (payload == null ||
                    payload.version != 1 ||
                    payload.quest_id != ShizilouData.ExpectedQuestId ||
                    payload.chapterId != ShizilouData.ExpectedChapterId ||
                    !ValidRowIds(payload.flags, data.flags) ||
                    !ValidRowIds(payload.checkpoints, data.checkpoints) ||
                    !ValidRowIds(payload.rewards, data.rewards))
                {
                    throw new InvalidDataException("狮子楼存档格式或 ID 集合校验未通过");
                }

                progression = string.IsNullOrEmpty(payload.player_save_json)
                    ? new PlayerSaveData()
                    : PlayerSaveData.FromJson(payload.player_save_json);

                session = ShizilouSession.RestoreFromFormalPayload(data, payload, progression);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ArgumentException || ex is UnauthorizedAccessException)
            {
                error = $"狮子楼存档读取失败: {ex.Message}";
                return false;
            }
        }

        static bool ValidRowIds<T>(string[] savedIds, T[] validRows) where T : ShizilouRow
        {
            if (savedIds == null) return false;
            if (savedIds.Distinct(StringComparer.Ordinal).Count() != savedIds.Length) return false;
            var allowed = new HashSet<string>(validRows.Select(r => r.id), StringComparer.Ordinal);
            return savedIds.All(allowed.Contains);
        }
    }
}

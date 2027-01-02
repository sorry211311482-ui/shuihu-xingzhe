using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Xingzhe.Progression;

namespace Xingzhe.Shizilou
{
    public enum ShizilouLaunchMode
    {
        Adaptive = 0,
        Mainline = 1,
        PreviewDefault = 2,
        PracticeReplay = 3
    }

    public interface IShizilouSaveStore
    {
        string ReadString(string key);
        void WriteString(string key, string value);
        bool HasKey(string key);
    }

    public sealed class InMemoryShizilouSaveStore : IShizilouSaveStore
    {
        private readonly Dictionary<string, string> _entries = new Dictionary<string, string>(StringComparer.Ordinal);
        public int WriteCount { get; private set; }

        public string ReadString(string key) => _entries.TryGetValue(key, out string v) ? v : string.Empty;

        public void WriteString(string key, string value)
        {
            _entries[key] = value ?? string.Empty;
            WriteCount++;
        }

        public bool HasKey(string key) => _entries.ContainsKey(key);

        public IReadOnlyDictionary<string, string> Snapshot() =>
            new Dictionary<string, string>(_entries, StringComparer.Ordinal);
    }

    public sealed class PlayerPrefsShizilouSaveStore : IShizilouSaveStore
    {
        public string ReadString(string key) => PlayerPrefs.GetString(key, string.Empty);

        public void WriteString(string key, string value)
        {
            PlayerPrefs.SetString(key, value ?? string.Empty);
            PlayerPrefs.Save();
        }

        public bool HasKey(string key) => PlayerPrefs.HasKey(key);
    }

    [Serializable]
    public sealed class ShizilouFormalSavePayload
    {
        public int version = 1;
        public string quest_id = ShizilouContractData.ExpectedQuestId;
        public string chapterId = ShizilouContractData.ExpectedChapterId;
        public bool lion_tower_lead;
        public bool cake_delivered;
        public string[] flags = Array.Empty<string>();
        public string[] checkpoints = Array.Empty<string>();
        public string[] rewards = Array.Empty<string>();
    }

    public readonly struct ShizilouResolvedLoadout
    {
        public bool HasOldBracers { get; }
        public bool HasShortBlade { get; }
        public bool HasUnarmed { get; }
        public bool HasLongWeaponToStow { get; }
        public bool HasIronElbowCounter { get; }
        public int BaseMaxHp { get; }
        public int GourdCapacity { get; }
        public int GourdHealPerSip { get; }

        public ShizilouResolvedLoadout(
            bool hasOldBracers,
            bool hasShortBlade,
            bool hasUnarmed,
            bool hasLongWeaponToStow,
            bool hasIronElbowCounter,
            int baseMaxHp,
            int gourdCapacity,
            int gourdHealPerSip)
        {
            HasOldBracers = hasOldBracers;
            HasShortBlade = hasShortBlade;
            HasUnarmed = hasUnarmed;
            HasLongWeaponToStow = hasLongWeaponToStow;
            HasIronElbowCounter = hasIronElbowCounter;
            BaseMaxHp = baseMaxHp;
            GourdCapacity = gourdCapacity;
            GourdHealPerSip = gourdHealPerSip;
        }

        public int EffectiveMaxHp => BaseMaxHp + (HasOldBracers ? 12 : 0);
    }

    public readonly struct ShizilouClearPersistResult
    {
        public bool SavedToFormalSlot { get; }
        public bool FirstTimeRewardGranted { get; }
        public bool BladeReversalUnlockedNow { get; }
        public int GourdCapacityBefore { get; }
        public int GourdCapacityAfter { get; }
        public int GourdHealBefore { get; }
        public int GourdHealAfter { get; }

        public ShizilouClearPersistResult(
            bool savedToFormalSlot,
            bool firstTimeRewardGranted,
            bool bladeReversalUnlockedNow,
            int gourdCapacityBefore,
            int gourdCapacityAfter,
            int gourdHealBefore,
            int gourdHealAfter)
        {
            SavedToFormalSlot = savedToFormalSlot;
            FirstTimeRewardGranted = firstTimeRewardGranted;
            BladeReversalUnlockedNow = bladeReversalUnlockedNow;
            GourdCapacityBefore = gourdCapacityBefore;
            GourdCapacityAfter = gourdCapacityAfter;
            GourdHealBefore = gourdHealBefore;
            GourdHealAfter = gourdHealAfter;
        }
    }

    /// <summary>
    /// Bridges upstream progression (YangguJourney, PlayerSaveData, ZishiCase reward.lion_tower_lead)
    /// while guaranteeing 100% formal-save isolation in PreviewDefault and PracticeReplay modes.
    /// </summary>
    public sealed class ShizilouSaveBridge
    {
        public const string ShizilouFormalKey = "Xingzhe.Shizilou.Formal.v1";
        public const string ProgressionKey = "Xingzhe.Kuaihuolin.Progression.v1";
        public const string YangguKey = "Xingzhe.Yanggu.v1";
        public const string ZishiCaseRewardsKey = "Xingzhe.ZishiCase.Rewards.v1";
        public const string LionTowerLeadRewardId = "reward.lion_tower_lead";
        public const string ClearRewardId = "reward.chapter2_shizilou_clear";
        public const string IronElbowMoveId = "wusong_iron_elbow_counter";
        public const string BladeReversalMoveId = "wusong_blade_reversal";

        private readonly IShizilouSaveStore _store;

        public ShizilouSaveBridge(IShizilouSaveStore store = null)
        {
            _store = store ?? new PlayerPrefsShizilouSaveStore();
        }

        public static ShizilouResolvedLoadout CreatePreviewDefaultLoadout(ShizilouCatalog catalog = null)
        {
            int cap = 5;
            int heal = 40;
            bool elbow = true;
            if (catalog != null)
            {
                ShizilouDefaultLoadout def = catalog.Contract.prerequisites?.preview_default?.default_loadout;
                if (def != null)
                {
                    cap = Mathf.Max(4, def.gourd_capacity);
                    heal = Mathf.Max(35, def.gourd_heal_per_sip);
                    elbow = def.unlocked_moves != null && def.unlocked_moves.Contains(IronElbowMoveId);
                }
            }
            return new ShizilouResolvedLoadout(
                hasOldBracers: true,
                hasShortBlade: true,
                hasUnarmed: true,
                hasLongWeaponToStow: false,
                hasIronElbowCounter: elbow,
                baseMaxHp: 110,
                gourdCapacity: cap,
                gourdHealPerSip: heal);
        }

        public bool HasUpstreamLionTowerLead()
        {
            string rewards = _store.ReadString(ZishiCaseRewardsKey);
            if (!string.IsNullOrEmpty(rewards) && rewards.Contains(LionTowerLeadRewardId, StringComparison.Ordinal))
                return true;

            ShizilouFormalSavePayload saved = ReadFormalPayload();
            return saved != null && saved.lion_tower_lead;
        }

        public bool ReadUpstreamCakeDelivered(bool? explicitOverride = null)
        {
            if (explicitOverride.HasValue)
                return explicitOverride.Value;

            ShizilouFormalSavePayload saved = ReadFormalPayload();
            if (saved != null && saved.cake_delivered)
                return true;

            string yangguRaw = _store.ReadString(YangguKey);
            if (string.IsNullOrEmpty(yangguRaw))
                return false;

            PlayerSaveData progression = PlayerSaveData.FromJson(_store.ReadString(ProgressionKey));
            YangguJourney journey = YangguJourney.Load(yangguRaw, progression);
            // Missing or accepted-but-undelivered orders strictly evaluate to false.
            return journey.Offered && journey.Delivered;
        }

        public ShizilouResolvedLoadout ReadMainlineLoadout()
        {
            PlayerSaveData progression = PlayerSaveData.FromJson(_store.ReadString(ProgressionKey));
            string yangguRaw = _store.ReadString(YangguKey);
            YangguJourney journey = YangguJourney.Load(yangguRaw, progression);

            bool hasLongStaff = journey.Staff || journey.HasStaff;
            bool hasBracers = journey.Looted ? journey.Braced : true;
            bool hasIronElbow = progression.Moves.IsUnlocked(IronElbowMoveId) || journey.TigerClear;
            int baseHp = 100 + Math.Max(1, journey.Level - 1) * 10;
            int gourdCap = Math.Max(5, progression.Gourd.Capacity);
            int gourdHeal = Math.Max(40, progression.Gourd.HealPerSip);

            return new ShizilouResolvedLoadout(
                hasOldBracers: hasBracers,
                hasShortBlade: true,
                hasUnarmed: true,
                hasLongWeaponToStow: hasLongStaff,
                hasIronElbowCounter: hasIronElbow,
                baseMaxHp: baseHp,
                gourdCapacity: gourdCap,
                gourdHealPerSip: gourdHeal);
        }

        public ShizilouFormalSavePayload ReadFormalPayload()
        {
            string raw = _store.ReadString(ShizilouFormalKey);
            if (string.IsNullOrEmpty(raw))
                return null;
            try
            {
                var payload = JsonUtility.FromJson<ShizilouFormalSavePayload>(raw);
                if (payload == null || payload.version != 1 || payload.quest_id != ShizilouContractData.ExpectedQuestId)
                    return null;
                return payload;
            }
            catch
            {
                return null;
            }
        }

        public bool SaveFormalCheckpoint(ShizilouQuestState quest)
        {
            if (quest == null || quest.IsolatesFormalSave)
                return false;

            var payload = new ShizilouFormalSavePayload
            {
                version = 1,
                quest_id = ShizilouContractData.ExpectedQuestId,
                chapterId = ShizilouContractData.ExpectedChapterId,
                lion_tower_lead = quest.IsFactTrue("fact.lion_tower_lead"),
                cake_delivered = quest.IsFactTrue("fact.cake_delivered"),
                flags = quest.Flags.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                checkpoints = quest.Checkpoints.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                rewards = quest.Rewards.OrderBy(x => x, StringComparer.Ordinal).ToArray()
            };
            _store.WriteString(ShizilouFormalKey, JsonUtility.ToJson(payload));
            return true;
        }

        public ShizilouClearPersistResult PersistChapterClear(ShizilouQuestState quest)
        {
            if (quest == null || quest.IsolatesFormalSave)
            {
                return new ShizilouClearPersistResult(false, false, false, 5, 5, 40, 40);
            }

            PlayerSaveData progression = PlayerSaveData.FromJson(_store.ReadString(ProgressionKey));
            ShizilouFormalSavePayload previous = ReadFormalPayload();
            bool alreadyHadClearReward = previous?.rewards != null &&
                                         previous.rewards.Contains(ClearRewardId, StringComparer.Ordinal);
            bool alreadyUnlockedChapter2 = progression.Moves.IsUnlocked(BladeReversalMoveId);

            int capBefore = progression.Gourd.Capacity;
            int healBefore = progression.Gourd.HealPerSip;
            bool unlockedNow = false;
            bool firstGrant = !alreadyHadClearReward && !alreadyUnlockedChapter2;

            if (firstGrant)
            {
                // Ensure chapter 1 prerequisite bit is preserved if mainline reached chapter 2 without v1 progression string.
                if (!progression.Moves.IsUnlocked(IronElbowMoveId))
                    progression.CompleteChapter(1);
                capBefore = progression.Gourd.Capacity;
                healBefore = progression.Gourd.HealPerSip;
                unlockedNow = progression.CompleteChapter(2);
                _store.WriteString(ProgressionKey, progression.ToJson());
            }

            SaveFormalCheckpoint(quest);

            return new ShizilouClearPersistResult(
                savedToFormalSlot: true,
                firstTimeRewardGranted: firstGrant,
                bladeReversalUnlockedNow: unlockedNow,
                gourdCapacityBefore: capBefore,
                gourdCapacityAfter: progression.Gourd.Capacity,
                gourdHealBefore: healBefore,
                gourdHealAfter: progression.Gourd.HealPerSip);
        }

        public static void SeedUpstreamMainlineInStore(
            IShizilouSaveStore store,
            bool lionTowerLead = true,
            bool cakeDelivered = false,
            bool cakeOfferedButUndelivered = false,
            bool hasLongStaff = false)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            var saveData = new PlayerSaveData();
            saveData.CompleteChapter(1);
            store.WriteString(ProgressionKey, saveData.ToJson());

            var journey = YangguJourney.Load("", saveData);
            journey.ClearTiger(true);
            journey.AcceptPost();
            journey.TakeLoot();
            journey.WearBracers();
            journey.EquipBlade();
            journey.StartDuel();
            for (int i = 0; i < 12 && journey.Fighting; i++)
            {
                journey.Step(1.2f, attack: true, dodge: false);
                for (int r = 0; r < 35 && journey.Fighting; r++)
                    journey.Step(3.5f, attack: false, dodge: false);
            }
            if (hasLongStaff)
            {
                journey.ClaimStaff();
                journey.EquipStaff();
            }
            journey.AdvanceStreet(Street.Entry);
            journey.AdvanceStreet(Street.Crowd);
            journey.AdvanceStreet(Street.Brother);
            if (cakeDelivered || cakeOfferedButUndelivered)
                journey.Offer();
            if (cakeDelivered)
                journey.Deliver();
            store.WriteString(YangguKey, journey.Save());

            if (lionTowerLead)
                store.WriteString(ZishiCaseRewardsKey, LionTowerLeadRewardId);
        }
    }
}

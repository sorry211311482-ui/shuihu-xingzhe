using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Xingzhe.Weapons;

namespace Xingzhe.Progression
{
    /// <summary>Only persistent unlocks, gourd level and style points survive a run.</summary>
    public sealed class PlayerSaveData
    {
        public const int CurrentVersion = 1;
        public GourdUpgrade Gourd { get; } = new GourdUpgrade();
        public MoveUnlockSet Moves { get; } = new MoveUnlockSet();
        public WeaponMastery Mastery { get; }

        public PlayerSaveData() : this(new WeaponMastery()) { }

        private PlayerSaveData(WeaponMastery mastery)
        {
            Mastery = mastery;
        }

        public bool CompleteChapter(int chapter)
        {
            if (!Moves.UnlockChapter(chapter))
                return false;
            Gourd.TryUpgrade();
            return true;
        }

        public string ToJson()
        {
            return string.Format(CultureInfo.InvariantCulture,
                @"{{""version"":{0},""chapters"":{1},""gourd"":{2},""unarmed"":{3},""staff"":{4},""blade"":{5}}}",
                CurrentVersion, Moves.ClearedMask, Gourd.Level, Mastery.Points(WeaponStyle.Unarmed),
                Mastery.Points(WeaponStyle.Staff), Mastery.Points(WeaponStyle.Blade));
        }

        public static PlayerSaveData FromJson(string json)
        {
            if (!TryReadFields(json, out var fields) ||
                !fields.TryGetValue("version", out int version) || version != CurrentVersion ||
                !fields.TryGetValue("chapters", out int chapters) || chapters >= (1 << MoveUnlockSet.ChapterCount) ||
                !fields.TryGetValue("gourd", out int level) || level > GourdUpgrade.MaxLevel ||
                !fields.TryGetValue("unarmed", out int unarmed) || unarmed > WeaponMastery.MaxPoints ||
                !fields.TryGetValue("staff", out int staff) || staff > WeaponMastery.MaxPoints ||
                !fields.TryGetValue("blade", out int blade) || blade > WeaponMastery.MaxPoints)
                return new PlayerSaveData();

            var save = new PlayerSaveData(new WeaponMastery(unarmed, staff, blade));
            for (int i = 0; i < MoveUnlockSet.ChapterCount; i++)
                if ((chapters & (1 << i)) != 0)
                    save.CompleteChapter(i + 1);

            // First clears guarantee a minimum level. Additional levels can come from cellars.
            if (level < save.Gourd.Level)
                return new PlayerSaveData();
            while (save.Gourd.Level < level)
                save.Gourd.TryUpgrade();
            return save;
        }

        // v1 is a flat JSON object with six literal keys and small unsigned integers only.
        // No reflection or Unity serializers, including on IL2CPP. Reject coercions and duplicates.
        private static bool TryReadFields(string json, out Dictionary<string, int> fields)
        {
            fields = new Dictionary<string, int>();
            if (json == null || json.Length > 1024)
                return false;
            string text = json.Trim(' ', '\t', '\r', '\n');
            if (text.Length < 2 || text[0] != '{' || text[text.Length - 1] != '}')
                return false;
            string[] members = text.Substring(1, text.Length - 2).Split(',');
            if (members.Length != 6)
                return false;
            foreach (string member in members)
            {
                Match match = Regex.Match(member,
                    @"\A[ \t\r\n]*""([a-z]+)""[ \t\r\n]*:[ \t\r\n]*(0|[1-9][0-9]{0,2})[ \t\r\n]*\z");
                if (!match.Success || fields.ContainsKey(match.Groups[1].Value))
                    return false;
                fields.Add(match.Groups[1].Value, int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
            }
            return true;
        }
    }
}

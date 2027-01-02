using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Xingzhe.ZishiCase
{
    [Serializable]
    internal sealed class CaseProgress
    {
        public int version;
        public string quest;
        public int travel;
        public bool cake_delivered;
        public float x;
        public float z;
        public string[] flags = Array.Empty<string>();
        public string[] evidence = Array.Empty<string>();
        public string[] rewards = Array.Empty<string>();
    }

    public sealed class CaseSave
    {
        public const string RelativePath = "Library/ZishiCasePreview/progress-v1.json";
        public static string EditorProjectFile => Path.Combine(Path.GetDirectoryName(Application.dataPath), RelativePath);

        readonly string path;

        public CaseSave(string path) => this.path = path;

        public bool TryRestore(CaseData data, out CaseSession session, out Vector2 position, out string notice)
        {
            session = null;
            position = default;
            notice = string.Empty;
            if (!File.Exists(path)) return false;
            try
            {
                var saved = JsonUtility.FromJson<CaseProgress>(File.ReadAllText(path));
                if (saved == null || saved.version != 1 || saved.quest != CaseData.QuestId ||
                    !Enum.IsDefined(typeof(CaseTravel), saved.travel) || !float.IsFinite(saved.x) || !float.IsFinite(saved.z) ||
                    !ValidIds(saved.flags, data.flags) || !ValidIds(saved.evidence, data.evidence) || !ValidIds(saved.rewards, data.rewards))
                    throw new InvalidDataException("疑案存档格式无效");

                session = new CaseSession(data, saved);
                position = new Vector2(saved.x, saved.z);
                return true;
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException || error is ArgumentException || error is UnauthorizedAccessException)
            {
                notice = "预览档读取失败。可在开场选择新预览。";
                Debug.LogWarning($"[ZishiCase] {notice} {error.Message}");
                return false;
            }
        }

        static bool ValidIds(string[] ids, CaseRow[] rows) => ids != null &&
            ids.Distinct(StringComparer.Ordinal).Count() == ids.Length && ids.All(id => rows.Any(row => row.id == id));

        public void Write(CaseSession session, Vector2 position)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(session.Snapshot(position.x, position.y), true));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }
}

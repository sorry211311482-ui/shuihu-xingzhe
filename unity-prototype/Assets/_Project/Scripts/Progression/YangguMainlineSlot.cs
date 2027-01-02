#if UNITY_5_3_OR_NEWER
using System;
using System.IO;
using UnityEngine;

namespace Xingzhe.Progression
{
    internal enum CaseHandoff { None, Pending, Opened }

    internal sealed class YangguMainlineSlot : IDisposable
    {
        const string SaveName = "mainline-v1.json";
        const string LegacyYanggu = "legacy-yanggu.txt";
        const string LegacyChapters = "legacy-kuaihuolin.json";
        const string RootOption = "-yanggu-chapter-root";
        readonly string folder;
        readonly bool readLegacyPreferences;
        FileStream lease;

        [Serializable]
        sealed class Snapshot
        {
            public int version;
            public string journey;
            public string chapters;
            public CaseHandoff caseHandoff;
        }

        internal YangguMainlineSlot(string folder, bool readLegacyPreferences = false)
        {
            this.folder = folder;
            this.readLegacyPreferences = readLegacyPreferences;
        }

        internal CaseHandoff Handoff { get; private set; }
        internal string CaseFile => Path.Combine(folder, "zishi-case-v1.json");
        string MainFile => Path.Combine(folder, SaveName);

        internal static YangguMainlineSlot ForApplication()
        {
            var args = System.Environment.GetCommandLineArgs();
            var option = Array.IndexOf(args, RootOption);
            if (option >= 0)
            {
                if (option + 1 >= args.Length || !Path.IsPathRooted(args[option + 1]))
                    throw new ArgumentException("试玩存档需要绝对目录路径");
                return new YangguMainlineSlot(Path.Combine(args[option + 1], "YangguChapterLink"));
            }

            var root = Application.isEditor
                ? Path.Combine(Path.GetDirectoryName(Application.dataPath), "Library")
                : Application.persistentDataPath;
            return new YangguMainlineSlot(Path.Combine(root, "YangguChapterLink"), readLegacyPreferences: true);
        }

        internal YangguJourney Open()
        {
            Directory.CreateDirectory(folder);
            lease = new FileStream(Path.Combine(folder, "mainline.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            if (File.Exists(MainFile))
            {
                var snapshot = JsonUtility.FromJson<Snapshot>(File.ReadAllText(MainFile));
                if (snapshot == null || snapshot.version != 1 || string.IsNullOrEmpty(snapshot.journey) ||
                    string.IsNullOrEmpty(snapshot.chapters) || !Enum.IsDefined(typeof(CaseHandoff), snapshot.caseHandoff))
                    throw new InvalidDataException("跨章存档格式无效");

                var journey = ParseJourney(snapshot.journey, snapshot.chapters);
                if ((snapshot.caseHandoff != CaseHandoff.None && !journey.Finished) ||
                    (snapshot.caseHandoff == CaseHandoff.None && File.Exists(CaseFile)))
                    throw new InvalidDataException("官道与疑案的存档节点不匹配");
                Handoff = snapshot.caseHandoff;
                return journey;
            }

            if (File.Exists(CaseFile)) throw new InvalidDataException("疑案档缺少对应主线档");
            var legacy = ReadLegacy(LegacyYanggu, "Xingzhe.Yanggu.v1");
            var chapters = ReadLegacy(LegacyChapters, "Xingzhe.Kuaihuolin.Progression.v1");
            var migrated = ParseJourney(legacy, chapters);
            if (legacy.Length != 0 || chapters.Length != 0) Write(migrated);
            return migrated;
        }

        string ReadLegacy(string name, string key)
        {
            var file = Path.Combine(folder, name);
            if (File.Exists(file)) return File.ReadAllText(file).Trim();
            return readLegacyPreferences ? PlayerPrefs.GetString(key, "") : "";
        }

        static YangguJourney ParseJourney(string encoded, string chapters)
        {
            var journey = YangguJourney.Load(encoded, PlayerSaveData.FromJson(chapters));
            if (encoded.Length == 0 || encoded == "1|0" || encoded == journey.Save()) return journey;
            // The earlier parser also accepts an explicit zero in the optional rank field.
            if (journey.Departed && encoded == journey.Save() + "|0") return journey;
            throw new InvalidDataException("无法读取阳谷旧档或跨章主线进度");
        }

        internal void Write(YangguJourney journey) => Write(journey, Handoff);

        internal void Write(YangguJourney journey, CaseHandoff handoff)
        {
            if (lease == null) throw new InvalidOperationException("主线存档未打开");
            if (handoff < Handoff || (handoff != CaseHandoff.None && !journey.Finished) ||
                (handoff == CaseHandoff.Opened && !File.Exists(CaseFile)))
                throw new InvalidDataException("不能写入该跨章节点");

            var snapshot = new Snapshot
            {
                version = 1, journey = journey.Save(), chapters = journey.Chapters.ToJson(), caseHandoff = handoff
            };
            var temp = MainFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, JsonUtility.ToJson(snapshot, true));
                if (File.Exists(MainFile)) File.Replace(temp, MainFile, null);
                else File.Move(temp, MainFile);
                Handoff = handoff;
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        public void Dispose()
        {
            lease?.Dispose();
            lease = null;
        }
    }
}
#endif

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using Xingzhe.Progression;

namespace Xingzhe.ShizilouStory.Tests
{
    public sealed class ShizilouStoryEditModeTests
    {
        static string ProjectRoot => Path.GetDirectoryName(Application.dataPath) ?? ".";
        static string RepoRoot => Path.GetDirectoryName(ProjectRoot) ?? ".";
        static string DocsDir => Path.Combine(RepoRoot, "docs", "狮子楼_血债还");
        static string ResourcesDir => Path.Combine(Application.dataPath, "_Project", "ShizilouStory", "Resources", "ShizilouStory");

        string tempDir;

        [SetUp]
        public void SetUp()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "shizilou-edit-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(tempDir) && Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }

        [Test]
        public void ResourcesMatchDocsSourceFilesByteForByte()
        {
            var files = new[]
            {
                "点位与对白.json",
                "临街那桌.srt",
                "破窗.srt",
                "血债还.srt"
            };

            foreach (var fileName in files)
            {
                var docPath = Path.Combine(DocsDir, fileName);
                var resPath = Path.Combine(ResourcesDir, fileName);
                Assert.That(File.Exists(docPath), Is.True, $"缺少源文档文件: {docPath}");
                Assert.That(File.Exists(resPath), Is.True, $"缺少 Resources 同步文件: {resPath}");

                byte[] docBytes = File.ReadAllBytes(docPath);
                byte[] resBytes = File.ReadAllBytes(resPath);
                Assert.That(resBytes, Is.EqualTo(docBytes), $"{fileName} 与 docs/狮子楼_血债还/ 源文件字节不一致");

                var stem = Path.GetFileNameWithoutExtension(fileName);
                var asset = Resources.Load<TextAsset>($"ShizilouStory/{stem}");
                Assert.That(asset, Is.Not.Null, $"Resources.Load<TextAsset> 无法加载 ShizilouStory/{stem}");
                Assert.That(asset.text, Is.EqualTo(File.ReadAllText(docPath)), $"{fileName} 导入 TextAsset 内容不一致");
            }
        }

        [Test]
        public void JsonDataContractContainsAll91UniqueIdsAnd19ShortLines()
        {
            var data = ShizilouData.Load();
            var catalog = new ShizilouCatalog(data);

            var allIds = data.CollectAllUniqueIds();
            Assert.That(allIds.Count, Is.EqualTo(91));
            Assert.That(allIds.Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(91));
            Assert.That(data.spots.Select(s => s.code), Is.EquivalentTo(new[] { "SZ01", "SZ01A", "SZ01B", "SZ02", "SZ03", "SZ04", "SZ05" }));
            Assert.That(data.checkpoints.Select(c => c.id), Is.EquivalentTo(new[] { "checkpoint.shizilou_2f", "checkpoint.shizilou_street" }));
            Assert.That(data.events.Length, Is.EqualTo(18));
            Assert.That(data.dialogue.Length, Is.EqualTo(19));
            Assert.That(data.cutscenes.Length, Is.EqualTo(3));
            Assert.That(catalog.Rewards.ContainsKey(ShizilouData.ClearRewardId), Is.True);

            foreach (var line in data.dialogue)
            {
                Assert.That(line.text.Length, Is.LessThanOrEqualTo(18), $"{line.id} 超过 18 字上限");
                Assert.That(line.duration_ms, Is.InRange(1800, 3600), $"{line.id} 时长越界");
                Assert.That(catalog.Speakers.ContainsKey(line.speaker), Is.True, $"{line.id} 引用未知说话人");
            }
        }

        [Test]
        public void AllTwentySrtCuesAcrossThreeFilesRespectHalfOpenMillisecondInterval()
        {
            var data = ShizilouData.Load();
            var catalog = new ShizilouCatalog(data);

            var windowTable = catalog.CutsceneTimelines[ShizilouData.CutsceneWindowTableId];
            var breakWindow = catalog.CutsceneTimelines[ShizilouData.CutsceneBreakWindowId];
            var bloodDebt = catalog.CutsceneTimelines[ShizilouData.CutsceneBloodDebtPaidId];

            Assert.That(windowTable.Count, Is.EqualTo(10));
            Assert.That(breakWindow.Count, Is.EqualTo(5));
            Assert.That(bloodDebt.Count, Is.EqualTo(5));
            Assert.That(windowTable.Count + breakWindow.Count + bloodDebt.Count, Is.EqualTo(20));

            foreach (var timeline in new[] { windowTable, breakWindow, bloodDebt })
            {
                for (int i = 0; i < timeline.Cues.Count; i++)
                {
                    var cue = timeline.Cues[i];
                    Assert.That(cue.Index, Is.EqualTo(i + 1));

                    // Before startMs: must not match this cue
                    var before = timeline.EvaluateMs(cue.StartMs - 1);
                    Assert.That(before?.Index, Is.Not.EqualTo(cue.Index));

                    // Inclusive startMs: must match this cue
                    var atStart = timeline.EvaluateMs(cue.StartMs);
                    Assert.That(atStart.HasValue, Is.True);
                    Assert.That(atStart.Value.Index, Is.EqualTo(cue.Index));
                    Assert.That(atStart.Value.Text, Is.EqualTo(cue.Text));

                    // Midpoint: must match this cue
                    int midMs = (cue.StartMs + cue.EndMs) / 2;
                    Assert.That(timeline.EvaluateMs(midMs)?.Index, Is.EqualTo(cue.Index));

                    // Last inclusive millisecond (endMs - 1): must match this cue
                    Assert.That(timeline.EvaluateMs(cue.EndMs - 1)?.Index, Is.EqualTo(cue.Index));

                    // Exclusive endMs: start <= t < end means endMs MUST NOT return this cue
                    var atEnd = timeline.EvaluateMs(cue.EndMs);
                    Assert.That(atEnd?.Index, Is.Not.EqualTo(cue.Index));
                }
            }

            // Opening 6s and closing 5s of 《血债还》 must be completely silent per storyboard
            for (int ms = 0; ms < 6000; ms += 500)
                Assert.That(bloodDebt.EvaluateMs(ms), Is.Null);
            for (int ms = 30000; ms <= 35000; ms += 500)
                Assert.That(bloodDebt.EvaluateMs(ms), Is.Null);

            // Negative SRT regressions
            Assert.Throws<FormatException>(() => SrtParser.Parse("1\n00:00:05,000 --> 00:00:03,000\n武松：倒挂。\n", 15));
            Assert.Throws<FormatException>(() => SrtParser.Parse("1\n00:00:01,000 --> 00:00:04,500\n西门庆：一。\n\n2\n00:00:04,000 --> 00:00:06,000\n武松：重叠。\n", 15));
            Assert.Throws<FormatException>(() => SrtParser.Parse("1\n00:00:12,000 --> 00:00:15,500\n武松：超长。\n", 15));
        }

        [Test]
        public void AllMetaFilesExistAndHaveGloballyUniqueGuids()
        {
            var shizilouRoot = Path.Combine(Application.dataPath, "_Project", "ShizilouStory");
            foreach (var entry in Directory.EnumerateFileSystemEntries(shizilouRoot, "*", SearchOption.AllDirectories))
            {
                if (entry.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                Assert.That(File.Exists(entry + ".meta"), Is.True, $"缺少 Unity .meta 文件: {entry}.meta");
            }

            var guidRegex = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline | RegexOptions.Compiled);
            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var metaPath in Directory.EnumerateFiles(Application.dataPath, "*.meta", SearchOption.AllDirectories))
            {
                var match = guidRegex.Match(File.ReadAllText(metaPath));
                Assert.That(match.Success, Is.True, $"无效 .meta GUID 格式: {metaPath}");
                string guid = match.Groups[1].Value;
                if (seenGuids.TryGetValue(guid, out var firstPath))
                    Assert.Fail($"检测到重复 .meta GUID {guid}:\n1) {firstPath}\n2) {metaPath}");
                seenGuids[guid] = metaPath;
            }
        }

        [Test]
        public void EntryGateAndMainlineDeliveredFullCollectionRoute()
        {
            var data = ShizilouData.Load();

            // Blocked without reward.lion_tower_lead outside preview_default
            var blocked = ShizilouSession.CreateMainline(data, hasLionTowerLead: false, cakeDelivered: true);
            blocked.VisitSpot(ShizilouMap.SpotCrossroad);
            Assert.That(blocked.HasFlag("flag.shizilou_entered"), Is.False);
            Assert.That(blocked.Objective, Is.Null);

            // Mainline with reward.lion_tower_lead + delivered cake
            var savePath = Path.Combine(tempDir, "mainline-delivered.json");
            var save = new ShizilouSave(savePath);
            var progression = new PlayerSaveData();
            progression.CompleteChapter(1); // Chapter 1 baseline: gourd 5 sips / 40 HP + iron elbow counter

            var session = ShizilouSession.CreateMainline(data, hasLionTowerLead: true, cakeDelivered: true, progression: progression);
            session.VisitSpot(ShizilouMap.SpotCrossroad);
            Assert.That(session.VisibleSubtitle?.LineId, Is.EqualTo("line.sz01_enter_mainline"));
            Assert.That(session.Objective?.id, Is.EqualTo("objective.sz01_go_to_tower"));

            // SZ01A Shoemaker hail -> leave spot cancels subtitle -> return & interact
            session.VisitSpot(ShizilouMap.SpotShoemaker);
            Assert.That(session.VisibleSubtitle?.LineId, Is.EqualTo("line.sz01_shoe_hail"));
            session.VisitSpot(ShizilouMap.SpotCrossroad);
            Assert.That(session.VisibleSubtitle, Is.Null);
            Assert.That(session.HasFlag("flag.heard_shoemaker_tip"), Is.False);
            session.VisitSpot(ShizilouMap.SpotShoemaker);
            Assert.That(session.InteractCurrentSpot().AddedFlags, Contains.Item("flag.heard_shoemaker_tip"));

            // SZ01B Yun Ge optional window confirmation
            session.VisitSpot(ShizilouMap.SpotYunge);
            Assert.That(session.InteractCurrentSpot().AddedFlags, Contains.Item("flag.asked_yunge_window"));

            // SZ02 Lobby waiter + mid-stair 2-line timed advance + immediate silence on Cutscene 1 trigger
            session.VisitSpot(ShizilouMap.SpotLobbyStairs);
            Assert.That(session.VisibleSubtitle?.LineId, Is.EqualTo("line.sz02_waiter_step_back"));
            session.NotifyClimbMidStairs();
            Assert.That(session.VisibleSubtitle?.LineId, Is.EqualTo("line.sz02_stairs_ximen_laugh"));
            session.AdvanceSubtitles(2.81f);
            Assert.That(session.VisibleSubtitle?.LineId, Is.EqualTo("line.sz02_stairs_ximen_toast"));

            var cut1 = session.FireEvent("event.sz02_trigger_cutscene_table", "cutscene");
            Assert.That(cut1.AddedCheckpoints, Contains.Item(ShizilouData.Checkpoint2FId));
            Assert.That(session.VisibleSubtitle, Is.Null);
            Assert.That(session.CurrentSpot, Is.EqualTo(ShizilouMap.Spot2FWindowTable));

            // SZ03 P1 cues & priority protection (ambient screen smash must not interrupt active combat_cue)
            session.NotifyCombatStarted();
            Assert.That(session.VisibleSubtitle?.LineId, Is.EqualTo("line.sz03_p1_open"));
            session.NotifyCombatSignal("prop_screen_smashed");
            Assert.That(session.HasFlag("flag.p1_screen_smashed"), Is.True);
            Assert.That(session.VisibleSubtitle?.LineId, Is.EqualTo("line.sz03_p1_open"));

            session.AdvanceSubtitles(3.0f);
            session.NotifyCombatSignal("parry_iron_elbow");
            Assert.That(session.VisibleSubtitle?.LineId, Is.EqualTo("line.sz03_elbow_counter"));
            session.NotifyCombatSignal("evade_or_deflect_dart");
            Assert.That(session.HasFlag("flag.p1_hidden_dart_warned"), Is.True);

            // Cutscene 2 《破窗》 -> Checkpoint B & 2F sealed
            var cut2 = session.FireEvent("event.sz03_p1_break_threshold", "cutscene");
            Assert.That(cut2.AddedCheckpoints, Contains.Item(ShizilouData.CheckpointStreetId));
            Assert.That(session.UpperFloorLocked, Is.True);
            Assert.That(session.VisitSpot(ShizilouMap.Spot2FWindowTable), Is.False, "落街后二楼碰撞封顶，禁止逆回二楼");

            // SZ04 Finisher -> Cutscene 3 《血债还》 -> SZ05 clear reward
            var fin = session.FireEvent("event.sz04_finisher_confirm", "finisher");
            Assert.That(fin.AddedFlags, Contains.Item("flag.p2_finisher_confirmed"));
            var cut3 = session.FireEvent("event.sz05_cangue_handoff", "cutscene");
            Assert.That(cut3.AddedRewards, Contains.Item(ShizilouData.ClearRewardId));
            Assert.That(session.CangueLocked, Is.True);
            Assert.That(session.Objective?.id, Is.EqualTo("objective.chapter2_complete"));

            // Persist formal save and verify CompleteChapter(2) unlocked wusong_blade_reversal & upgraded gourd 5->6
            Assert.That(save.TryWriteFormal(session, progression), Is.True);
            Assert.That(progression.Moves.IsUnlocked("wusong_blade_reversal"), Is.True);
            Assert.That(progression.Gourd.Capacity, Is.EqualTo(6));
            Assert.That(progression.Gourd.HealPerSip, Is.EqualTo(45));
        }

        [Test]
        public void UndeliveredDirectRushAndCheckpointsABRetryWithoutCutsceneReplay()
        {
            var data = ShizilouData.Load();

            // Read-only upstream compatibility: missing cake field defaults to false
            var upstream = ShizilouSave.ReadUpstreamReadOnly(null, null, null);
            Assert.That(upstream.CakeDelivered, Is.False);

            var go = new GameObject("EditMode_CheckpointRetry_Test");
            try
            {
                var preview = go.AddComponent<ShizilouPreview>();
                preview.enabled = false;
                var savePath = Path.Combine(tempDir, "mainline-undelivered.json");
                preview.InitializeMainline(savePath, hasLionTowerLead: true, cakeDelivered: false);

                // Undelivered branch: shoemaker does not hail and cannot be interacted with
                preview.Session.VisitSpot(ShizilouMap.SpotShoemaker);
                Assert.That(preview.Session.VisibleSubtitle, Is.Null);
                Assert.That(preview.Session.InteractCurrentSpot().Accepted, Is.False);

                // Rush directly into 1F lobby and up the 14-step stairs into Cutscene 1
                preview.Session.VisitSpot(ShizilouMap.SpotLobbyStairs);
                var cut1Outcome = preview.Session.FireEvent("event.sz02_trigger_cutscene_table", "cutscene", commitCutsceneImmediately: false);
                preview.CutscenePlayer.Begin(cut1Outcome.EventId, cut1Outcome.TriggeredCutsceneId);
                preview.Process(default, 30.1f); // complete Cutscene 1

                Assert.That(preview.Session.HasCheckpoint(ShizilouData.Checkpoint2FId), Is.True);
                Assert.That(preview.CombatBridge.Stage, Is.EqualTo(ShizilouCombatStage.Phase1UpperFloor));

                // Trigger P1 iron elbow flag, damage a prop, then suffer defeat in P1
                preview.Session.NotifyCombatSignal("parry_iron_elbow");
                Assert.That(preview.Session.HasFlag("flag.p1_parry_elbow_landed"), Is.True);
                preview.BuiltInCombat.ForceHeroDefeatForTest();
                Assert.That(preview.CombatBridge.Stage, Is.EqualTo(ShizilouCombatStage.Defeated));

                // Press Enter to retry from Checkpoint A: direct 2F duel, NO climbing stairs, NO Cutscene 1 replay!
                preview.Process(new ShizilouInput { SkipOrRetryPressed = true, SkipOrRetryHeld = true }, 0.02f);
                preview.Process(default, 0.02f); // release Enter key
                Assert.That(preview.CutscenePlayer.IsPlaying, Is.False);
                Assert.That(preview.CombatBridge.Stage, Is.EqualTo(ShizilouCombatStage.Phase1UpperFloor));
                Assert.That(preview.Session.CurrentSpot, Is.EqualTo(ShizilouMap.Spot2FWindowTable));
                Assert.That(preview.Session.MainTableState, Is.EqualTo("overturned"));
                Assert.That(preview.Session.HasFlag("flag.p1_parry_elbow_landed"), Is.False, "检查点 A 重试应重置本阶段临时短句旗标");
                Assert.That(preview.BuiltInCombat.GetSnapshot().HeroHp, Is.EqualTo(ShizilouGrayboxCombat.DefaultHeroMaxHp));

                // Break P1 threshold -> Cutscene 2 《破窗》 -> Checkpoint B
                preview.BuiltInCombat.ForceBossDamageForTest(150);
                Assert.That(preview.CutscenePlayer.IsPlaying, Is.True);
                Assert.That(preview.CutscenePlayer.ActiveCutsceneId, Is.EqualTo(ShizilouData.CutsceneBreakWindowId));
                preview.Process(default, 15.1f); // complete Cutscene 2

                Assert.That(preview.Session.HasCheckpoint(ShizilouData.CheckpointStreetId), Is.True);
                Assert.That(preview.Session.UpperFloorLocked, Is.True);
                Assert.That(preview.CombatBridge.Stage, Is.EqualTo(ShizilouCombatStage.Phase2Street));

                // Drink all gourd sips down to 1, then suffer defeat on street -> Checkpoint B retry restores >= 3 sips & stays on 1F street!
                preview.BuiltInCombat.ForceHeroDefeatForTest();
                Assert.That(preview.CombatBridge.Stage, Is.EqualTo(ShizilouCombatStage.Defeated));

                preview.Process(new ShizilouInput { SkipOrRetryPressed = true, SkipOrRetryHeld = true }, 0.02f);
                preview.Process(default, 0.02f);
                Assert.That(preview.CutscenePlayer.IsPlaying, Is.False);
                Assert.That(preview.CombatBridge.Stage, Is.EqualTo(ShizilouCombatStage.Phase2Street));
                Assert.That(preview.Session.CurrentSpot, Is.EqualTo(ShizilouMap.SpotStreetArena));
                Assert.That(preview.Session.UpperFloorLocked, Is.True);
                Assert.That(preview.Session.VisibleSubtitle?.LineId, Is.EqualTo("line.sz04_p2_retry"));
                Assert.That(preview.BuiltInCombat.GetSnapshot().GourdSips, Is.GreaterThanOrEqualTo(3));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void DangerParryWarningAndFinisherWindowsImmediatelySilenceFieldSubtitles()
        {
            var go = new GameObject("EditMode_DangerSilence_Test");
            try
            {
                var preview = go.AddComponent<ShizilouPreview>();
                preview.enabled = false;
                preview.InitializePreview(cakeDelivered: true);

                // Jump to Checkpoint B street duel
                preview.Session.VisitSpot(ShizilouMap.SpotLobbyStairs);
                preview.Session.FireEvent("event.sz02_trigger_cutscene_table", "cutscene");
                preview.Session.FireEvent("event.sz03_p1_break_threshold", "cutscene");
                preview.World.ApplySessionState(preview.Session, preview.BuiltInCombat);
                preview.BuiltInCombat.EnterPhase2(ShizilouMap.HeroStreetDuelStart, ShizilouMap.BossStreetDuelStart, 3);
                preview.Session.NotifyCombatStarted();
                preview.Hud.Render(preview.Session, preview.CutscenePlayer, preview.CombatBridge);

                Assert.That(preview.ShownSubtitle, Does.Contain("快退进店里"));

                // 1) Boss enters Red-to-Gold parry warning -> field subtitle MUST immediately disappear!
                preview.BuiltInCombat.ForceTriggerDangerCueForTest(ShizilouBossCue.ParryRedWarning);
                preview.Hud.Render(preview.Session, preview.CutscenePlayer, preview.CombatBridge);
                Assert.That(preview.Session.IsDangerOrFinisherActive, Is.True);
                Assert.That(preview.ShownSubtitle, Is.Empty);

                // Firing a combat signal during danger window must not display any subtitle
                preview.Session.NotifyCombatSignal("ximen_dart_volley");
                preview.Hud.Render(preview.Session, preview.CutscenePlayer, preview.CombatBridge);
                Assert.That(preview.ShownSubtitle, Is.Empty);

                // 2) Boss enters Finisher red-dot window -> field subtitle stays completely silent
                preview.BuiltInCombat.ForceTriggerDangerCueForTest(ShizilouBossCue.None);
                preview.BuiltInCombat.ForceBossDamageForTest(300);
                Assert.That(preview.CombatBridge.Stage, Is.EqualTo(ShizilouCombatStage.FinisherWindow));
                Assert.That(preview.Session.IsDangerOrFinisherActive, Is.True);
                preview.Hud.Render(preview.Session, preview.CutscenePlayer, preview.CombatBridge);
                Assert.That(preview.ShownSubtitle, Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [TestCase(2f, 1f, 3f)]
        [TestCase(22f, 6f, 26f)]
        [TestCase(28f, 14f, 33f)]
        public void ThreeCutscenesEarlyMidLateSkipConverge100PercentWithFullPlayAndDebounceDualKeys(
            float skip1Sec, float skip2Sec, float skip3Sec)
        {
            var fullGo = new GameObject("EditMode_FullCutscenes");
            var skipGo = new GameObject("EditMode_SkipCutscenes");
            try
            {
                var full = fullGo.AddComponent<ShizilouPreview>();
                full.enabled = false;
                full.InitializePreview(cakeDelivered: true);

                var skipped = skipGo.AddComponent<ShizilouPreview>();
                skipped.enabled = false;
                skipped.InitializePreview(cakeDelivered: true);

                // --- Cutscene 1: 《临街那桌》 (30s) ---
                BeginCutsceneFromLobby(full, "event.sz02_trigger_cutscene_table", initiallyHoldSkip: false);
                full.Process(default, 30.05f);
                var snap1Full = full.Session.CaptureSnapshot();
                Vector3 hero1Full = full.World.HeroRoot.position;
                Vector3 boss1Full = full.World.BossRoot.position;

                // Also verify initial-hold guard: holding Skip when Cutscene 1 begins does NOT skip frame 0!
                BeginCutsceneFromLobby(skipped, "event.sz02_trigger_cutscene_table", initiallyHoldSkip: true);
                skipped.Process(new ShizilouInput { SkipOrRetryPressed = true, SkipOrRetryHeld = true }, 0.25f);
                Assert.That(skipped.CutscenePlayer.IsPlaying, Is.True, "触发过场前已按住跳过键未松开时，严禁第 0 帧误跳过");
                skipped.Process(default, Mathf.Max(0.01f, skip1Sec - 0.25f)); // release initial hold and advance to skip1Sec

                // Press Enter + Attack simultaneously to skip at skip1Sec -> must arm dual-key release debounce!
                skipped.Process(new ShizilouInput
                {
                    SkipOrRetryPressed = true,
                    SkipOrRetryHeld = true,
                    AttackPressed = true,
                    AttackHeld = true
                }, 0.02f);

                Assert.That(skipped.CutscenePlayer.IsPlaying, Is.False);
                Assert.That(skipped.Session.AwaitInputRelease, Is.True);
                Assert.That(skipped.Session.CaptureSnapshot(), Is.EqualTo(snap1Full));
                Assert.That(Vector3.Distance(skipped.World.HeroRoot.position, hero1Full), Is.LessThan(0.001f));
                Assert.That(Vector3.Distance(skipped.World.BossRoot.position, boss1Full), Is.LessThan(0.001f));
                Assert.That(skipped.World.MainTableOverturnedRoot.gameObject.activeSelf, Is.True);
                Assert.That(skipped.World.StairGateClosedVisual.gameObject.activeSelf, Is.True);

                // Release Enter ONLY while still holding Attack -> dual-key debounce must STILL block attack!
                int bossHpBeforeHeldAttack = skipped.BuiltInCombat.GetSnapshot().BossHp;
                skipped.BuiltInCombat.SetPositionsForTest(
                    ShizilouMap.Boss2FDuelStart + new Vector3(0f, 0f, 1.2f),
                    ShizilouMap.Boss2FDuelStart);
                skipped.Process(new ShizilouInput { SkipOrRetryHeld = false, AttackPressed = true, AttackHeld = true }, 0.02f);
                Assert.That(skipped.Session.AwaitInputRelease, Is.True, "攻击键尚未松开时双键防抖不得解除");
                Assert.That(skipped.BuiltInCombat.GetSnapshot().BossHp, Is.EqualTo(bossHpBeforeHeldAttack));

                // Release BOTH keys -> debounce clears!
                skipped.Process(default, 0.02f);
                Assert.That(skipped.Session.AwaitInputRelease, Is.False);

                // --- Cutscene 2: 《破窗》 (15s, including mid-air t=6s skip!) ---
                full.BuiltInCombat.ForceBossDamageForTest(160);
                full.Process(default, 15.05f);
                var snap2Full = full.Session.CaptureSnapshot();
                Vector3 hero2Full = full.World.HeroRoot.position;
                Vector3 boss2Full = full.World.BossRoot.position;

                skipped.BuiltInCombat.ForceBossDamageForTest(160);
                skipped.Process(default, skip2Sec);
                skipped.Process(new ShizilouInput { SkipOrRetryPressed = true, SkipOrRetryHeld = true }, 0.02f);

                Assert.That(skipped.CutscenePlayer.IsPlaying, Is.False);
                Assert.That(skipped.Session.CaptureSnapshot(), Is.EqualTo(snap2Full));
                Assert.That(skipped.World.HeroRoot.position.y, Is.EqualTo(ShizilouMap.StreetY).Within(0.001f), "半空跳过《破窗》严禁角色悬空");
                Assert.That(skipped.World.BossRoot.position.y, Is.EqualTo(ShizilouMap.StreetY).Within(0.001f), "半空跳过《破窗》严禁首领悬空");
                Assert.That(Vector3.Distance(skipped.World.HeroRoot.position, hero2Full), Is.LessThan(0.001f));
                Assert.That(Vector3.Distance(skipped.World.BossRoot.position, boss2Full), Is.LessThan(0.001f));
                Assert.That(skipped.World.Window2FShatteredRoot.gameObject.activeSelf, Is.True);
                Assert.That(skipped.World.StairReturnSealCollider.enabled, Is.True);
                Assert.That(skipped.World.UpperFloorCeilingSealCollider.enabled, Is.True);
                skipped.Process(default, 0.02f); // release skip key

                // --- Cutscene 3: 《血债还》 (35s) ---
                TriggerFinisherVictory(full);
                full.Process(default, 35.05f);
                var snap3Full = full.Session.CaptureSnapshot();

                TriggerFinisherVictory(skipped);
                skipped.Process(default, skip3Sec);
                skipped.Process(new ShizilouInput { SkipOrRetryPressed = true, SkipOrRetryHeld = true }, 0.02f);

                Assert.That(skipped.CutscenePlayer.IsPlaying, Is.False);
                Assert.That(skipped.Session.CaptureSnapshot(), Is.EqualTo(snap3Full));
                Assert.That(skipped.World.ConstableBadgeOnBench.gameObject.activeSelf, Is.True);
                Assert.That(skipped.World.HeroCangue.gameObject.activeSelf, Is.True);
                Assert.That(skipped.ShownTitleCard, Is.EqualTo("第二回 · 狮子楼 · 血债还"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fullGo);
                UnityEngine.Object.DestroyImmediate(skipGo);
            }
        }

        [Test]
        public void PreviewDefaultZeroFormalSavePollutionAndRepeatClearRewardDeduplication()
        {
            var data = ShizilouData.Load();
            var formalPath = Path.Combine(tempDir, "formal-mainline.json");
            var save = new ShizilouSave(formalPath);

            // 1) preview_default loadouts & zero formal save pollution
            var previewSession = ShizilouSession.CreatePreviewDefault(data, cakeDelivered: true);
            Assert.That(previewSession.IsolatesFormalSave, Is.True);
            Assert.That(previewSession.Loadout.armor, Is.EqualTo("旧护腕"));
            Assert.That(previewSession.Loadout.weapons, Is.EquivalentTo(new[] { "短刀", "拳脚" }));
            Assert.That(previewSession.Loadout.gourd_capacity, Is.EqualTo(5));
            Assert.That(previewSession.Loadout.gourd_heal_per_sip, Is.EqualTo(40));
            Assert.That(previewSession.Loadout.unlocked_moves, Contains.Item("wusong_iron_elbow_counter"));

            CompleteEntireStory(previewSession);
            Assert.That(save.TryWriteFormal(previewSession), Is.False);
            Assert.That(File.Exists(formalPath), Is.False, "preview_default 严禁创建或写入正式主线存档");

            // 2) First formal mainline clear writes once and upgrades progression once
            var progression = new PlayerSaveData();
            progression.CompleteChapter(1);
            var formalSession = ShizilouSession.CreateMainline(data, hasLionTowerLead: true, cakeDelivered: true, progression: progression);
            var firstClearOutcome = CompleteEntireStory(formalSession);
            Assert.That(firstClearOutcome.AddedRewards, Is.EquivalentTo(new[] { ShizilouData.ClearRewardId }));
            Assert.That(save.TryWriteFormal(formalSession, progression), Is.True);
            Assert.That(progression.Gourd.Capacity, Is.EqualTo(6));
            byte[] savedBytes = File.ReadAllBytes(formalPath);

            // Reload formal save: restores SZ05 directly, cannot re-fire Cutscene 3
            Assert.That(save.TryLoadFormal(data, out var reloaded, out var reloadedProg, out var err), Is.True, err);
            Assert.That(reloaded.Objective?.id, Is.EqualTo("objective.chapter2_complete"));
            Assert.That(reloaded.FireEvent("event.sz05_cangue_handoff", "cutscene").Accepted, Is.False);
            Assert.That(reloadedProg.Gourd.Capacity, Is.EqualTo(6));

            // 3) Practice replay with existing clear reward deduplicates reward & leaves formal save untouched
            var practice = ShizilouSession.CreatePracticeReplay(data, cakeDelivered: true,
                existingRewards: new[] { ShizilouData.ClearRewardId });
            var repeatClear = CompleteEntireStory(practice);
            Assert.That(repeatClear.AddedRewards, Is.Empty, "重复通关必须对 reward.chapter2_shizilou_clear 去重");
            Assert.That(save.TryWriteFormal(practice, reloadedProg), Is.False);
            Assert.That(File.ReadAllBytes(formalPath), Is.EqualTo(savedBytes));
        }

        [Test]
        public void CustomCombatBridgePlugsInCleanlyViaInterface()
        {
            var go = new GameObject("EditMode_CustomBridge");
            try
            {
                var preview = go.AddComponent<ShizilouPreview>();
                preview.enabled = false;
                var stubBridge = new StubExternalCombatBridge();
                preview.InitializePreview(cakeDelivered: false, customCombatBridge: stubBridge);

                BeginCutsceneFromLobby(preview, "event.sz02_trigger_cutscene_table", initiallyHoldSkip: false);
                preview.Process(new ShizilouInput { SkipOrRetryPressed = true }, 0.02f);
                preview.Process(default, 0.02f);
                Assert.That(stubBridge.Stage, Is.EqualTo(ShizilouCombatStage.Phase1UpperFloor));

                stubBridge.EmitIronElbow();
                Assert.That(preview.Session.HasFlag("flag.p1_parry_elbow_landed"), Is.True);

                stubBridge.EmitBreakThreshold();
                Assert.That(preview.CutscenePlayer.ActiveCutsceneId, Is.EqualTo(ShizilouData.CutsceneBreakWindowId));
                preview.Process(new ShizilouInput { SkipOrRetryPressed = true }, 0.02f);
                preview.Process(default, 0.02f);
                Assert.That(stubBridge.Stage, Is.EqualTo(ShizilouCombatStage.Phase2Street));

                stubBridge.EmitFinisherVictory();
                Assert.That(preview.CutscenePlayer.ActiveCutsceneId, Is.EqualTo(ShizilouData.CutsceneBloodDebtPaidId));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void BeginCutsceneFromLobby(ShizilouPreview preview, string eventId, bool initiallyHoldSkip)
        {
            preview.Session.VisitSpot(ShizilouMap.SpotLobbyStairs);
            var outcome = preview.Session.FireEvent(eventId, "cutscene", commitCutsceneImmediately: false);
            preview.CutscenePlayer.Begin(outcome.EventId, outcome.TriggeredCutsceneId, initiallyHoldSkip);
        }

        static void TriggerFinisherVictory(ShizilouPreview preview)
        {
            preview.BuiltInCombat.SetPositionsForTest(
                ShizilouMap.BossStreetDuelStart + new Vector3(0f, 0f, 1.4f),
                ShizilouMap.BossStreetDuelStart);
            preview.BuiltInCombat.ForceBossDamageForTest(300);
            Assert.That(preview.CombatBridge.Stage, Is.EqualTo(ShizilouCombatStage.FinisherWindow));
            preview.Process(new ShizilouInput { FinisherPressed = true }, 0.02f);
            Assert.That(preview.CutscenePlayer.ActiveCutsceneId, Is.EqualTo(ShizilouData.CutsceneBloodDebtPaidId));
        }

        static ShizilouEventOutcome CompleteEntireStory(ShizilouSession session)
        {
            session.VisitSpot(ShizilouMap.SpotCrossroad);
            session.VisitSpot(ShizilouMap.SpotLobbyStairs);
            session.FireEvent("event.sz02_trigger_cutscene_table", "cutscene");
            session.FireEvent("event.sz03_p1_break_threshold", "cutscene");
            session.FireEvent("event.sz04_finisher_confirm", "finisher");
            return session.FireEvent("event.sz05_cangue_handoff", "cutscene");
        }

        sealed class StubExternalCombatBridge : IShizilouCombatBridge
        {
            public ShizilouCombatStage Stage { get; private set; }
            public ShizilouWeaponStance CurrentWeaponStance => ShizilouWeaponStance.ShortBlade;
            public bool IsDangerOrFinisherActive { get; private set; }

            public event Action Phase1BreakWindowThresholdReached;
            public event Action Phase2FinisherVictoryConfirmed;
            public event Action HeroDefeated;
            public event Action<bool> DangerOrFinisherSilenceChanged;
            public event Action<ShizilouWeaponStance> WeaponStanceSwitched;
            public event Action ParryIronElbowCounterLanded;
            public event Action ScreenOrSideTableSmashed;
            public event Action HiddenDartEvadedOrDeflected;
            public event Action StreetDartVolleyTriggered;

            public void EnterPhase1(Vector3 heroStart, Vector3 bossStart, int gourdCapacity, int gourdHealPerSip, bool restoreProps)
                => Stage = ShizilouCombatStage.Phase1UpperFloor;

            public void EnterPhase2(Vector3 heroStart, Vector3 bossStart, int minGuaranteedSips)
                => Stage = ShizilouCombatStage.Phase2Street;

            public void SuspendForCutscene() => Stage = ShizilouCombatStage.Inactive;

            public void TickCombat(in ShizilouCombatInput input, float deltaTime)
            {
                if (input.SwitchWeaponPressed) WeaponStanceSwitched?.Invoke(ShizilouWeaponStance.Unarmed);
            }

            public ShizilouCombatHudSnapshot GetSnapshot() => new ShizilouCombatHudSnapshot(
                Stage, CurrentWeaponStance, ShizilouBossCue.None,
                ShizilouMap.Hero2FDuelStart, Quaternion.identity,
                ShizilouMap.Boss2FDuelStart, Quaternion.identity,
                100, 100, 5, 5, 40, 0, 100, 100, 0, 100, IsDangerOrFinisherActive, false, false, 0f, 2, true, false, Vector3.zero);

            public void EmitIronElbow() => ParryIronElbowCounterLanded?.Invoke();
            public void EmitBreakThreshold() => Phase1BreakWindowThresholdReached?.Invoke();
            public void EmitFinisherVictory() => Phase2FinisherVictoryConfirmed?.Invoke();
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Xingzhe.Player;
using Xingzhe.Progression;
using Xingzhe.Shizilou.Editor;

namespace Xingzhe.Shizilou.Tests.EditMode
{
    public sealed class ShizilouEditModeTests
    {
        private ShizilouCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _catalog = ShizilouCatalog.LoadDefault();
        }

        [Test]
        public void ResourceCopiesMatchDocsSourceByteForByte_AndContractIsComplete()
        {
            string docsDir = ShizilouCatalog.ResolveDocsDirectory();
            Assert.That(docsDir, Is.Not.Null.And.Not.Empty, "应能定位仓库 docs/狮子楼_血债还 目录");

            string resDir = Path.Combine(Application.dataPath, "_Project", "Shizilou", "Resources", "Shizilou");
            var pairs = new (string docsFile, string resFile, string resourceLoadKey)[]
            {
                ("点位与对白.json", "点位与对白.json", "Shizilou/点位与对白"),
                ("临街那桌.srt", "临街那桌.srt.txt", "Shizilou/临街那桌.srt"),
                ("破窗.srt", "破窗.srt.txt", "Shizilou/破窗.srt"),
                ("血债还.srt", "血债还.srt.txt", "Shizilou/血债还.srt")
            };

            foreach ((string docsFile, string resFile, string loadKey) in pairs)
            {
                byte[] expectedBytes = File.ReadAllBytes(Path.Combine(docsDir, docsFile));
                byte[] actualDiskBytes = File.ReadAllBytes(Path.Combine(resDir, resFile));
                Assert.That(actualDiskBytes, Is.EqualTo(expectedBytes), $"{resFile} 与 docs/狮子楼_血债还/{docsFile} 字节必须 100% 一致");

                TextAsset loaded = Resources.Load<TextAsset>(loadKey);
                Assert.That(loaded, Is.Not.Null, $"Resources.Load({loadKey}) 必须可正常加载");
                Assert.That(loaded.bytes, Is.EqualTo(expectedBytes), $"Resources({loadKey}) 内容必须与源文件字节严格一致");
            }

            Assert.That(_catalog.Spots.Count, Is.EqualTo(7));
            Assert.That(_catalog.Checkpoints.Count, Is.EqualTo(2));
            Assert.That(_catalog.Cutscenes.Count, Is.EqualTo(3));
            Assert.That(_catalog.Dialogue.Count, Is.EqualTo(19));
            Assert.That(_catalog.Events.Count, Is.EqualTo(18));
            Assert.That(_catalog.SrtByCutscene["cutscene.window_table"].Count, Is.EqualTo(10));
            Assert.That(_catalog.SrtByCutscene["cutscene.break_window"].Count, Is.EqualTo(5));
            Assert.That(_catalog.SrtByCutscene["cutscene.blood_debt_paid"].Count, Is.EqualTo(5));

            foreach (ShizilouDialogueRow line in _catalog.Dialogue.Values)
            {
                Assert.That(line.text.Length, Is.LessThanOrEqualTo(18), $"{line.id} 超过 18 字上限");
                Assert.That(line.duration_ms, Is.InRange(1800, 3600), $"{line.id} 时长超出 1.8–3.6s");
            }
        }

        [Test]
        public void AllProjectMetaGuidsAreValid32HexAndGloballyUnique()
        {
            var guidRegex = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
            string[] metaFiles = Directory.GetFiles(Application.dataPath, "*.meta", SearchOption.AllDirectories);
            Assert.That(metaFiles.Length, Is.GreaterThan(50));

            var seen = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string metaPath in metaFiles)
            {
                string content = File.ReadAllText(metaPath);
                Match match = guidRegex.Match(content);
                Assert.That(match.Success, Is.True, $"缺少合法 32 位十六进制小写 GUID: {metaPath}");
                string guid = match.Groups[1].Value;
                if (seen.TryGetValue(guid, out string existingPath))
                    Assert.Fail($"检测到重复 .meta GUID ({guid}):\n1) {existingPath}\n2) {metaPath}");
                seen[guid] = metaPath;
            }
        }

        [Test]
        public void EntryGate_CakeDeliveryBranching_And_LongWeaponStowOnStairs()
        {
            // Missing prerequisite blocks entry
            var blocked = new ShizilouQuestState(_catalog, new Dictionary<string, bool>());
            blocked.VisitSpot("spot.SZ01_crossroad");
            Assert.That(blocked.HasFlag("flag.shizilou_entered"), Is.False);
            Assert.That(blocked.ActiveObjective, Is.Null);

            // Accepted-but-undelivered cake in save bridge evaluates strictly to false
            var undeliveredStore = new InMemoryShizilouSaveStore();
            ShizilouSaveBridge.SeedUpstreamMainlineInStore(
                undeliveredStore, lionTowerLead: true, cakeDelivered: false, cakeOfferedButUndelivered: true, hasLongStaff: true);
            var bridge = new ShizilouSaveBridge(undeliveredStore);
            Assert.That(bridge.HasUpstreamLionTowerLead(), Is.True);
            Assert.That(bridge.ReadUpstreamCakeDelivered(), Is.False, "接单未交一律按未送饼 false 处理");

            // Undelivered route: shoemaker does NOT greet or allow interaction
            var undeliveredQuest = new ShizilouQuestState(_catalog, new Dictionary<string, bool>
            {
                ["fact.lion_tower_lead"] = true,
                ["fact.cake_delivered"] = false
            }, bridge.ReadMainlineLoadout());
            undeliveredQuest.VisitSpot("spot.SZ01_crossroad");
            Assert.That(undeliveredQuest.ActiveFieldSubtitle?.LineId, Is.EqualTo("line.sz01_enter_mainline"));
            undeliveredQuest.VisitSpot("spot.SZ01A_shoemaker");
            Assert.That(undeliveredQuest.ActiveFieldSubtitle, Is.Null);
            Assert.That(undeliveredQuest.TryInteract(), Is.Null);

            // Delivered route: shoemaker greets, leaving clears subtitle, returning allows backstair tip, Yunge warns twin blades, SZ02 stows staff
            var deliveredQuest = new ShizilouQuestState(_catalog, new Dictionary<string, bool>
            {
                ["fact.lion_tower_lead"] = true,
                ["fact.cake_delivered"] = true
            }, bridge.ReadMainlineLoadout());
            var sim = new ShizilouCombatSimulation(deliveredQuest);
            Assert.That(deliveredQuest.ActiveFieldSubtitle?.LineId, Is.EqualTo("line.sz01_enter_mainline"));

            deliveredQuest.VisitSpot("spot.SZ01A_shoemaker");
            Assert.That(deliveredQuest.ActiveFieldSubtitle?.LineId, Is.EqualTo("line.sz01_shoe_hail"));
            deliveredQuest.VisitSpot("spot.SZ01_crossroad");
            Assert.That(deliveredQuest.ActiveFieldSubtitle, Is.Null, "离开点位即时消隐字幕");

            deliveredQuest.VisitSpot("spot.SZ01A_shoemaker");
            Assert.That(deliveredQuest.TryInteract().HasValue, Is.True);
            Assert.That(deliveredQuest.HasFlag("flag.heard_shoemaker_tip"), Is.True);

            deliveredQuest.VisitSpot("spot.SZ01B_yunge_corner");
            Assert.That(deliveredQuest.TryInteract().HasValue, Is.True);
            Assert.That(deliveredQuest.HasFlag("flag.asked_yunge_window"), Is.True);

            // Walk into SZ02 lobby and up the 14-step stairs: long staff stowed, FOV 62 -> 56, stair talk -> silenced on Cutscene 1 trigger
            Assert.That(deliveredQuest.LongWeaponStowed, Is.False);
            for (int i = 0; i < 360 && !deliveredQuest.IsCutscenePlaying; i++)
            {
                sim.Tick60Hz(new ShizilouInputFrame { Move = Vector2.up, RunHeld = true });
                if (deliveredQuest.CurrentSpot == "spot.SZ02_lobby_stairs")
                    Assert.That(deliveredQuest.LongWeaponStowed, Is.True, "跨入堂口应自动将哨棒/长棍收归背挂暂隐");
            }

            Assert.That(deliveredQuest.HasFlag("flag.lobby_entered"), Is.True);
            Assert.That(deliveredQuest.HasFlag("flag.stairs_overheard"), Is.True);
            Assert.That(sim.ExplorationCameraFov, Is.LessThan(57.0f), "窄梯登楼过程镜头 FOV 应由 62° 收至 56° 附近");
            Assert.That(deliveredQuest.IsCutscenePlaying, Is.True);
            Assert.That(deliveredQuest.ActiveCutsceneId, Is.EqualTo("cutscene.window_table"));
            Assert.That(deliveredQuest.ActiveFieldSubtitle, Is.Null, "跨过二楼门槛进入片一时即时收掉场上残余字幕");
        }

        [Test]
        public void SixyHzCombat_BladeFistSwitch_GourdHealing_DrunkTiers_And_DodgeFrames()
        {
            var sim = CreateP1CombatSim();
            Assert.That(sim.Stance, Is.EqualTo(WuSongWeaponStance.ShortBlade));
            Assert.That(sim.HeroMaxHp, Is.EqualTo(122)); // 110 base + 12 Old Bracers

            // Close distance to Ximen Qing and land ShortBlade 1st slash, then switch-cancel into Unarmed fast punches
            StepUntilWithinDistance(sim, 1.45f);
            int bossHpBefore = sim.BossHp;
            sim.Tick60Hz(new ShizilouInputFrame { LightAttackPressed = true });
            for (int i = 0; i < 16; i++)
            {
                if (sim.Hitstop.IsFrozen) sim.Tick60Hz(default);
                sim.Tick60Hz(default);
            }
            Assert.That(sim.BossHp, Is.LessThan(bossHpBefore), "短刀斜劈应削减西门庆气血");

            // Switch-cancel into Unarmed during recovery window
            sim.Tick60Hz(new ShizilouInputFrame { SwitchWeaponPressed = true });
            Assert.That(sim.Stance, Is.EqualTo(WuSongWeaponStance.Unarmed), "收招取消窗口应支持切拳脚");

            float postureBeforeFist = sim.BossPosture.Remaining;
            sim.Tick60Hz(new ShizilouInputFrame { LightAttackPressed = true });
            for (int i = 0; i < 14; i++) sim.Tick60Hz(default);
            Assert.That(sim.BossPosture.Remaining, Is.LessThan(postureBeforeFist), "拳脚贴身快打应高效削减架势");

            // Verify Wine Gourd (5 sips x 40 HP) + DrunkSystem tier modifiers + 48f Hiccup at 100 drunk
            sim.ForceStartBossMoveForTest(XimenMoveId.P1_TwinCrossSlash, windupTicks: 4);
            for (int i = 0; i < 6; i++) sim.Tick60Hz(default);
            for (int i = 0; i < 24; i++) sim.Tick60Hz(default); // recover hurt ticks
            int hurtHp = sim.HeroHp;
            Assert.That(hurtHp, Is.LessThan(sim.HeroMaxHp));

            sim.Tick60Hz(new ShizilouInputFrame { DrinkPressed = true });
            Assert.That(sim.GourdSipsRemaining, Is.EqualTo(4));
            Assert.That(sim.HeroHp, Is.EqualTo(Mathf.Min(sim.HeroMaxHp, hurtHp + 40)));
            Assert.That(sim.Drunk.CurrentTier, Is.EqualTo(DrunkTier.Tipsy));
            Assert.That(sim.Drunk.Modifiers.DodgeInvulnerabilityFrames, Is.EqualTo(13), "微醺档位闪避无敌帧应提升至 13f");

            // Drink 3 more times to reach 100 drunk -> triggers 48f hiccup
            sim.Tick60Hz(new ShizilouInputFrame { DrinkPressed = true }); // 60 -> Exhilarated
            Assert.That(sim.Drunk.CurrentTier, Is.EqualTo(DrunkTier.Exhilarated));
            sim.Tick60Hz(new ShizilouInputFrame { DrinkPressed = true }); // 90 -> Wasted
            Assert.That(sim.Drunk.CurrentTier, Is.EqualTo(DrunkTier.Wasted));
            sim.Tick60Hz(new ShizilouInputFrame { DrinkPressed = true }); // 100 -> Hiccup active!
            Assert.That(sim.Drunk.IsHiccupActive, Is.True);
            Assert.That(sim.Drunk.HiccupFramesRemaining, Is.InRange(46, 48));
        }

        [Test]
        public void RedToGoldPerfectParry_TriggersHitstop_PostureLoss_And_IronElbowCounter()
        {
            var sim = CreateP1CombatSim();
            StepUntilWithinDistance(sim, 1.75f);
            sim.Quest.AdvanceFieldSubtitlesMs(5000); // clear opening line so elbow line can be inspected directly

            // Start parriable twin-blade cross slash with 20 ticks windup (ticks 20..13 RedTell, ticks 12..1 GoldWindow)
            sim.ForceStartBossMoveForTest(XimenMoveId.P1_TwinCrossSlash, windupTicks: 20);
            Assert.That(sim.CurrentBossParryCue, Is.EqualTo(BossParryCue.RedTell));

            for (int i = 0; i < 9; i++) sim.Tick60Hz(default);
            Assert.That(sim.CurrentBossParryCue, Is.EqualTo(BossParryCue.GoldWindow), "进入末 12 帧应转为金光弹反窗口");

            float postureBeforeParry = sim.BossPosture.Remaining;
            bool sawHitstop = false;
            for (int i = 0; i < 14; i++)
            {
                sim.Tick60Hz(new ShizilouInputFrame
                {
                    GuardPressed = (i == 0),
                    GuardHeld = true
                });
                if (sim.Hitstop.IsFrozen) sawHitstop = true;
                if (sim.CanExecuteIronElbow) break;
            }

            Assert.That(sawHitstop, Is.True, "Perfect Parry 必须触发 Hitstop 顿帧");
            Assert.That(sim.CanExecuteIronElbow, Is.True, "弹反成功后应开启铁肘反击窗口");
            Assert.That(sim.BossPosture.Remaining, Is.EqualTo(postureBeforeParry - XimenPostureModel.PerfectParryLoss).Within(0.1f));

            // Consume hitstop frames and press Light Attack to execute Iron Elbow Counter
            while (sim.Hitstop.IsFrozen) sim.Tick60Hz(default);

            int hpBeforeElbow = sim.BossHp;
            float postureBeforeElbow = sim.BossPosture.Remaining;
            sim.Tick60Hz(new ShizilouInputFrame { LightAttackPressed = true });
            for (int i = 0; i < 16; i++) sim.Tick60Hz(default);

            Assert.That(sim.BossHp, Is.LessThan(hpBeforeElbow));
            Assert.That(sim.BossPosture.Remaining, Is.LessThan(postureBeforeElbow), "铁肘反击应大幅削减西门庆架势");
            Assert.That(sim.Quest.HasFlag("flag.p1_parry_elbow_landed"), Is.True);
            Assert.That(sim.Quest.ActiveFieldSubtitle?.LineId, Is.EqualTo("line.sz03_elbow_counter"));
        }

        [Test]
        public void P1ScreensBlockHiddenDarts_ShatterOnSecondHit_ThrowableProps_And_45PercentBreakWindow()
        {
            var sim = CreateP1CombatSim();
            sim.Quest.AdvanceFieldSubtitlesMs(5000);

            // Position Hero behind west folding screen relative to Boss so Ximen's dart hits the screen
            ShizilouArenaProp westScreen = sim.P1Props.First(p => p.Id == "prop.screen_west");
            Assert.That(westScreen.Durability, Is.EqualTo(2));

            // Damage west screen via projectile block + second impact -> shatters on 2nd hit
            sim.ForceStartBossMoveForTest(XimenMoveId.P1_HiddenSleeveDart, windupTicks: 2);
            // Move hero behind westScreen (-1.55, 3.9, 6.4) while boss is at (0, 3.9, 2.55) -> line passes near (-1.0, 5.1) within screen width!
            for (int i = 0; i < 24; i++)
                sim.Tick60Hz(new ShizilouInputFrame { Move = new Vector2(-1f, 0f) });

            sim.ForceStartBossMoveForTest(XimenMoveId.P1_HiddenSleeveDart, windupTicks: 1);
            for (int i = 0; i < 30; i++) sim.Tick60Hz(default);

            Assert.That(westScreen.Durability, Is.EqualTo(1), "木屏风替武松挡下一次暗器后耐久减 1");
            Assert.That(sim.Quest.HasFlag("flag.p1_hidden_dart_warned"), Is.True);

            // Clear combat_cue subtitle so ambient screen-smash subtitle can also be observed
            sim.Quest.AdvanceFieldSubtitlesMs(4000);

            // Second dart hits the same screen -> durability 0 -> shatters and sets flag.p1_screen_smashed
            sim.ForceStartBossMoveForTest(XimenMoveId.P1_ThrowWineCup, windupTicks: 1);
            for (int i = 0; i < 35; i++) sim.Tick60Hz(default);

            Assert.That(westScreen.Durability, Is.EqualTo(0), "受 2 次打击后木屏风应碎裂");
            Assert.That(sim.Quest.HasFlag("flag.p1_screen_smashed"), Is.True);
            Assert.That(sim.Quest.ActiveFieldSubtitle?.LineId, Is.EqualTo("line.sz03_screen_smash"));

            // Walk to wine jar and press E to pick up, then E to throw & apply wine-soaked vulnerability
            ShizilouArenaProp jar = sim.P1Props.First(p => p.Id == "prop.wine_jar_2");
            DriveHeroToXZ(sim, jar.Position.x, jar.Position.z);
            sim.Tick60Hz(new ShizilouInputFrame { InteractPressed = true });
            Assert.That(sim.HeldProp, Is.SameAs(jar));
            sim.Tick60Hz(new ShizilouInputFrame { InteractPressed = true });
            while (sim.Hitstop.IsFrozen) sim.Tick60Hz(default);
            Assert.That(sim.HeldProp, Is.Null);
            Assert.That(sim.IsBossWineSoaked, Is.True);

            // Push Ximen Qing P1 HP down to <= 45% -> immediately triggers Cutscene 2 (破窗)
            int thresholdDamage = sim.BossHp - Mathf.FloorToInt(sim.BossMaxHp * 0.44f);
            sim.ApplyDamageAndPostureToBoss(thresholdDamage, postureDamage: 15f, stunTicks: 10, knockback: 0.1f, canInterruptBossMove: true);
            Assert.That(sim.Quest.IsCutscenePlaying, Is.True);
            Assert.That(sim.Quest.ActiveCutsceneId, Is.EqualTo("cutscene.break_window"));
            Assert.That(sim.Projectiles.Count, Is.Zero, "切入片二《破窗》必须立即销毁场上残留飞行暗器");
        }

        [Test]
        public void FourTierSubtitlePriority_DangerSuppression_And_ManualRedDotFinisher()
        {
            var sim = CreateP2CombatSim();

            // P2 start enqueued combat_cue (rank 3). Ambient (rank 1) must NOT interrupt combat_cue (rank 3).
            Assert.That(sim.Quest.ActiveFieldSubtitle?.LineId, Is.EqualTo("line.sz04_crowd_gasp"));
            bool ambientAccepted = sim.Quest.EnqueueFieldLines(new[] { "line.sz01_shoe_hail" }, "ambient");
            Assert.That(ambientAccepted, Is.False, "ambient(1) 不得打断 combat_cue(3)");

            // Start Ximen Qing P2 unblockable Red 危 attack -> immediately silences active subtitle and blocks new ones!
            sim.ForceStartBossMoveForTest(XimenMoveId.P2_DangerScissorLeap, windupTicks: 20);
            Assert.That(sim.IsBossDangerMoveActive, Is.True);
            Assert.That(sim.Quest.DangerOrFinisherActive, Is.True);
            Assert.That(sim.Quest.ActiveFieldSubtitle, Is.Null, "危招读招窗口必须即时消隐场上字幕");
            Assert.That(sim.Quest.FireImmediate("event.sz04_dart_volley", "combat_signal", "ximen_dart_volley")?.NewFlags.Count ?? 0, Is.GreaterThanOrEqualTo(0));
            Assert.That(sim.Quest.ActiveFieldSubtitle, Is.Null, "危招窗口期间新触发的战斗短句不得弹出遮挡视线");

            // Verify normal Guard gets crushed by unblockable Red 危 attack
            StepUntilWithinDistance(sim, 1.85f);
            sim.ForceStartBossMoveForTest(XimenMoveId.P2_DangerSweepSlash, windupTicks: 3);
            int hpBeforeDanger = sim.HeroHp;
            for (int i = 0; i < 6; i++)
                sim.Tick60Hz(new ShizilouInputFrame { GuardPressed = (i == 0), GuardHeld = true });
            Assert.That(sim.HeroHp, Is.LessThan(hpBeforeDanger - 20), "红光危招不可普通格挡或弹反");

            while (sim.Hitstop.IsFrozen) sim.Tick60Hz(default);
            for (int i = 0; i < 30; i++) sim.Tick60Hz(default);

            // Reduce Ximen P2 HP to 0 -> enters kneeling Finisher Red-Dot window (NEVER auto-kills!)
            sim.Quest.EnqueueFieldLines(new[] { "line.sz04_p2_open" }, "combat_cue");
            Assert.That(sim.Quest.ActiveFieldSubtitle, Is.Not.Null);
            sim.ApplyDamageAndPostureToBoss(sim.BossHp + 50, postureDamage: 40f, stunTicks: 20, knockback: 0f, canInterruptBossMove: true);

            Assert.That(sim.IsFinisherWindowOpen, Is.True, "气血归零必须进入终局红点处决窗口而非直接播片");
            Assert.That(sim.Quest.HasFlag("flag.p2_finisher_confirmed"), Is.False);
            Assert.That(sim.Quest.DangerOrFinisherActive, Is.True);
            Assert.That(sim.Quest.ActiveFieldSubtitle, Is.Null, "终局破防红点处决窗口必须强制消隐非过场字幕");

            // Let Finisher window time out without pressing R -> Ximen Qing recovers HP & posture to keep fighting!
            int timeoutTicks = sim.FinisherWindowTicksRemaining + 2;
            for (int i = 0; i < timeoutTicks; i++) sim.Tick60Hz(default);
            Assert.That(sim.IsFinisherWindowOpen, Is.False);
            Assert.That(sim.BossHp, Is.GreaterThan(0), "超时未按处决键时西门庆应恢复少量气血继续缠斗");
            Assert.That(sim.Quest.HasFlag("flag.p2_finisher_confirmed"), Is.False);

            // Knock him back into Finisher Red-Dot window and press R (FinisherPressed) within 2.0m -> confirms finisher & launches Cutscene 3!
            StepUntilWithinDistance(sim, 1.55f);
            sim.ApplyDamageAndPostureToBoss(sim.BossHp + 20, postureDamage: 50f, stunTicks: 20, knockback: 0f, canInterruptBossMove: true);
            Assert.That(sim.IsFinisherWindowOpen, Is.True);

            sim.Tick60Hz(new ShizilouInputFrame { FinisherPressed = true });
            Assert.That(sim.Quest.HasFlag("flag.p2_finisher_confirmed"), Is.True);
            Assert.That(sim.Quest.IsCutscenePlaying, Is.True);
            Assert.That(sim.Quest.ActiveCutsceneId, Is.EqualTo("cutscene.blood_debt_paid"));
        }

        [TestCase(2f, 1f, 3f)]
        [TestCase(22f, 6f, 26f)]
        [TestCase(28f, 14f, 33f)]
        public void CutsceneSkipAtAnySecond_MatchesNaturalCompletion100Percent_And_DebouncesHeldKeys(
            float skipCut1Sec, float skipCut2Sec, float skipCut3Sec)
        {
            // Reference session: full natural playback of all 3 cutscenes (30s, 15s, 35s)
            var fullQuest = new ShizilouQuestState(_catalog, new Dictionary<string, bool> { ["fact.lion_tower_lead"] = true });
            var fullSim = new ShizilouCombatSimulation(fullQuest);
            fullQuest.VisitSpot("spot.SZ02_lobby_stairs");
            Assert.That(fullQuest.BeginCutscene("event.sz02_trigger_cutscene_table"), Is.True);
            AdvanceCutsceneSeconds(fullSim, 30.5f);
            ShizilouStateSnapshot snapAFull = fullQuest.CaptureSnapshot();

            fullSim.TriggerP1BreakWindowCutscene();
            AdvanceCutsceneSeconds(fullSim, 15.5f);
            ShizilouStateSnapshot snapBFull = fullQuest.CaptureSnapshot();

            fullSim.EnterBossFinisherKneelingWindow();
            StepUntilWithinDistance(fullSim, 1.5f);
            fullSim.Tick60Hz(new ShizilouInputFrame { FinisherPressed = true });
            AdvanceCutsceneSeconds(fullSim, 35.5f);
            ShizilouStateSnapshot snapEndFull = fullQuest.CaptureSnapshot();

            // Skipped session: skip at arbitrary seconds (including mid-air 6s in Cutscene 2!)
            var skipQuest = new ShizilouQuestState(_catalog, new Dictionary<string, bool> { ["fact.lion_tower_lead"] = true });
            var skipSim = new ShizilouCombatSimulation(skipQuest);
            skipQuest.VisitSpot("spot.SZ02_lobby_stairs");

            // Also verify held skip key on cutscene entry does NOT accidentally skip frame 0
            Assert.That(skipQuest.BeginCutscene("event.sz02_trigger_cutscene_table", skipHeldAtStart: true), Is.True);
            skipSim.Tick60Hz(new ShizilouInputFrame { SkipOrRetryPressed = true, SkipOrRetryHeld = true });
            Assert.That(skipQuest.IsCutscenePlaying, Is.True, "触发过场瞬间正按住跳过键时不得在第 0 帧误跳过");
            skipSim.Tick60Hz(default); // release key

            AdvanceCutsceneSeconds(skipSim, skipCut1Sec);
            skipSim.Tick60Hz(new ShizilouInputFrame { SkipOrRetryPressed = true, SkipOrRetryHeld = true });
            Assert.That(skipQuest.IsCutscenePlaying, Is.False);
            Assert.That(skipQuest.AwaitInputRelease, Is.True, "跳过过场落入战斗帧必须置位 awaitInputRelease 防抖");
            Assert.That(skipQuest.CaptureSnapshot(), Is.EqualTo(snapAFull), $"片一在第 {skipCut1Sec}s 跳过终态与完播不一致");

            // While skip key is still held, attack input must be suppressed by debounce!
            skipSim.Tick60Hz(new ShizilouInputFrame { SkipOrRetryHeld = true, LightAttackPressed = true, LightAttackHeld = true });
            Assert.That(skipSim.IsHeroAttacking, Is.False, "未松开跳过键前必须拦截首帧挥刀输入");
            skipSim.Tick60Hz(default); // release all keys
            Assert.That(skipQuest.AwaitInputRelease, Is.False);

            // Cutscene 2 skip (e.g. 6s mid-air fall -> must snap cleanly to y = 0.00m on 1F street and seal 2F!)
            skipSim.TriggerP1BreakWindowCutscene();
            AdvanceCutsceneSeconds(skipSim, skipCut2Sec);
            skipSim.Tick60Hz(new ShizilouInputFrame { SkipOrRetryPressed = true, SkipOrRetryHeld = true });
            Assert.That(skipQuest.CaptureSnapshot(), Is.EqualTo(snapBFull), $"片二在第 {skipCut2Sec}s 跳过终态与完播不一致");
            Assert.That(skipSim.HeroPosition.y, Is.EqualTo(0f).Within(0.001f), "半空跳过片二必须吸附落定一楼街面 0.00m");
            Assert.That(skipSim.BossPosition.y, Is.EqualTo(0f).Within(0.001f));
            Assert.That(skipQuest.UpperFloorLocked, Is.True);
            Assert.That(skipQuest.VisitSpot("spot.SZ03_2f_window_table"), Is.False, "二楼碰撞层封锁后不可逆回");
            skipSim.Tick60Hz(default); // release keys

            // Finisher -> Cutscene 3 skip
            skipSim.EnterBossFinisherKneelingWindow();
            StepUntilWithinDistance(skipSim, 1.5f);
            skipSim.Tick60Hz(new ShizilouInputFrame { FinisherPressed = true });
            AdvanceCutsceneSeconds(skipSim, skipCut3Sec);
            skipSim.Tick60Hz(new ShizilouInputFrame { SkipOrRetryPressed = true, SkipOrRetryHeld = true });
            Assert.That(skipQuest.CaptureSnapshot(), Is.EqualTo(snapEndFull), $"片三在第 {skipCut3Sec}s 跳过终态与完播不一致");
        }

        [Test]
        public void CheckpointA_And_CheckpointB_RetryDirectlyWithoutReplayingCutscenesOrRegressingFloors()
        {
            var sim = CreateP1CombatSim();

            // Consume 2 gourd sips, break a screen, set P1 elbow flag, then lose all HP in P1
            sim.Tick60Hz(new ShizilouInputFrame { DrinkPressed = true });
            sim.Tick60Hz(new ShizilouInputFrame { DrinkPressed = true });
            sim.P1Props[0].Durability = 0;
            sim.Quest.FireImmediate("event.sz03_parry_elbow", "combat_signal", "parry_iron_elbow");
            Assert.That(sim.Quest.HasFlag("flag.p1_parry_elbow_landed"), Is.True);

            while (sim.HeroHp > 0)
            {
                sim.ForceStartBossMoveForTest(XimenMoveId.P1_TwinCrossSlash, windupTicks: 1);
                for (int i = 0; i < 6; i++) sim.Tick60Hz(default);
            }
            Assert.That(sim.IsHeroDefeated, Is.True);

            // Press Enter to retry from Checkpoint A
            sim.Tick60Hz(new ShizilouInputFrame { SkipOrRetryPressed = true });
            sim.Tick60Hz(default);
            Assert.That(sim.Quest.CurrentSpot, Is.EqualTo("spot.SZ03_2f_window_table"));
            Assert.That(sim.Quest.IsCutscenePlaying, Is.False, "检查点 A 重试绝不重播片一");
            Assert.That(sim.HeroHp, Is.EqualTo(sim.HeroMaxHp));
            Assert.That(sim.GourdSipsRemaining, Is.EqualTo(5), "检查点 A 重试恢复满酒葫芦");
            Assert.That(sim.P1Props[0].Durability, Is.EqualTo(2), "检查点 A 重试恢复二楼屏风完整耐久");
            Assert.That(sim.Quest.MainTableState, Is.EqualTo("overturned"));
            Assert.That(sim.Quest.HasFlag("flag.p1_parry_elbow_landed"), Is.False, "重置本阶段临时战斗短句旗标");

            // Advance into P2 with only 1 gourd sip left, then get defeated in P2 -> Checkpoint B guarantees >= 3 sips & stays on 1F
            for (int s = 0; s < 4; s++)
            {
                sim.Tick60Hz(new ShizilouInputFrame { DrinkPressed = true });
                if (sim.Drunk.IsHiccupActive)
                    for (int h = 0; h < 52; h++) sim.Tick60Hz(default);
            }
            Assert.That(sim.GourdSipsRemaining, Is.EqualTo(1));

            sim.TriggerP1BreakWindowCutscene();
            AdvanceCutsceneSeconds(sim, 15.5f);
            Assert.That(sim.Quest.CurrentSpot, Is.EqualTo("spot.SZ04_street_arena"));

            while (sim.HeroHp > 0)
            {
                sim.ForceStartBossMoveForTest(XimenMoveId.P2_DangerScissorLeap, windupTicks: 1);
                for (int i = 0; i < 6; i++) sim.Tick60Hz(default);
            }
            Assert.That(sim.IsHeroDefeated, Is.True);

            sim.Tick60Hz(new ShizilouInputFrame { SkipOrRetryPressed = true });
            sim.Tick60Hz(default);
            Assert.That(sim.Quest.CurrentSpot, Is.EqualTo("spot.SZ04_street_arena"));
            Assert.That(sim.Quest.UpperFloorLocked, Is.True, "检查点 B 重试二楼持续锁死绝不回退");
            Assert.That(sim.HeroPosition.y, Is.EqualTo(0f).Within(0.001f));
            Assert.That(sim.GourdSipsRemaining, Is.EqualTo(3), "检查点 B 重试保底至少恢复 3 口酒葫芦");
            Assert.That(sim.Quest.HasFlag("flag.p2_retried_once"), Is.True);
            Assert.That(sim.Quest.ActiveFieldSubtitle?.LineId, Is.EqualTo("line.sz04_p2_retry"));
        }

        [Test]
        public void SaveIsolation_PreviewAndPracticeNeverWriteFormalSave_MainlineDeduplicatesClearReward()
        {
            var store = new InMemoryShizilouSaveStore();
            ShizilouSaveBridge.SeedUpstreamMainlineInStore(store, lionTowerLead: true, cakeDelivered: true);
            IReadOnlyDictionary<string, string> baselineStore = store.Snapshot();
            int writesAfterSeed = store.WriteCount;

            // 1. PreviewDefault full clear -> ZERO writes to formal store
            var goPreview = new GameObject("PreviewIsolationTest");
            try
            {
                var ctrl = goPreview.AddComponent<ShizilouDuelController>();
                ctrl.Initialize(ShizilouLaunchMode.PreviewDefault, store);
                Assert.That(ctrl.Quest.IsolatesFormalSave, Is.True);
                Assert.That(ctrl.Quest.Loadout.HasOldBracers, Is.True);
                Assert.That(ctrl.Quest.Loadout.HasIronElbowCounter, Is.True);
                Assert.That(ctrl.Quest.Loadout.GourdCapacity, Is.EqualTo(5));

                ctrl.JumpToCheckpoint("checkpoint.shizilou_street");
                ctrl.Simulation.EnterBossFinisherKneelingWindow();
                StepUntilWithinDistance(ctrl.Simulation, 1.5f);
                ctrl.StepTicks(1, new ShizilouInputFrame { FinisherPressed = true });
                ctrl.StepTicks(2, new ShizilouInputFrame { SkipOrRetryPressed = true });

                Assert.That(ctrl.Quest.HasFlag("flag.cutscene_ending_done"), Is.True);
                Assert.That(store.WriteCount, Is.EqualTo(writesAfterSeed), "preview_default 严禁写入正式主线存档");
                CollectionAssert.AreEquivalent(baselineStore, store.Snapshot());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goPreview);
            }

            // 2. PracticeReplay full clear -> ZERO writes to formal store
            var goPractice = new GameObject("PracticeIsolationTest");
            try
            {
                var ctrl = goPractice.AddComponent<ShizilouDuelController>();
                ctrl.Initialize(ShizilouLaunchMode.PracticeReplay, store);
                Assert.That(ctrl.Quest.IsolatesFormalSave, Is.True);
                ctrl.JumpToCheckpoint("checkpoint.shizilou_street");
                ctrl.Simulation.EnterBossFinisherKneelingWindow();
                StepUntilWithinDistance(ctrl.Simulation, 1.5f);
                ctrl.StepTicks(1, new ShizilouInputFrame { FinisherPressed = true });
                ctrl.StepTicks(2, new ShizilouInputFrame { SkipOrRetryPressed = true });

                Assert.That(ctrl.Quest.HasFlag("flag.cutscene_ending_done"), Is.True);
                Assert.That(store.WriteCount, Is.EqualTo(writesAfterSeed), "practice_replay 严禁污染正式主线存档");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goPractice);
            }

            // 3. Formal Mainline first clear -> unlocks wusong_blade_reversal & upgrades gourd once; second clear deduplicates!
            var goMain1 = new GameObject("MainlineClear1");
            try
            {
                var ctrl = goMain1.AddComponent<ShizilouDuelController>();
                ctrl.Initialize(ShizilouLaunchMode.Mainline, store);
                Assert.That(ctrl.Quest.IsolatesFormalSave, Is.False);
                ctrl.JumpToCheckpoint("checkpoint.shizilou_street");
                ctrl.Simulation.EnterBossFinisherKneelingWindow();
                StepUntilWithinDistance(ctrl.Simulation, 1.5f);
                ctrl.StepTicks(1, new ShizilouInputFrame { FinisherPressed = true });
                ctrl.StepTicks(2, new ShizilouInputFrame { SkipOrRetryPressed = true });

                Assert.That(ctrl.LastClearPersistResult.HasValue, Is.True);
                Assert.That(ctrl.LastClearPersistResult.Value.FirstTimeRewardGranted, Is.True);
                Assert.That(ctrl.LastClearPersistResult.Value.BladeReversalUnlockedNow, Is.True);
                Assert.That(ctrl.LastClearPersistResult.Value.GourdCapacityAfter, Is.EqualTo(6));

                PlayerSaveData savedProg = PlayerSaveData.FromJson(store.ReadString(ShizilouSaveBridge.ProgressionKey));
                Assert.That(savedProg.Moves.IsUnlocked("wusong_blade_reversal"), Is.True);
                Assert.That(savedProg.Gourd.Capacity, Is.EqualTo(6));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goMain1);
            }

            var bridgeVerify = new ShizilouSaveBridge(store);
            var repeatQuest = new ShizilouQuestState(_catalog, new Dictionary<string, bool> { ["fact.lion_tower_lead"] = true });
            repeatQuest.JumpToCheckpointForTuning("checkpoint.shizilou_street");
            repeatQuest.FireImmediate("event.sz04_finisher_confirm", "finisher");
            repeatQuest.FireImmediate("event.sz05_cangue_handoff", "cutscene");
            ShizilouClearPersistResult secondClear = bridgeVerify.PersistChapterClear(repeatQuest);
            Assert.That(secondClear.FirstTimeRewardGranted, Is.False, "重复通关不得重复发放首通奖励");
            Assert.That(secondClear.BladeReversalUnlockedNow, Is.False);
        }

        [Test]
        public void EditorMenus_CreatePreviewAndStandardGreyboxScenesCleanly()
        {
            try
            {
                ShizilouDuelController previewCtrl = ShizilouEditorMenus.CreateShizilouScene(
                    ShizilouLaunchMode.PreviewDefault, "PreviewMenuTest", promptToSaveModified: false);
                Assert.That(previewCtrl, Is.Not.Null);
                Assert.That(previewCtrl.ConfiguredLaunchMode, Is.EqualTo(ShizilouLaunchMode.PreviewDefault));
                Assert.That(previewCtrl.SceneRefs.WorldRoot, Is.Not.Null);
                Assert.That(previewCtrl.SceneRefs.WuHouseBambooCurtain, Is.Not.Null);

                ShizilouDuelController standardCtrl = ShizilouEditorMenus.CreateShizilouScene(
                    ShizilouLaunchMode.Adaptive, "GreyboxMenuTest", promptToSaveModified: false);
                Assert.That(standardCtrl, Is.Not.Null);
                Assert.That(standardCtrl.ConfiguredLaunchMode, Is.EqualTo(ShizilouLaunchMode.Adaptive));
                Assert.That(standardCtrl.SceneRefs.Floor2FCollider, Is.Not.Null);
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private ShizilouCombatSimulation CreateP1CombatSim()
        {
            var quest = new ShizilouQuestState(_catalog, new Dictionary<string, bool>
            {
                ["fact.preview_default"] = true,
                ["fact.cake_delivered"] = true
            });
            var sim = new ShizilouCombatSimulation(quest);
            sim.JumpToCheckpoint("checkpoint.shizilou_2f");
            return sim;
        }

        private ShizilouCombatSimulation CreateP2CombatSim()
        {
            var quest = new ShizilouQuestState(_catalog, new Dictionary<string, bool>
            {
                ["fact.preview_default"] = true
            });
            var sim = new ShizilouCombatSimulation(quest);
            sim.JumpToCheckpoint("checkpoint.shizilou_street");
            return sim;
        }

        private static void AdvanceCutsceneSeconds(ShizilouCombatSimulation sim, float seconds)
        {
            int steps = Mathf.CeilToInt(seconds * 60f);
            for (int i = 0; i < steps && sim.Quest.IsCutscenePlaying; i++)
                sim.Tick60Hz(default);
        }

        private static void StepUntilWithinDistance(ShizilouCombatSimulation sim, float targetDist)
        {
            for (int i = 0; i < 180; i++)
            {
                if (ShizilouCombatSimulation.HorizontalDistance(sim.HeroPosition, sim.BossPosition) <= targetDist)
                    return;
                Vector3 delta = sim.BossPosition - sim.HeroPosition;
                var dir = new Vector2(delta.x, delta.z).normalized;
                sim.Tick60Hz(new ShizilouInputFrame { Move = dir });
            }
        }

        private static void DriveHeroToXZ(ShizilouCombatSimulation sim, float targetX, float targetZ)
        {
            for (int i = 0; i < 200; i++)
            {
                Vector2 delta = new Vector2(targetX - sim.HeroPosition.x, targetZ - sim.HeroPosition.z);
                if (delta.magnitude <= 0.45f)
                    return;
                sim.Tick60Hz(new ShizilouInputFrame { Move = delta.normalized });
            }
        }
    }
}

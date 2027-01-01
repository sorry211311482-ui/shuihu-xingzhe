using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Xingzhe.Arena;
using Xingzhe.Boss;
using Xingzhe.Combat;
using Xingzhe.Player;
using Xingzhe.Presentation;
using Xingzhe.UI;

namespace Xingzhe.Tests.EditMode
{
    public sealed class Pack5IntegrationTests
    {
        private static string RepositoryRoot()
        {
#if UNITY_5_3_OR_NEWER
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
#else
            string project = System.Environment.GetEnvironmentVariable("XINGZHE_PROJECT_PATH")
                ?? Path.GetFullPath("unity-prototype");
#endif
            return Directory.GetParent(project).FullName;
        }

        [Test]
        public void RealManifestResolvesEveryShippedFbxWithTwoHumanoidCandidates()
        {
            string root = RepositoryRoot();
            var entries = BlenderExportManifest.Parse(File.ReadAllText(
                Path.Combine(root, "blender-assets", "exports", "manifest.json")));
            var expected = new List<string>
            {
                "wusong", "jiangmenshen", "arena_pillar", "zuixianju_gatehouse", "baxian_table",
                "wooden_stool", "wine_vat_intact", "wine_vat_broken", "wine_gourd", "wine_jar"
            };
            // The original ten-model export and the complete M3 bundle are both supported.
            var chapterModels = new[] { "qimei_staff", "xingzhe_blade", "wine_stall_awning" };
            if (chapterModels.Any(id => File.Exists(Path.Combine(root, "blender-assets", "exports", id + ".fbx"))))
                expected.AddRange(chapterModels);
            CollectionAssert.AreEquivalent(expected, entries.Select(e => e.name));
            CollectionAssert.AreEquivalent(new[] { "wusong", "jiangmenshen" },
                entries.Where(e => e.IsHumanoid).Select(e => e.name));
            foreach (var entry in entries)
            {
                Assert.That(entry.fbx, Is.EqualTo("blender-assets/exports/" + entry.name + ".fbx"));
                Assert.That(entry.AssetPath, Is.EqualTo("Assets/_Project/Models/" + entry.name + ".fbx"));
                var file = new FileInfo(Path.Combine(root, entry.fbx));
                Assert.That(file.Exists, Is.True, entry.fbx);
                Assert.That(file.Length, Is.EqualTo(entry.fbx_bytes), entry.fbx);
                Assert.That(Math.Min(entry.width_m, Math.Min(entry.height_m, entry.depth_m)), Is.Positive);
            }
        }

        [TestCase("")]
        [TestCase("[]")]
        [TestCase("{ }")]
        [TestCase("[null]")]
        [TestCase("[{")]
        [TestCase("[{}]")]
        public void InvalidManifestFailsBeforeCopy(string json)
        {
            Assert.Throws<InvalidDataException>(() => BlenderExportManifest.Parse(json));
        }

        [Test]
        public void PartialExportIsAllowedButAmbiguousDestinationsAndInvalidBoundsAreRejected()
        {
            const string valid = @"{""name"":""wine_jar"",""fbx"":""blender-assets/exports/wine_jar.fbx"",
                ""fbx_bytes"":100,""width_m"":1,""depth_m"":1,""height_m"":1}";
            Assert.That(BlenderExportManifest.Parse("[" + valid + "]").Single().IsHumanoid, Is.False);
            foreach (string bad in new[]
            {
                valid + "," + valid, valid.Replace("wine_jar", "../wine_jar"),
                valid.Replace("exports/", "blend/"), valid.Replace(".fbx", ".glb"),
                valid.Replace("100", "0"), valid.Replace(@"height_m"":1", @"height_m"":-1")
            })
                Assert.Throws<InvalidDataException>(() => BlenderExportManifest.Parse("[" + bad + "]"), bad);
        }

        [Test]
        public void AnimatorPlayerSampleTracksAttackFreezeAndNewRound()
        {
            var duel = new KuaihuolinEncounter();
            duel.Player.AddDrunk(65);
            duel.Player.Press(PlayerCommand.Light);
            duel.TickFrame(false);
            duel.Player.Hitstop.Request(2);
            duel.TickFrame(false);
            var attack = CombatAnimatorState.Capture(duel.Player);
            Assert.That(attack.StateId, Is.EqualTo((int)PlayerStateType.Attack));
            Assert.That(attack.MoveId, Is.EqualTo((int)PlayerMove.Light1));
            Assert.That(attack.StateFrame, Is.Zero);
            Assert.That(attack.Hitstop, Is.True);
            Assert.That(attack.Drunk01, Is.EqualTo(0.65f));
            Assert.That(attack.Phase, Is.Zero);
            duel.Reset();
            var idle = CombatAnimatorState.Capture(duel.Player);
            Assert.That(idle.StateId, Is.EqualTo((int)PlayerStateType.Locomotion));
            Assert.That(idle.MoveId, Is.Zero);
            Assert.That(idle.Drunk01, Is.Zero);
            Assert.That(idle.Hitstop || idle.Broken || idle.Dead, Is.False);
            duel.Player.TryTakeDamage(new DamageInfo(200));
            Assert.That(CombatAnimatorState.Capture(duel.Player).Dead, Is.True);
        }

        [Test]
        public void AnimatorBossSampleTracksPhaseDangerBreakAndDeath()
        {
            var boss = new JiangMenshenStateMachine();
            boss.TryTakeDamage(new DamageInfo(850));
            var transition = CombatAnimatorState.Capture(boss);
            Assert.That(transition.Phase, Is.EqualTo(3));
            Assert.That(transition.StateId, Is.EqualTo((int)BossState.PhaseTransition));
            for (int i = 0; i < JiangMenshenStateMachine.TransitionFrames; i++)
                boss.TickFrame(hasTarget: false);
            Assert.That(boss.TryStartAttack(BossMove.Charge), Is.True);
            var charge = CombatAnimatorState.Capture(boss);
            Assert.That(charge.MoveId, Is.EqualTo((int)BossMove.Charge));
            Assert.That(charge.Danger, Is.True);
            boss.TryTakeDamage(new DamageInfo(0, 100));
            var broken = CombatAnimatorState.Capture(boss);
            Assert.That(broken.Broken, Is.True);
            Assert.That(broken.Danger, Is.False);
            Assert.That(broken.MoveId, Is.Zero);
            boss.TryExecute();
            Assert.That(CombatAnimatorState.Capture(boss).Dead, Is.True);
        }

        [Test]
        public void AnimatorSeparatesStrikeIndexFromOverallStateFrame()
        {
            var boss = new JiangMenshenStateMachine();
            boss.TryStartAttack(BossMove.TriplePunch);
            for (int i = 0; i < 20; i++) boss.TickFrame();
            var sample = CombatAnimatorState.Capture(boss);
            Assert.That(sample.StateFrame, Is.EqualTo(20));
            Assert.That(sample.StrikeIndex, Is.EqualTo(1));
            Assert.That(sample.MoveId, Is.EqualTo((int)BossMove.TriplePunch));
        }

        [TestCase(CombatCueType.Parry, CombatSound.Ring)]
        [TestCase(CombatCueType.FeintCounter, CombatSound.Ring)]
        [TestCase(CombatCueType.DangerWarning, CombatSound.Clapper)]
        [TestCase(CombatCueType.VatBroken, CombatSound.Shatter)]
        [TestCase(CombatCueType.JarSmashed, CombatSound.Shatter)]
        [TestCase(CombatCueType.Drink, CombatSound.Gulp)]
        [TestCase(CombatCueType.HeavyHit, CombatSound.Impact)]
        [TestCase(CombatCueType.FirstKick, CombatSound.Impact)]
        [TestCase(CombatCueType.SecondKick, CombatSound.Launch)]
        [TestCase(CombatCueType.FinalExecution, CombatSound.Launch)]
        public void MappedAudioHasBoundedNonSilentPcm(CombatCueType cue, CombatSound expected)
        {
            Assert.That(CombatSoundBank.Map(cue), Is.EqualTo(expected));
            var samples = CombatSoundBank.Render(expected);
            Assert.That(samples.Length, Is.InRange(1, CombatSoundBank.SampleRate));
            Assert.That(samples.All(x => Math.Abs(x) <= 1f), Is.True);
            Assert.That(samples.Any(x => Math.Abs(x) > 0.1f), Is.True);
            Assert.That(samples[0], Is.Zero);
            Assert.That(samples[samples.Length - 1], Is.Zero);
        }

        [Test]
        public void SplashAfterBreakingVatDoesNotPlayASecondShatter()
        {
            var duel = new KuaihuolinEncounter();
            var sounds = new List<CombatSound>();
            duel.Cues.Emitted += cue => sounds.Add(CombatSoundBank.Map(cue.Type));
            duel.TryBreakVat(0);
            duel.TryBreakVat(0);
            CollectionAssert.AreEqual(new[] { CombatSound.Shatter, CombatSound.None }, sounds);
            Assert.That(CombatSoundBank.Render(CombatSound.None), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DrinkSoundRequiresTheChargeToBeConsumed(bool interrupt)
        {
            var duel = new KuaihuolinEncounter();
            var frames = new List<int>();
            duel.Cues.Emitted += cue =>
            {
                if (cue.Type == CombatCueType.Drink) frames.Add(cue.Frame);
            };
            duel.Player.Press(PlayerCommand.Drink);
            for (int i = 0; i < 16; i++) duel.TickFrame(false);
            Assert.That(frames, Is.Empty);
            if (interrupt) duel.Player.TryTakeDamage(new DamageInfo(8));
            for (int i = 0; i < 30; i++) duel.TickFrame(false);
            Assert.That(duel.Player.GourdCharges, Is.EqualTo(interrupt ? 4 : 3));
            Assert.That(frames, Is.EqualTo(interrupt ? new int[0] : new[] { 17 }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HeavyImpulseRequiresAnActualHit(bool inReach)
        {
            var duel = new KuaihuolinEncounter();
            var pulse = new CameraImpulse();
            duel.Cues.Emitted += pulse.OnCue;
            if (inReach) duel.SetPositions(new ArenaPoint(0, 0), new ArenaPoint(0, 1));
            duel.Player.Press(PlayerCommand.Heavy);
            for (int i = 0; i < 17; i++) duel.TickFrame(false);
            Assert.That(pulse.Shake > 0, Is.EqualTo(inReach));
            Assert.That(pulse.Fov > 0, Is.EqualTo(inReach));
            if (inReach) Assert.That(duel.Cues.CurrentFrame.Single().Type, Is.EqualTo(CombatCueType.HeavyHit));
        }

        [Test]
        public void KickLaunchPeaksAboveFirstImpactAndDecaysWithoutMovingTheRestPose()
        {
            var duel = new KuaihuolinEncounter();
            var pulse = new CameraImpulse();
            duel.Cues.Emitted += pulse.OnCue;
            duel.RoundReset += pulse.Reset;
            duel.SetPositions(new ArenaPoint(0, 0), new ArenaPoint(0, 1));
            duel.Player.Courage.Add(200);
            duel.Player.Press(PlayerCommand.Finisher);
            for (int i = 0; i < 13; i++) duel.TickFrame(false);
            float first = pulse.Shake;
            Assert.That(first, Is.Positive);
            for (int i = 0; i < 8; i++) duel.TickFrame(false);
            Assert.That(pulse.Shake, Is.GreaterThan(first));
            Assert.That(pulse.Fov, Is.EqualTo(CameraImpulse.MaxFov));
            pulse.Tick(CameraImpulse.Duration / 2);
            Assert.That(pulse.Shake, Is.EqualTo(CameraImpulse.MaxShake / 2).Within(0.00001));
            Assert.That(Math.Sqrt(pulse.X * pulse.X + pulse.Y * pulse.Y), Is.EqualTo(pulse.Shake).Within(0.00001));
            pulse.Tick(CameraImpulse.Duration / 2);
            Assert.That(pulse.Shake, Is.Zero);
            Assert.That(pulse.Fov, Is.Zero);
            duel.TryBreakVat(0);
            Assert.That(pulse.Shake, Is.Positive);
            duel.Reset();
            Assert.That(pulse.Shake, Is.Zero);
        }

        [Test]
        public void RepeatedFrozenSamplesDoNotRetriggerOrExceedCaps()
        {
            var pulse = new CameraImpulse();
            pulse.ObserveHitstop(int.MaxValue);
            Assert.That(pulse.Shake, Is.EqualTo(CameraImpulse.MaxShake));
            Assert.That(pulse.Fov, Is.EqualTo(CameraImpulse.MaxFov));
            pulse.Tick(0.05f);
            float partial = pulse.Shake;
            pulse.ObserveHitstop(int.MaxValue);
            pulse.ObserveHitstop(8);
            pulse.Tick(-1f);
            pulse.Tick(float.NaN);
            Assert.That(pulse.Shake, Is.EqualTo(partial));
            pulse.Tick(1f);
            Assert.That(pulse.Fov, Is.Zero);
            pulse.ObserveHitstop(0);
            pulse.ObserveHitstop(4);
            Assert.That(pulse.Shake, Is.Positive);
        }

        [Test]
        public void HudTracksDelayedHealthCenteredPostureAndUnscaledGhostAcrossReset()
        {
            var duel = new KuaihuolinEncounter();
            var hud = new HudRuntimeState();
            Func<HudViewState> read = () => CombatHudPresenter.Present(CombatHudPresenter.Capture(duel.Player, duel.Boss));
            hud.Reset(read());
            duel.RoundReset += () => hud.Reset(read());
            duel.Player.AddDrunk(85);
            duel.Player.TryTakeDamage(new DamageInfo(40, 30));
            duel.Player.Courage.Add(220);
            duel.Boss.TryTakeDamage(new DamageInfo(330));
            hud.Apply(read());
            Assert.That(hud.View.PlayerHp, Is.EqualTo(72));
            Assert.That(hud.View.PendingBleed, Is.EqualTo(12).Within(0.001));
            Assert.That(hud.View.CourageBead3, Is.EqualTo(20));
            Assert.That(hud.View.DrunkFill, Is.EqualTo(0.85f));
            Assert.That(hud.PlayerPostureLeft, Is.EqualTo(0.35f).Within(0.001));
            Assert.That(hud.PlayerPostureRight, Is.EqualTo(0.65f).Within(0.001));
            Assert.That(hud.BossGhostFill, Is.EqualTo(1f));
            hud.Tick(0.5f);
            Assert.That(hud.BossGhostFill, Is.EqualTo(1090f / 1200f).Within(0.00001f));
            hud.Tick(2);
            Assert.That(hud.BossGhostFill, Is.EqualTo(hud.View.BossHpFill));
            duel.Reset();
            Assert.That(hud.BossGhostFill, Is.EqualTo(1f));
            Assert.That(hud.View.PlayerHp, Is.EqualTo(100));
            Assert.That(hud.View.PendingBleed, Is.Zero);
            Assert.That(hud.View.CourageSlots, Is.Zero);
        }

        [Test]
        public void HudCanReceiveEmptyAndRepeatedSamplesAndRespectsReducedMotion()
        {
            var state = new HudRuntimeState();
            state.Apply(default);
            state.Tick(float.NaN);
            state.Tick(float.PositiveInfinity);
            Assert.That(state.BossGhostFill, Is.Zero);
            var snapshot = new CombatSnapshot(60, 12, 25, 250, 50, DrunkTier.Tipsy,
                3, "Boss", 720, 120, 2, false, canExecute: true);
            var view = CombatHudPresenter.Present(snapshot, reducedMotion: true);
            for (int i = 0; i < 20; i++)
            {
                state.Apply(view);
                state.Tick(1f / 60f);
            }
            Assert.That(state.View.CanExecute, Is.True);
            Assert.That(state.View.BossPhaseDots, Is.EqualTo(2));
            Assert.That(state.BleedAlpha, Is.EqualTo(1f));
            Assert.That(state.CourageAlpha, Is.EqualTo(1f));
        }

#if UNITY_5_3_OR_NEWER
        [Test]
        public void RuntimeCanvasCanBeCreatedUpdatedAndReleasedTwiceInEditMode()
        {
            var owner = new UnityEngine.GameObject("HUD lifecycle");
            var runtime = owner.AddComponent<KuaihuolinHudRuntime>();
            try
            {
                var duel = new KuaihuolinEncounter();
                duel.Player.AddDrunk(85);
                duel.Player.TryTakeDamage(new DamageInfo(50));
                duel.Boss.TryTakeDamage(new DamageInfo(0, 100));
                var view = CombatHudPresenter.Present(CombatHudPresenter.Capture(duel.Player, duel.Boss));
                for (int i = 0; i < 2; i++)
                {
                    runtime.EnsureCanvas();
                    runtime.EnsureCanvas();
                    runtime.Apply(view);
                    Assert.That(runtime.State.View.CanExecute, Is.True);
                    Assert.That(runtime.State.View.ShowPendingBleed, Is.True);
                    runtime.ReleaseCanvas();
                }
            }
            finally
            {
                runtime.ReleaseCanvas();
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void RuntimeHudAcceptsDataBeforeTheCanvasIsCreated()
        {
            var owner = new UnityEngine.GameObject("HUD EditMode");
            try
            {
                var runtime = owner.AddComponent<KuaihuolinHudRuntime>();
                var duel = new KuaihuolinEncounter();
                var view = CombatHudPresenter.Present(CombatHudPresenter.Capture(duel.Player, duel.Boss));
                Assert.DoesNotThrow(() => runtime.Apply(default));
                Assert.DoesNotThrow(() => runtime.Apply(view));
                Assert.That(runtime.State.View.BossHp, Is.EqualTo(1200f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }
#endif
    }
}

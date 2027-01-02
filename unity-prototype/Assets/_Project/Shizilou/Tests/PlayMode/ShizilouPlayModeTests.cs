using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Xingzhe.Shizilou.Tests.PlayMode
{
    public sealed class ShizilouPlayModeTests
    {
        private GameObject _root;
        private InMemoryShizilouSaveStore _isolatedStore;

        [SetUp]
        public void SetUp()
        {
            _isolatedStore = new InMemoryShizilouSaveStore();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
        }

        [UnityTest]
        public IEnumerator TwoStorySpace_ZeroMagentaMaterials_And_2FWindowSightlineToWuHouseCurtain()
        {
            ShizilouDuelController ctrl = CreateController(ShizilouLaunchMode.PreviewDefault);
            yield return null;

            ShizilouSceneRefs refs = ctrl.SceneRefs;
            Assert.That(refs.WorldRoot, Is.Not.Null);
            Assert.That(refs.MainCamera, Is.Not.Null);
            Assert.That(refs.SunLight, Is.Not.Null);
            Assert.That(refs.Floor1FCollider, Is.Not.Null);
            Assert.That(refs.Floor2FCollider, Is.Not.Null);
            Assert.That(refs.WuHouseBambooCurtain, Is.Not.Null);

            // Verify 2F floor height (+3.90m top surface: center 3.75 + 0.15 half height = 3.90m)
            Assert.That(refs.Floor2FCollider.bounds.max.y, Is.EqualTo(3.90f).Within(0.05f));

            // Verify every single Renderer has a valid, supported, non-magenta material in URP / Built-in
            Renderer[] allRenderers = refs.WorldRoot.GetComponentsInChildren<Renderer>(true);
            Assert.That(allRenderers.Length, Is.GreaterThan(80));
            foreach (Renderer r in allRenderers)
            {
                if (!(r is MeshRenderer)) continue;
                Assert.That(r.sharedMaterial, Is.Not.Null, $"Renderer 丢失材质: {r.name}");
                Assert.That(ShizilouWorldBuilder.IsValidNonMagentaMaterial(r.sharedMaterial), Is.True,
                    $"检测到洋红/错误 Shader ({r.sharedMaterial?.shader?.name}): {r.name}");
            }

            // Verify unobstructed visual sightline corridor from 2F open window (+3.90m + eye level) to Zishi Street Wu house 2F bamboo curtain
            Vector3 windowEye = new Vector3(0.4f, 5.15f, 1.70f);
            Vector3 curtainTarget = refs.WuHouseBambooCurtain.position;
            Vector3 dir = curtainTarget - windowEye;
            bool blocked = Physics.Raycast(windowEye, dir.normalized, out RaycastHit hit, dir.magnitude - 0.3f);
            Assert.That(blocked, Is.False, $"二楼临街木窗望向紫石街武家二楼旧竹帘视线被阻挡: {hit.collider?.name}");
        }

        [UnityTest]
        public IEnumerator FullTwoStoryFlow_StairFov_P1ToBreakWindowToP2_FloorCollisionSealing()
        {
            ShizilouDuelController ctrl = CreateController(ShizilouLaunchMode.PreviewDefault);
            yield return null;

            ShizilouSceneRefs refs = ctrl.SceneRefs;
            Assert.That(ctrl.Quest.CurrentSpot, Is.EqualTo("spot.SZ01_crossroad"));
            Assert.That(refs.MainCamera.fieldOfView, Is.EqualTo(62f).Within(0.5f));

            // Walk into SZ02 lobby and climb the 14-step narrow stairs -> camera FOV compresses toward 56° -> triggers Cutscene 1
            float minStairFov = 62f;
            for (int step = 0; step < 360 && !ctrl.Quest.IsCutscenePlaying; step++)
            {
                ctrl.StepTicks(1, new ShizilouInputFrame { Move = Vector2.up, RunHeld = true });
                if (ctrl.Quest.CurrentSpot == "spot.SZ02_lobby_stairs")
                    minStairFov = Mathf.Min(minStairFov, refs.MainCamera.fieldOfView);
            }

            Assert.That(minStairFov, Is.LessThan(58.5f), "登楼过程相机 FOV 应从 62° 平滑收窄");
            Assert.That(ctrl.Quest.ActiveCutsceneId, Is.EqualTo("cutscene.window_table"));

            // Step past 22s in Cutscene 1 to verify main table overturns & stairwell 1.20m gate closes live
            ctrl.StepTicks(23 * 60);
            Assert.That(refs.MainTableOverturned.gameObject.activeSelf, Is.True);
            Assert.That(refs.StairGateCollider.enabled, Is.True);

            // Finish Cutscene 1 -> P1 on 2F (+3.90m), window anti-fall collider active, upper floor NOT sealed yet
            ctrl.StepTicks(8 * 60);
            yield return null;
            Assert.That(ctrl.Simulation.IsBossInP1, Is.True);
            Assert.That(refs.HeroRoot.position.y, Is.EqualTo(3.90f).Within(0.02f));
            Assert.That(refs.WindowBarrierCollider.enabled, Is.True, "P1 期间二楼临街大木窗为硬碰撞防误坠");
            Assert.That(refs.UpperFloorSealCollider.enabled, Is.False);

            // Break P1 <= 45% threshold -> triggers Cutscene 2 (破窗, 15s)
            ctrl.Simulation.TriggerP1BreakWindowCutscene();
            Assert.That(ctrl.Quest.ActiveCutsceneId, Is.EqualTo("cutscene.break_window"));

            // At 3s: 2F window shattered; at 10s: +2.10m bamboo awning collapsed & street barriers closed; at 15s: P2 on 1F & 2F permanently sealed!
            ctrl.StepTicks(3 * 60);
            Assert.That(refs.WindowShatteredGroup.gameObject.activeSelf, Is.True);
            Assert.That(refs.WindowBarrierCollider.enabled, Is.False);

            ctrl.StepTicks(7 * 60);
            Assert.That(refs.AwningCollapsedGroup.gameObject.activeSelf, Is.True);
            Assert.That(refs.StreetBarriersGroup.activeSelf, Is.True);

            ctrl.StepTicks(6 * 60);
            yield return null;

            Assert.That(ctrl.Simulation.IsBossInP2, Is.True);
            Assert.That(ctrl.Quest.UpperFloorLocked, Is.True);
            Assert.That(refs.UpperFloorSealCollider.enabled, Is.True, "落街后二楼碰撞层永久封锁");
            Assert.That(refs.StairRampCollider.enabled, Is.False);
            Assert.That(refs.OuterStairLowerCollider.enabled, Is.False, "外梯下段折损封锁不可攀爬");
            Assert.That(refs.HeroRoot.position.y, Is.EqualTo(0f).Within(0.02f));
            Assert.That(refs.BossRoot.position.y, Is.EqualTo(0f).Within(0.02f));
            Assert.That(ctrl.Quest.VisitSpot("spot.SZ03_2f_window_table"), Is.False);
        }

        [UnityTest]
        public IEnumerator HudAndCutsceneCameras_ParryGold_DangerSilence_RedDotFinisher_And_ChapterClear()
        {
            ShizilouDuelController ctrl = CreateController(ShizilouLaunchMode.PreviewDefault);
            yield return null;

            // Jump to Checkpoint A (2F P1) via tuning entry & verify Gold Parry HUD callout
            ctrl.JumpToCheckpoint("checkpoint.shizilou_2f");
            yield return null;
            Assert.That(ctrl.Hud.IsCombatHudVisible, Is.True);
            Assert.That(ctrl.Hud.RenderedBossHeaderText, Does.Contain("西门庆"));
            Assert.That(ctrl.Hud.RenderedHeroStatsText, Does.Contain("短刀"));

            ctrl.Simulation.ForceStartBossMoveForTest(XimenMoveId.P1_TwinCrossSlash, windupTicks: 10);
            ctrl.StepTicks(1);
            Assert.That(ctrl.Hud.IsParryCalloutVisible, Is.True);
            Assert.That(ctrl.Hud.RenderedParryCalloutText, Does.Contain("弹反"));

            // Jump to Checkpoint B (1F P2) -> verify Danger move shows "危！" AND silences lower-center field subtitle
            ctrl.JumpToCheckpoint("checkpoint.shizilou_street");
            yield return null;
            Assert.That(ctrl.Hud.RenderedFieldSubtitleText, Is.Not.Empty, "P2 开场应有街面动态短句");

            ctrl.Simulation.ForceStartBossMoveForTest(XimenMoveId.P2_DangerScissorLeap, windupTicks: 18);
            ctrl.StepTicks(1);
            Assert.That(ctrl.Hud.IsDangerCalloutVisible, Is.True);
            Assert.That(ctrl.Hud.RenderedDangerCalloutText, Does.Contain("危"));
            Assert.That(ctrl.Hud.RenderedFieldSubtitleText, Is.Empty, "危招期间 HUD 底部非过场字幕必须强制静默消隐");

            // Enter P2 Finisher Red-Dot window -> verify Red-Dot HUD reticle & subtitle silence, then execute manual finisher -> Cutscene 3
            for (int i = 0; i < 180; i++)
            {
                if (ShizilouCombatSimulation.HorizontalDistance(ctrl.Simulation.HeroPosition, ctrl.Simulation.BossPosition) <= 1.6f)
                    break;
                Vector3 d = ctrl.Simulation.BossPosition - ctrl.Simulation.HeroPosition;
                ctrl.StepTicks(1, new ShizilouInputFrame { Move = new Vector2(d.x, d.z).normalized });
            }

            ctrl.Simulation.EnterBossFinisherKneelingWindow();
            ctrl.StepTicks(1);
            Assert.That(ctrl.Hud.IsFinisherCalloutVisible, Is.True);
            Assert.That(ctrl.Hud.RenderedFinisherCalloutText, Does.Contain("破防处决"));
            Assert.That(ctrl.Hud.RenderedFieldSubtitleText, Is.Empty);

            // Player executes Finisher (R / MMB) -> enters Cutscene 3 (血债还, 35s)
            ctrl.StepTicks(1, new ShizilouInputFrame { FinisherPressed = true });
            Assert.That(ctrl.Quest.ActiveCutsceneId, Is.EqualTo("cutscene.blood_debt_paid"));
            Assert.That(ctrl.Hud.IsCombatHudVisible, Is.False, "进入片三《血债还》应隐藏全部战斗 HUD");

            // At 9.5s: SRT line #1 ("武松：这回，不用他们验了。") & blade sheathed
            ctrl.StepTicks(9 * 60 + 30);
            Assert.That(ctrl.Hud.RenderedCutsceneSubtitleText, Does.Contain("不用他们验了"));
            Assert.That(ctrl.SceneRefs.HeroBladeInHand.gameObject.activeSelf, Is.False);

            // Complete remaining Cutscene 3 -> waist badge on bench, wooden cangue locked, chapter title card displayed!
            ctrl.StepTicks(26 * 60);
            yield return null;
            Assert.That(ctrl.Quest.HasFlag("flag.cutscene_ending_done"), Is.True);
            Assert.That(ctrl.SceneRefs.OfficerBadgeOnBench.gameObject.activeSelf, Is.True);
            Assert.That(ctrl.SceneRefs.HeroWoodenCangue.gameObject.activeSelf, Is.True);
            Assert.That(ctrl.Hud.IsTitleCardVisible, Is.True);
            Assert.That(ctrl.Hud.RenderedTitleCardText, Is.EqualTo("第二回 · 狮子楼 · 血债还"));
            Assert.That(_isolatedStore.WriteCount, Is.Zero, "PlayMode 预览全程零存档写入污染");
        }

        private ShizilouDuelController CreateController(ShizilouLaunchMode mode)
        {
            _root = new GameObject("ShizilouPlayModeTestRoot");
            var ctrl = _root.AddComponent<ShizilouDuelController>();
            ctrl.enabled = false; // Deterministic frame stepping via StepTicks
            ctrl.Initialize(mode, _isolatedStore, cakeDeliveredOverride: true);
            return ctrl;
        }
    }
}

using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Xingzhe.ShizilouStory.Tests
{
    public sealed class ShizilouStoryPlayModeTests
    {
        GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root)
                UnityEngine.Object.DestroyImmediate(root);
        }

        [UnityTest]
        public IEnumerator EndToEndPlayModeWalkthroughFromCrossroadToCangueAndZeroMagenta()
        {
            LogAssert.NoUnexpectedReceived();

            var preview = CreatePreview(cakeDelivered: true, loadOptionalModels: true);
            yield return null;

            // Verify zero magenta shaders & pixels at SZ01 crossroad opening
            AssertZeroInvalidOrMagentaMaterials(preview.transform);
            AssertZeroMagentaRenderedPixels(preview.PreviewCamera, "SZ01_Crossroad");

            Assert.That(preview.Session.CurrentSpot, Is.EqualTo(ShizilouMap.SpotCrossroad));
            Assert.That(preview.ShownSubtitle, Does.Contain("二楼临街那桌"));

            // 1. Walk to SZ01A East Shoemaker Stall & interact
            WalkToPlanar(preview, new Vector2(6.40f, 1.80f));
            Assert.That(preview.Session.CurrentSpot, Is.EqualTo(ShizilouMap.SpotShoemaker));
            Assert.That(preview.ShownSubtitle, Does.Contain("留步"));
            preview.Process(new ShizilouInput { InteractPressed = true }, 0.02f);
            Assert.That(preview.Session.HasFlag("flag.heard_shoemaker_tip"), Is.True);
            Assert.That(preview.ShownSubtitle, Does.Contain("闩了后梯"));

            // 2. Walk to SZ01B Diagonal Corner Yun Ge & interact
            WalkToPlanar(preview, new Vector2(3.60f, -3.40f));
            Assert.That(preview.Session.CurrentSpot, Is.EqualTo(ShizilouMap.SpotYunge));
            preview.Process(new ShizilouInput { InteractPressed = true }, 0.02f);
            Assert.That(preview.Session.HasFlag("flag.asked_yunge_window"), Is.True);

            // 3. Walk through Lion Tower 1F doorway into SZ02 Lobby
            WalkToPlanar(preview, new Vector2(0.00f, 2.50f));
            WalkToPlanar(preview, new Vector2(0.00f, 5.80f));
            Assert.That(preview.Session.CurrentSpot, Is.EqualTo(ShizilouMap.SpotLobbyStairs));
            Assert.That(preview.Session.HasFlag("flag.lobby_entered"), Is.True);
            Assert.That(preview.ShownSubtitle, Does.Contain("楼上临街那席"));

            // 4. Climb the 14-step wall staircase: verify mid-stair banquet overhear & narrow FOV -> triggers Cutscene 1 《临街那桌》
            WalkToPlanar(preview, new Vector2(3.72f, 5.90f));
            WalkToPlanar(preview, new Vector2(3.72f, 8.95f));
            Assert.That(preview.Session.HasFlag("flag.stairs_overheard"), Is.True);
            Assert.That(preview.PreviewCamera.fieldOfView, Is.LessThan(61.5f));

            WalkUntilCutsceneStarts(preview, new Vector2(0f, 1f));
            Assert.That(preview.CutscenePlayer.IsPlaying, Is.True);
            Assert.That(preview.CutscenePlayer.ActiveCutsceneId, Is.EqualTo(ShizilouData.CutsceneWindowTableId));
            yield return null;

            // Sample Cutscene 1 《临街那桌》 shots, SRT subtitle, table flip at 22s, and zero-magenta rendering
            StepCutsceneSeconds(preview, 2.0f); // t = 2.0s
            Assert.That(preview.ShownSubtitle, Does.Contain("这不是武都头么"));
            AssertZeroMagentaRenderedPixels(preview.PreviewCamera, "Cutscene1_Shot1_2F");

            StepCutsceneSeconds(preview, 20.5f); // t = 22.5s (after 22s main wine table flip!)
            Assert.That(preview.World.MainTableOverturnedRoot.gameObject.activeSelf, Is.True);
            Assert.That(preview.World.StairGateClosedVisual.gameObject.activeSelf, Is.True);

            StepCutsceneSeconds(preview, 8.0f); // finishes 30s Cutscene 1 -> SZ03 2F Phase 1 Duel
            Assert.That(preview.CutscenePlayer.IsPlaying, Is.False);
            Assert.That(preview.Session.HasCheckpoint(ShizilouData.Checkpoint2FId), Is.True);
            Assert.That(preview.CombatBridge.Stage, Is.EqualTo(ShizilouCombatStage.Phase1UpperFloor));
            yield return null;

            // 5. SZ03 2F Phase 1 Combat: switch short blade <-> unarmed, execute Gold Parry + Iron Elbow counter, break P1 threshold
            preview.Process(new ShizilouInput { SwitchWeaponPressed = true }, 0.03f);
            Assert.That(preview.CombatBridge.CurrentWeaponStance, Is.EqualTo(ShizilouWeaponStance.Unarmed));
            StepCutsceneSeconds(preview, 0.25f);
            for (int c = 0; c < 5; c++) preview.Process(default, 0.05f);
            preview.Process(new ShizilouInput { SwitchWeaponPressed = true }, 0.03f);
            Assert.That(preview.CombatBridge.CurrentWeaponStance, Is.EqualTo(ShizilouWeaponStance.ShortBlade));

            // Move into melee range, wait for Ximen Qing's Gold Parry window, press Parry then Attack for Iron Elbow counter!
            preview.BuiltInCombat.SetPositionsForTest(
                ShizilouMap.Boss2FDuelStart + new Vector3(0f, 0f, 1.7f),
                ShizilouMap.Boss2FDuelStart);
            bool landedElbow = false;
            for (int frame = 0; frame < 120 && !landedElbow; frame++)
            {
                var cue = preview.BuiltInCombat.GetSnapshot().BossCue;
                if (cue == ShizilouBossCue.ParryGoldWindow)
                {
                    preview.Process(new ShizilouInput { ParryPressed = true, ParryHeld = true }, 0.02f);
                    preview.Process(new ShizilouInput { AttackPressed = true }, 0.02f);
                    landedElbow = preview.Session.HasFlag("flag.p1_parry_elbow_landed");
                }
                else
                {
                    preview.Process(default, 0.03f);
                }
            }
            Assert.That(landedElbow, Is.True, "一阶段实机红转金精准格挡接铁肘反击应成功命中并写入旗标");

            // Continue attacking in P1 until Ximen Qing's HP hits <= 45% threshold -> triggers Cutscene 2 《破窗》 (15s)
            for (int i = 0; i < 60 && !preview.CutscenePlayer.IsPlaying; i++)
            {
                preview.BuiltInCombat.SetPositionsForTest(
                    ShizilouMap.Boss2FDuelStart + new Vector3(0f, 0f, 1.6f),
                    ShizilouMap.Boss2FDuelStart);
                preview.Process(new ShizilouInput { AttackPressed = true }, 0.25f);
            }
            Assert.That(preview.CutscenePlayer.IsPlaying, Is.True);
            Assert.That(preview.CutscenePlayer.ActiveCutsceneId, Is.EqualTo(ShizilouData.CutsceneBreakWindowId));
            yield return null;

            // 6. Cutscene 2 《破窗》 (15s, zero black screen): window shatter at 2s, awning crash at 7s, street landing at 12s
            StepCutsceneSeconds(preview, 2.4f);
            Assert.That(preview.World.Window2FShatteredRoot.gameObject.activeSelf, Is.True);
            Assert.That(preview.ShownSubtitle, Does.Contain("疯子"));

            StepCutsceneSeconds(preview, 4.6f); // t = 7.0s
            Assert.That(preview.World.AwningCollapsedRoot.gameObject.activeSelf, Is.True);
            Assert.That(preview.ShownSubtitle, Does.Contain("楼上掉人下来了"));
            AssertZeroMagentaRenderedPixels(preview.PreviewCamera, "Cutscene2_AwningDive");

            StepCutsceneSeconds(preview, 8.5f); // finishes 15s Cutscene 2 -> SZ04 1F Street Duel & Checkpoint B
            Assert.That(preview.CutscenePlayer.IsPlaying, Is.False);
            Assert.That(preview.Session.HasCheckpoint(ShizilouData.CheckpointStreetId), Is.True);
            Assert.That(preview.Session.UpperFloorLocked, Is.True);
            Assert.That(preview.World.StairReturnSealCollider.enabled, Is.True);
            Assert.That(preview.World.UpperFloorCeilingSealCollider.enabled, Is.True);
            Assert.That(preview.Session.VisitSpot(ShizilouMap.Spot2FWindowTable), Is.False);
            Assert.That(preview.World.HeroRoot.position.y, Is.EqualTo(ShizilouMap.StreetY).Within(0.001f));
            Assert.That(preview.CombatBridge.Stage, Is.EqualTo(ShizilouCombatStage.Phase2Street));
            yield return null;

            // 7. SZ04 1F Street Phase 2: verify danger window silences field subtitle, then fight to Finisher red-dot window
            Assert.That(preview.ShownSubtitle, Is.Not.Empty);
            preview.BuiltInCombat.ForceTriggerDangerCueForTest(ShizilouBossCue.UnblockableDangerThrust);
            preview.Hud.Render(preview.Session, preview.CutscenePlayer, preview.CombatBridge);
            Assert.That(preview.ShownSubtitle, Is.Empty, "二阶段危招窗口必须立即隐藏场上对白字幕");
            preview.BuiltInCombat.ForceTriggerDangerCueForTest(ShizilouBossCue.None);

            for (int i = 0; i < 80 && preview.CombatBridge.Stage == ShizilouCombatStage.Phase2Street; i++)
            {
                preview.BuiltInCombat.SetPositionsForTest(
                    ShizilouMap.BossStreetDuelStart + new Vector3(0f, 0f, 1.5f),
                    ShizilouMap.BossStreetDuelStart);
                preview.Process(new ShizilouInput { AttackPressed = true }, 0.25f);
            }
            Assert.That(preview.CombatBridge.Stage, Is.EqualTo(ShizilouCombatStage.FinisherWindow));
            Assert.That(preview.World.BossFinisherRedDot.gameObject.activeSelf, Is.True);
            Assert.That(preview.ShownSubtitle, Is.Empty, "破防红点处决窗口期间必须保持字幕静默");

            // Confirm finisher does NOT auto-trigger without player pressing R, then press R to finish!
            preview.Process(default, 0.30f);
            Assert.That(preview.CombatBridge.Stage, Is.EqualTo(ShizilouCombatStage.FinisherWindow));
            preview.Process(new ShizilouInput { FinisherPressed = true }, 0.02f);

            // 8. Cutscene 3 《血债还》 (35s) -> SZ05 Chapter Closing Title Card 「第二回 · 狮子楼 · 血债还」
            Assert.That(preview.CutscenePlayer.IsPlaying, Is.True);
            Assert.That(preview.CutscenePlayer.ActiveCutsceneId, Is.EqualTo(ShizilouData.CutsceneBloodDebtPaidId));
            Assert.That(preview.Hud.IsCombatHudVisible, Is.False);
            yield return null;

            StepCutsceneSeconds(preview, 3.0f); // 0-6s silent opening wind
            Assert.That(preview.ShownSubtitle, Is.Empty);

            StepCutsceneSeconds(preview, 6.5f); // t = 9.5s: blade sheathed
            Assert.That(preview.World.HeroShortBladeHand.gameObject.activeSelf, Is.False);
            Assert.That(preview.ShownSubtitle, Does.Contain("不用他们验了"));

            StepCutsceneSeconds(preview, 6.0f); // t = 15.5s: looking toward Zishi Street Wu house bamboo curtain
            Assert.That(preview.ShownSubtitle, Does.Contain("门不用留了"));

            StepCutsceneSeconds(preview, 11.0f); // t = 26.5s: Constable badge placed on overturned bench
            Assert.That(preview.World.ConstableBadgeOnBench.gameObject.activeSelf, Is.True);

            StepCutsceneSeconds(preview, 9.0f); // finishes 35s Cutscene 3 -> SZ05
            Assert.That(preview.CutscenePlayer.IsPlaying, Is.False);
            Assert.That(preview.Session.HasFlag("flag.cutscene_ending_done"), Is.True);
            Assert.That(preview.Session.HasReward(ShizilouData.ClearRewardId), Is.True);
            Assert.That(preview.World.HeroCangue.gameObject.activeSelf, Is.True);
            Assert.That(preview.ShownTitleCard, Is.EqualTo("第二回 · 狮子楼 · 血债还"));
            Assert.That(preview.Session.Objective?.id, Is.EqualTo("objective.chapter2_complete"));

            AssertZeroInvalidOrMagentaMaterials(preview.transform);
            AssertZeroMagentaRenderedPixels(preview.PreviewCamera, "SZ05_EndingCrane");
        }

        [UnityTest]
        public IEnumerator PlayModeMidAirBreakWindowSkipSnapsToStreetAndCheckpointBRetryStaysOnStreet()
        {
            var preview = CreatePreview(cakeDelivered: false, loadOptionalModels: false);
            yield return null;

            // Climb directly to Cutscene 1 and skip
            WalkToPlanar(preview, new Vector2(0.00f, 2.50f));
            WalkToPlanar(preview, new Vector2(0.00f, 5.80f));
            WalkToPlanar(preview, new Vector2(3.72f, 5.90f));
            WalkUntilCutsceneStarts(preview, new Vector2(0f, 1f));
            preview.Process(new ShizilouInput { SkipOrRetryPressed = true, SkipOrRetryHeld = true }, 0.02f);
            preview.Process(default, 0.02f);

            // Trigger Cutscene 2 《破窗》 and skip at t = 6.0s (mid-air drop!)
            preview.BuiltInCombat.ForceBossDamageForTest(160);
            Assert.That(preview.CutscenePlayer.ActiveCutsceneId, Is.EqualTo(ShizilouData.CutsceneBreakWindowId));
            StepCutsceneSeconds(preview, 6.0f);
            preview.Process(new ShizilouInput
            {
                SkipOrRetryPressed = true,
                SkipOrRetryHeld = true,
                InteractPressed = true,
                InteractHeld = true
            }, 0.02f);

            Assert.That(preview.CutscenePlayer.IsPlaying, Is.False);
            Assert.That(preview.World.HeroRoot.position.y, Is.EqualTo(ShizilouMap.StreetY).Within(0.001f));
            Assert.That(preview.World.BossRoot.position.y, Is.EqualTo(ShizilouMap.StreetY).Within(0.001f));
            Assert.That(preview.Session.AwaitInputRelease, Is.True);

            // Release both keys, take fatal damage, press Enter to retry Checkpoint B -> stays on 1F street with 2F locked!
            preview.Process(default, 0.02f);
            Assert.That(preview.Session.AwaitInputRelease, Is.False);
            preview.BuiltInCombat.ForceHeroDefeatForTest();
            preview.Process(new ShizilouInput { SkipOrRetryPressed = true }, 0.02f);
            preview.Process(default, 0.02f);

            Assert.That(preview.CombatBridge.Stage, Is.EqualTo(ShizilouCombatStage.Phase2Street));
            Assert.That(preview.Session.CurrentSpot, Is.EqualTo(ShizilouMap.SpotStreetArena));
            Assert.That(preview.Session.UpperFloorLocked, Is.True);
            yield return null;
        }

        ShizilouPreview CreatePreview(bool cakeDelivered, bool loadOptionalModels)
        {
            root = new GameObject("狮子楼 · PlayMode 实机测试根节点");
            var preview = root.AddComponent<ShizilouPreview>();
            preview.enabled = false;

            var optional = new ShizilouOptionalAssets();
#if UNITY_EDITOR
            if (loadOptionalModels)
            {
                optional.StreetModel = AssetDatabase.LoadAssetAtPath<GameObject>(ShizilouPreview.StreetAssetPath);
                optional.WuSongModel = AssetDatabase.LoadAssetAtPath<GameObject>(ShizilouPreview.WuSongAssetPath);
                optional.ShortDaoModel = AssetDatabase.LoadAssetAtPath<GameObject>(ShizilouPreview.ShortDaoAssetPath);
                optional.BracerModel = AssetDatabase.LoadAssetAtPath<GameObject>(ShizilouPreview.BracerAssetPath);
                optional.BowlModel = AssetDatabase.LoadAssetAtPath<GameObject>(ShizilouPreview.BowlAssetPath);
            }
#endif
            preview.InitializePreview(cakeDelivered, optional);
            return preview;
        }

        static void WalkToPlanar(ShizilouPreview preview, Vector2 target)
        {
            for (int i = 0; i < 320; i++)
            {
                var current = new Vector2(preview.HeroPosition.x, preview.HeroPosition.z);
                var delta = target - current;
                if (delta.sqrMagnitude <= 0.04f)
                    return;
                float dt = Mathf.Min(0.05f, Mathf.Max(0.01f, delta.magnitude / 5.8f));
                preview.Process(new ShizilouInput { Move = delta.normalized, RunHeld = true }, dt);
            }
            Assert.Fail($"未能移动到目标坐标 {target}，当前停留在 {preview.HeroPosition}");
        }

        static void WalkUntilCutsceneStarts(ShizilouPreview preview, Vector2 moveDir)
        {
            for (int i = 0; i < 120; i++)
            {
                preview.Process(new ShizilouInput { Move = moveDir.normalized, RunHeld = true }, 0.04f);
                if (preview.CutscenePlayer.IsPlaying)
                    return;
            }
            Assert.Fail($"登楼越过二楼门槛未能触发片一《临街那桌》，当前位置: {preview.HeroPosition}");
        }

        static void StepCutsceneSeconds(ShizilouPreview preview, float totalSeconds)
        {
            float remaining = totalSeconds;
            while (remaining > 0.0001f && preview.CutscenePlayer.IsPlaying)
            {
                float step = Mathf.Min(0.10f, remaining);
                preview.Process(default, step);
                remaining -= step;
            }
        }

        static void AssertZeroInvalidOrMagentaMaterials(Transform sceneRoot)
        {
            bool srpActive = GraphicsSettings.currentRenderPipeline != null;
            var renderers = sceneRoot.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers.Length, Is.GreaterThan(20), "灰盒场景应包含完整的双层狮子楼与街口构件");

            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                Assert.That(mats, Is.Not.Empty, $"Renderer {r.name} 材质数组为空");
                for (int i = 0; i < mats.Length; i++)
                {
                    var mat = mats[i];
                    Assert.That(mat, Is.Not.Null, $"Renderer {r.name} 存在丢失材质 (null)");
                    Assert.That(mat.shader, Is.Not.Null, $"Renderer {r.name} 材质 {mat.name} Shader 为空");
                    Assert.That(mat.shader.isSupported, Is.True, $"Renderer {r.name} Shader {mat.shader.name} 不受支持");
                    Assert.That(mat.shader.name, Is.Not.EqualTo("Hidden/InternalErrorShader"),
                        $"Renderer {r.name} 出现了洋红错误 Shader");
                    if (srpActive)
                    {
                        Assert.That(mat.shader.name, Is.Not.EqualTo("Standard"),
                            $"URP 管线下 Renderer {r.name} 残留了会导致洋红的内置 Standard Shader");
                    }

                    Color tint = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor")
                               : mat.HasProperty("_Color") ? mat.GetColor("_Color")
                               : mat.color;
                    bool isErrorMagentaTint = tint.r > 0.95f && tint.b > 0.95f && tint.g < 0.05f;
                    Assert.That(isErrorMagentaTint, Is.False, $"Renderer {r.name} 材质 {mat.name} 颜色异常呈现洋红");
                }
            }
        }

        static void AssertZeroMagentaRenderedPixels(Camera cam, string label)
        {
            Assert.That(cam, Is.Not.Null);
            // Under -nographics (GraphicsDeviceType.Null), GPU RenderTexture allocation is disabled by Unity;
            // shader/material pipeline integrity is verified above, and full pixel readback runs whenever a GPU device is active.
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;

            const int width = 320;
            const int height = 180;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                var pixels = tex.GetPixels32();
                int magentaPixels = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    var c = pixels[i];
                    if (c.r > 235 && c.b > 235 && c.g < 25)
                        magentaPixels++;
                }

                Assert.That(magentaPixels, Is.Zero, $"实机渲染帧 [{label}] 检测到 {magentaPixels} 个洋红丢失材质像素");
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }
    }
}

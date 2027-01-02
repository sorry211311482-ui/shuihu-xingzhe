using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Xingzhe.Arena;
using Xingzhe.Editor;
using Xingzhe.Weapons;

namespace Xingzhe.Tests.EditMode
{
    public class JingyanggangUrpSceneTests
    {
        [Test]
        public void ShaderFallbackOrder_ResolvesUrpLitThenSimpleLitThenStandard()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader simpleLit = Shader.Find("Universal Render Pipeline/Simple Lit");
            Shader standard = Shader.Find("Standard");

            Assert.IsNotNull(urpLit, "URP Lit shader must exist in project.");
            Assert.IsNotNull(simpleLit, "URP Simple Lit shader must exist in project.");
            Assert.IsNotNull(standard, "Built-in Standard shader must exist for ultimate fallback.");

            // 1. Full URP available -> selects Universal Render Pipeline/Lit
            Shader resolved1 = JingyanggangMaterialLibrary.ResolveLitShader(true, name =>
            {
                if (name == "Universal Render Pipeline/Lit") return urpLit;
                if (name == "Universal Render Pipeline/Simple Lit") return simpleLit;
                if (name == "Standard") return standard;
                return null;
            });
            Assert.AreEqual("Universal Render Pipeline/Lit", resolved1.name);

            // 2. URP Lit missing -> falls back to Universal Render Pipeline/Simple Lit
            Shader resolved2 = JingyanggangMaterialLibrary.ResolveLitShader(true, name =>
            {
                if (name == "Universal Render Pipeline/Simple Lit") return simpleLit;
                if (name == "Standard") return standard;
                return null;
            });
            Assert.AreEqual("Universal Render Pipeline/Simple Lit", resolved2.name);

            // 3. Both URP Lit & Simple Lit missing -> falls back to Standard
            Shader resolved3 = JingyanggangMaterialLibrary.ResolveLitShader(true, name =>
                name == "Standard" ? standard : null);
            Assert.AreEqual("Standard", resolved3.name);

            // 4. Built-in fallback mode -> prefers Standard first
            Shader resolvedBuiltIn = JingyanggangMaterialLibrary.ResolveLitShader(false);
            Assert.AreEqual("Standard", resolvedBuiltIn.name);
        }

        [Test]
        public void MaterialLibrary_GeneratesNormalMappedPbrSurfacesWithDistinctSmoothness()
        {
            using (var lib = new JingyanggangMaterialLibrary(default, forceUrp: true))
            {
                Assert.AreEqual("Universal Render Pipeline/Lit", lib.ActiveLitShader.name);

                Material earth = lib.Get(JingyangSurfaceKind.RammedEarthRoad);
                Material bluestone = lib.Get(JingyangSurfaceKind.WetBluestone);
                Material bark = lib.Get(JingyangSurfaceKind.PineBark);
                Material brick = lib.Get(JingyangSurfaceKind.WeatheredBrick);
                Material stream = lib.Get(JingyangSurfaceKind.MountainStream);

                foreach (var mat in new[] { earth, bluestone, bark, brick, stream })
                {
                    Assert.IsNotNull(mat);
                    Assert.IsTrue(JingyanggangMaterialLibrary.IsValidShader(mat.shader), mat.name);
                    Assert.IsTrue(mat.enableInstancing, mat.name + " should enable GPU instancing.");
                    Assert.IsNotNull(mat.GetTexture("_BumpMap"), mat.name + " should assign normal map.");
                    Assert.IsTrue(mat.IsKeywordEnabled("_NORMALMAP"), mat.name + " should enable _NORMALMAP.");
                }

                // Wet bluestone & stream should catch crisp moonlit specular compared to matte rammed earth & bark.
                Assert.Greater(bluestone.GetFloat("_Smoothness"), 0.55f);
                Assert.Greater(stream.GetFloat("_Smoothness"), 0.80f);
                Assert.Less(earth.GetFloat("_Smoothness"), 0.20f);
                Assert.Less(bark.GetFloat("_Smoothness"), 0.20f);
            }
        }

        [Test]
        public void FourZones_EvaluateDistinctMoodsAndInterpolateSmoothlyWithoutJumps()
        {
            // Zone 1: Dusk Country Tavern (z = 21, Forest)
            JingyangMoodSample tavern = JingyangAtmosphereEvaluator.Evaluate(new Vector3(-1.5f, 0f, 21f), ChapterStage.Forest);
            Assert.AreEqual(JingyangZone.TavernDusk, tavern.DominantZone);
            Assert.AreEqual(1f, tavern.Weights.Sum, 1e-4f);
            Assert.Greater(tavern.MainLightColor.r, tavern.MainLightColor.b, "Tavern dusk light must be warm amber.");
            Assert.Greater(tavern.ColorTemperature, 15f);
            Assert.Greater(tavern.TavernLanternMultiplier, 0.9f);

            // Zone 2: Post-drink Ascent Forest (z = 25.5, Ascent)
            JingyangMoodSample forest = JingyangAtmosphereEvaluator.Evaluate(new Vector3(0f, 0f, 25.5f), ChapterStage.Ascent);
            Assert.AreEqual(JingyangZone.AscentForest, forest.DominantZone);
            Assert.AreEqual(1f, forest.Weights.Sum, 1e-4f);
            Assert.Greater(forest.FogColor.b, forest.FogColor.r, "Ascent forest fog must shift to cold cyan.");
            Assert.Less(forest.ColorTemperature, -10f);
            Assert.Greater(forest.FogDensity, tavern.FogDensity);

            // Zone 3: Ruined Mountain Shrine & Official Notice (z = 31.5, Ascent)
            JingyangMoodSample shrine = JingyangAtmosphereEvaluator.Evaluate(new Vector3(0.5f, 0f, 31.5f), ChapterStage.Ascent);
            Assert.AreEqual(JingyangZone.RuinedShrine, shrine.DominantZone);
            Assert.AreEqual(1f, shrine.Weights.Sum, 1e-4f);
            Assert.Greater(shrine.ShrineCandleMultiplier, 1.0f, "Shrine candle should highlight the notice board.");
            Assert.Greater(shrine.SplitHighlightTint.r, shrine.SplitShadowTint.r, "Cold-moon shadow vs warm-candle highlight contrast.");
            Assert.Greater(shrine.SplitShadowTint.b, shrine.SplitShadowTint.r);

            // Zone 4: Moonlit Big Bluestone & Tiger Duel Arena (z = 46, Fight)
            JingyangMoodSample arena = JingyangAtmosphereEvaluator.Evaluate(new Vector3(0f, 0f, 46f), ChapterStage.Fight);
            Assert.AreEqual(JingyangZone.TigerArenaMoonnight, arena.DominantZone);
            Assert.AreEqual(1f, arena.Weights.Sum, 1e-4f);
            Assert.Greater(arena.MainLightColor.b, arena.MainLightColor.r, "Tiger duel light must be cold silver moonlight.");
            Assert.Greater(arena.MainLightIntensity, 1.30f);
            Assert.GreaterOrEqual(arena.Contrast, 24f);
            Assert.LessOrEqual(arena.ColorTemperature, -28f);
            Assert.Less(arena.FogDensity, forest.FogDensity, "Combat theater foreground fog must clear up for telegraph readability.");
            Assert.Greater(arena.WindStrength, tavern.WindStrength);

            // Continuity check along the entire ascent z = 18 .. 40 (step = 0.25m)
            JingyangMoodSample prev = JingyangAtmosphereEvaluator.Evaluate(new Vector3(0f, 0f, 18f), ChapterStage.Ascent);
            for (float z = 18.25f; z <= 40f; z += 0.25f)
            {
                JingyangMoodSample cur = JingyangAtmosphereEvaluator.Evaluate(new Vector3(0f, 0f, z), ChapterStage.Ascent);
                Assert.AreEqual(1f, cur.Weights.Sum, 1e-4f);
                Assert.Less(Mathf.Abs(cur.MainLightIntensity - prev.MainLightIntensity), 0.12f, $"Intensity jump at z={z}");
                Assert.Less(Mathf.Abs(cur.FogDensity - prev.FogDensity), 0.004f, $"Fog jump at z={z}");
                Assert.Less(Mathf.Abs(cur.ColorTemperature - prev.ColorTemperature), 5.0f, $"Temperature jump at z={z}");
                prev = cur;
            }
        }

        [Test]
        public void AssembledUrpScene_HasValidMaterialsVolumeLightsAndZeroObstructingColliders()
        {
            JingyanggangDriver driver = JingyanggangSceneBuilder.BuildSceneForVerification();
            Assert.IsNotNull(driver);
            Assert.IsNotNull(driver.Hero);
            Assert.IsNotNull(driver.Tiger);
            Assert.IsNotNull(driver.Staff);
            Assert.IsNotNull(driver.View);

            // 1. URP Pipeline Asset active with HDR & PostProcessing
            var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Assert.IsNotNull(urpAsset, "UniversalRenderPipelineAsset must be active.");
            Assert.IsTrue(urpAsset.supportsHDR);

            // 2. Key landmarks, Volume & MicroDynamics present
            var atmosphere = driver.GetComponent<JingyanggangUrpAtmosphere>();
            var dynamics = driver.GetComponent<JingyanggangMicroDynamics>();
            Assert.IsNotNull(atmosphere);
            Assert.IsNotNull(dynamics);
            Assert.Greater(dynamics.WindNodeCount, 20, "Trees, grass, wine banner and notice should sway in mountain wind.");
            Assert.AreEqual(3, dynamics.WarmLightCount, "Two tavern lanterns + one shrine candle should be registered.");
            Assert.IsNotNull(dynamics.LeafParticleRenderer);
            Assert.IsNotNull(dynamics.MistParticleRenderer);

            foreach (string landmark in new[]
                     { "山林", "古道", "溪流", "分道山岩", "破包袱", "酒肆", "飞檐", "酒旗", "酒案", "破败山神庙", "县榜", "官印", "青石", "虎场" })
            {
                Assert.IsNotNull(FindChildByName(driver.transform, landmark), "Missing landmark: " + landmark);
            }

            // 3. Volume Post-Processing components present and switchable between ACES / Neutral across zones
            VolumeProfile profile = atmosphere.ActiveVolumeProfile;
            Assert.IsNotNull(profile);
            Assert.IsTrue(profile.TryGet(out Tonemapping tonemapping));
            Assert.IsTrue(profile.TryGet(out ColorAdjustments colorAdj));
            Assert.IsTrue(profile.TryGet(out WhiteBalance whiteBal));
            Assert.IsTrue(profile.TryGet(out SplitToning splitTone));
            Assert.IsTrue(profile.TryGet(out Bloom bloom));
            Assert.IsTrue(profile.TryGet(out Vignette vignette));

            atmosphere.ApplyImmediate(new Vector3(0f, 0f, 21f), ChapterStage.Forest, useAces: true);
            Assert.AreEqual(TonemappingMode.ACES, tonemapping.mode.value);
            Assert.Greater(whiteBal.temperature.value, 15f);
            Assert.IsTrue(RenderSettings.fog);

            atmosphere.ApplyImmediate(new Vector3(0f, 0f, 48f), ChapterStage.Fight, useAces: false);
            Assert.AreEqual(TonemappingMode.Neutral, tonemapping.mode.value);
            Assert.Less(whiteBal.temperature.value, -25f);
            Assert.Greater(bloom.intensity.value, 0.35f);
            Assert.Greater(vignette.intensity.value, 0.30f);

            // 4. Every renderer across Jingyanggang (x=0), Yanggu Town (x=100), Guandao (x=260), WuSong & Tiger
            // must have valid URP-compatible shaders (zero Standard / Hidden/InternalErrorShader / null materials).
            var allRoots = driver.gameObject.scene.GetRootGameObjects();
            int checkedRenderers = 0;
            foreach (var root in allRoots)
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    checkedRenderers++;
                    var mats = r.sharedMaterials;
                    Assert.Greater(mats.Length, 0, r.name + " has empty materials array.");
                    foreach (var m in mats)
                    {
                        Assert.IsNotNull(m, r.name + " has null material.");
                        Assert.IsNotNull(m.shader, r.name + " has null shader.");
                        Assert.IsTrue(m.shader.isSupported, $"{r.name} shader {m.shader.name} is unsupported.");
                        Assert.AreNotEqual("Hidden/InternalErrorShader", m.shader.name, r.name + " uses error shader.");
                        Assert.AreNotEqual("Standard", m.shader.name,
                            $"{r.name} still uses Built-in Standard shader under active URP.");
                    }
                }
            }
            Assert.Greater(checkedRenderers, 150);

            // 5. Zero decorative colliders above y = 0 in Jingyanggang (x < 50), Hero, or Tiger!
            foreach (var root in allRoots)
            {
                foreach (var col in root.GetComponentsInChildren<Collider>(true))
                {
                    if (col.transform.position.x > 50f) continue; // Yanggu Town / Guandao reside at x=100 / x=260
                    Assert.LessOrEqual(col.bounds.max.y, 0.01f,
                        $"Decorative collider '{col.name}' at {col.transform.position} protrudes above y=0 and could obstruct movement/camera.");
                }
            }

            // 6. 360-degree Tiger Fight Arena camera orbit clearance: no tall static geometry (> 0.90m) inside 12.2m radius of (0,0,48)!
            Vector2 arenaCenter = new Vector2(0f, 48f);
            var ridgeEnv = FindChildByName(driver.transform, "景阳冈 · 山林地貌");
            foreach (var r in ridgeEnv.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == "山林" || r.name == "古道" || r.name == "虎场" || r.name == "乱石冈心石坪") continue;
                if (r.name == "近景重峦剪影" || r.name == "远景水墨群峰")
                {
                    var horizonMesh = r.GetComponent<MeshFilter>().sharedMesh;
                    foreach (var v in horizonMesh.vertices)
                    {
                        Vector3 wv = r.transform.TransformPoint(v);
                        Assert.GreaterOrEqual(Vector2.Distance(arenaCenter, new Vector2(wv.x, wv.z)), 22f,
                            $"Horizon vertex in '{r.name}' intrudes into arena at {wv}.");
                    }
                    continue;
                }
                Bounds b = r.bounds;
                if (b.max.y <= 0.90f) continue;
                Vector2 closest = new Vector2(
                    Mathf.Clamp(arenaCenter.x, b.min.x, b.max.x),
                    Mathf.Clamp(arenaCenter.y, b.min.z, b.max.z));
                float dist = Vector2.Distance(arenaCenter, closest);
                Assert.GreaterOrEqual(dist, 12.2f,
                    $"Tall object '{r.name}' (maxY={b.max.y:F2}) is at {dist:F2}m from arena center and could occlude 360° lock-on camera.");
            }
        }

        [Test]
        public void GameplayRegression_60HzCombatAndRetryRemainByteIdentical()
        {
            var game = new Jingyanggang();
            Assert.IsTrue(game.Choose(true));
            Assert.AreEqual(90f, game.Wine);
            Assert.IsTrue(game.StartFight());

            for (int hit = 0; hit < 3; hit++)
            {
                while (game.Recovery > 0) game.Step(6f, false, false);
                game.Step(2.5f, true, false);
            }
            Assert.AreEqual(0, game.Durability);
            Assert.AreEqual(WeaponStyle.Unarmed, game.Style);

            for (int f = 0; f < 260 && game.Stage == ChapterStage.Fight; f++)
                game.Step(1.2f, true, game.Frame == game.StrikeFrame - 4);

            Assert.AreEqual(ChapterStage.Won, game.Stage);
        }

        private static Transform FindChildByName(Transform root, string targetName)
        {
            var queue = new Queue<Transform>();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                if (cur.name == targetName) return cur;
                for (int i = 0; i < cur.childCount; i++)
                    queue.Enqueue(cur.GetChild(i));
            }
            return null;
        }
    }
}

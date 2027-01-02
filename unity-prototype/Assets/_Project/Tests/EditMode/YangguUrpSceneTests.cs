using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Xingzhe.Arena;
using Xingzhe.Editor;
using Xingzhe.Progression;

namespace Xingzhe.Tests.EditMode
{
    public class YangguUrpSceneTests
    {
        [Test]
        public void ShaderFallbackAndFootContactShadow_ConfigureUrpLitAndTransparentUnlitCleanly()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader simpleLit = Shader.Find("Universal Render Pipeline/Simple Lit");
            Shader standard = Shader.Find("Standard");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");

            Assert.IsNotNull(urpLit);
            Assert.IsNotNull(simpleLit);
            Assert.IsNotNull(standard);
            Assert.IsNotNull(urpUnlit);

            // 1. URP Lit -> Simple Lit -> Standard fallback chain
            Assert.AreEqual("Universal Render Pipeline/Lit",
                YangguUrpMaterialLibrary.ResolveLitShader(true).name);

            Assert.AreEqual("Universal Render Pipeline/Simple Lit",
                YangguUrpMaterialLibrary.ResolveLitShader(true, n => n == "Universal Render Pipeline/Lit" ? null : Shader.Find(n)).name);

            Assert.AreEqual("Standard",
                YangguUrpMaterialLibrary.ResolveLitShader(true, n => n == "Standard" ? standard : null).name);

            // 2. Foot contact shadow uses URP transparent Unlit (eliminating legacy Built-in Unlit/Transparent hazard)
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            Material shadowMat = null;
            try
            {
                shadowMat = YangguUrpMaterialLibrary.CreateFootContactShadowMaterial(tex, forceUrp: true);
                Assert.IsNotNull(shadowMat);
                Assert.AreEqual("Universal Render Pipeline/Unlit", shadowMat.shader.name);
                Assert.IsTrue(shadowMat.enableInstancing);
                Assert.AreEqual((int)RenderQueue.Transparent, shadowMat.renderQueue);
                Assert.AreEqual(1f, shadowMat.GetFloat("_Surface"), 1e-4f);
                Assert.AreEqual(0f, shadowMat.GetFloat("_ZWrite"), 1e-4f);
                Assert.IsTrue(shadowMat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"));
                Assert.AreSame(tex, shadowMat.GetTexture("_BaseMap"));
            }
            finally
            {
                if (shadowMat != null) UnityEngine.Object.DestroyImmediate(shadowMat);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void YangguMaterialLibrary_AllNorthernSongSurfacesHaveGpuInstancingAndNormalRelief()
        {
            using (var lib = new YangguUrpMaterialLibrary(default, forceUrp: true))
            {
                Assert.AreEqual("Universal Render Pipeline/Lit", lib.ActiveLitShader.name);

                YangguSurfaceKind[] normalMappedKinds =
                {
                    YangguSurfaceKind.CityGrayBrick,
                    YangguSurfaceKind.WhiteLimePlaster,
                    YangguSurfaceKind.MossyDampDado,
                    YangguSurfaceKind.AgedElmTimber,
                    YangguSurfaceKind.LatticeWindowWood,
                    YangguSurfaceKind.BlueBlackRoofTile,
                    YangguSurfaceKind.BluestoneSlab,
                    YangguSurfaceKind.RoadShoulderSilt,
                    YangguSurfaceKind.ShopBannerIndigo,
                    YangguSurfaceKind.WovenBambooSteamer,
                    YangguSurfaceKind.KitchenHearthBrick
                };

                foreach (var kind in normalMappedKinds)
                {
                    Material m = lib.Get(kind);
                    Assert.IsNotNull(m);
                    Assert.IsTrue(YangguUrpMaterialLibrary.IsValidShader(m.shader), m.name);
                    Assert.IsTrue(m.enableInstancing, m.name + " must enable GPU instancing.");
                    Assert.IsNotNull(m.GetTexture("_BumpMap"), m.name + " must assign a normal map.");
                    Assert.IsTrue(m.IsKeywordEnabled("_NORMALMAP"), m.name + " must enable _NORMALMAP.");
                }

                Material silver = lib.Get(YangguSurfaceKind.TarnishedSilver);
                Material lantern = lib.Get(YangguSurfaceKind.WarmRedLantern);
                Material silt = lib.Get(YangguSurfaceKind.RoadShoulderSilt);
                Material tile = lib.Get(YangguSurfaceKind.BlueBlackRoofTile);

                Assert.Greater(silver.GetFloat("_Metallic"), 0.65f);
                Assert.IsTrue(lantern.IsKeywordEnabled("_EMISSION"));
                Assert.Greater(tile.GetFloat("_Smoothness"), silt.GetFloat("_Smoothness"));
            }
        }

        [Test]
        public void YangguAtmosphere_SmoothlyTransitionsOutdoorToIndoorAndCoordinatesWithJingyangAndLeaveDoor()
        {
            // 1. Outdoor Zishi Market vs Morning vs Wu House Indoor
            YangguMoodSample yamen = YangguAtmosphereEvaluator.Evaluate(new Vector3(100f, 0f, 12f), Street.Entry, inMarketRoad: false);
            YangguMoodSample market = YangguAtmosphereEvaluator.Evaluate(new Vector3(100f, 0f, 60f), Street.Carry, inMarketRoad: true);
            YangguMoodSample morning = YangguAtmosphereEvaluator.Evaluate(new Vector3(100f, 0f, 60f), Street.Morning, inMarketRoad: true);
            YangguMoodSample indoor = YangguAtmosphereEvaluator.Evaluate(new Vector3(130f, 0f, 4f), Street.Kitchen, inMarketRoad: true);

            Assert.AreEqual(YangguZone.CountyYamenSouthStreet, yamen.DominantZone);
            Assert.AreEqual(YangguZone.ZishiMarketStreet, market.DominantZone);
            Assert.AreEqual(YangguZone.ZishiMorningStreet, morning.DominantZone);
            Assert.AreEqual(YangguZone.WuHouseIndoorHall, indoor.DominantZone);

            Assert.AreEqual(0f, market.IndoorFactor, 1e-4f);
            Assert.AreEqual(1f, indoor.IndoorFactor, 1e-4f);
            Assert.Greater(market.MainLightIntensity, indoor.MainLightIntensity, "Indoor directional light softens under roof.");
            Assert.Greater(indoor.IndoorHearthLightMultiplier, 1.0f, "Indoor stove & table warm lights activate indoors.");
            Assert.Greater(indoor.IndoorWindowLightMultiplier, 1.0f, "Indoor lattice window skylight activates indoors.");
            Assert.Less(indoor.FogDensity, market.FogDensity, "Indoor hall air must remain crisp and clear.");
            Assert.Less(morning.ColorTemperature, market.ColorTemperature, "Early morning light is crisper/cooler than warm afternoon market.");

            // Smooth monotonic transition across x = 100 .. 130
            YangguMoodSample prev = YangguAtmosphereEvaluator.Evaluate(new Vector3(100f, 0f, 5f), Street.Kitchen, true);
            for (float x = 101f; x <= 130f; x += 1f)
            {
                YangguMoodSample cur = YangguAtmosphereEvaluator.Evaluate(new Vector3(x, 0f, 5f), Street.Kitchen, true);
                Assert.GreaterOrEqual(cur.IndoorFactor + 1e-5f, prev.IndoorFactor);
                Assert.Less(Mathf.Abs(cur.MainLightIntensity - prev.MainLightIntensity), 0.14f, $"Intensity jump at x={x}");
                prev = cur;
            }
        }

        [Test]
        public void AssembledYangguUrpScene_ZeroMagenta_ZeroTownColliders_UrpFootShadows_AndClearCutsceneSightlines()
        {
            JingyanggangDriver driver = JingyanggangSceneBuilder.BuildSceneForVerification();
            Assert.IsNotNull(driver);

            var yangguAtmos = driver.GetComponent<YangguUrpAtmosphere>();
            var yangguDyn = driver.GetComponent<YangguMicroDynamics>();
            var jingyangAtmos = driver.GetComponent<JingyanggangUrpAtmosphere>();
            Assert.IsNotNull(yangguAtmos);
            Assert.IsNotNull(yangguDyn);
            Assert.IsNotNull(jingyangAtmos);

            // 1. Micro-dynamics: swaying banners + hanging red lanterns + indoor lights + 2 merged particle meshes
            Assert.GreaterOrEqual(yangguDyn.SwayNodeCount, 10, "Shop banners, wine pennant, and red lanterns must register for breeze sway.");
            Assert.GreaterOrEqual(yangguDyn.AccentLightCount, 8, "Street lanterns + Wu House window skylight & hearth lights must register.");
            Assert.IsNotNull(yangguDyn.SteamParticleRenderer);
            Assert.IsNotNull(yangguDyn.DustMoteParticleRenderer);
            Assert.IsNull(yangguDyn.SteamParticleRenderer.GetComponent<Collider>());
            Assert.IsNull(yangguDyn.DustMoteParticleRenderer.GetComponent<Collider>());

            // 2. Foot contact shadows on WuSongStride use URP-compatible transparent Unlit material without colliders
            var stride = driver.Hero.GetComponent<WuSongStride>();
            Assert.IsNotNull(stride);
            Assert.IsNotNull(stride.leftContact);
            Assert.IsNotNull(stride.rightContact);
            foreach (var foot in new[] { stride.leftContact, stride.rightContact })
            {
                Assert.IsNull(foot.GetComponent<Collider>());
                var mr = foot.GetComponent<Renderer>();
                Assert.IsNotNull(mr.sharedMaterial);
                Assert.AreEqual("Universal Render Pipeline/Unlit", mr.sharedMaterial.shader.name);
                Assert.AreEqual(ShadowCastingMode.Off, mr.shadowCastingMode);
                Assert.IsFalse(mr.receiveShadows);
            }

            // 3. Key Yanggu & Wu House URP landmarks exist and Town has ZERO decorative colliders
            Transform town = FindChildByName(driver.transform.root, "阳谷县 · 南街至武家")
                             ?? GameObject.Find("阳谷县 · 南街至武家")?.transform;
            Assert.IsNotNull(town);
            Assert.AreEqual(0, town.GetComponentsInChildren<Collider>(true).Length,
                "Yanggu Town & Wu House decorative geometry must contain zero Colliders.");

            foreach (string landmark in new[]
                     {
                         "紫石街 · 旧石错缝", "武家门首红灯笼", "炊饼布招", "茶坊茶幌", "补鞋布招", "狮子楼酒旗",
                         "远景城楼飞檐屋脊", "街尾薄霭景深层", "堂屋格栅窗天光", "堂屋灶台暖光", "铁锅", "灶上竹蒸笼"
                     })
            {
                Assert.IsNotNull(FindChildByName(town, landmark), "Missing Yanggu URP landmark: " + landmark);
            }

            // 4. Every renderer in Yanggu Town (including Street.fbx, Carry.fbx, Bowl0-2.fbx, Silver.fbx, primitives & particles)
            //    has a valid URP-compatible shader (zero Hidden/InternalErrorShader, zero legacy Standard)
            foreach (var r in town.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var m in r.sharedMaterials)
                {
                    Assert.IsNotNull(m, r.name + " has null material.");
                    Assert.IsNotNull(m.shader, r.name + " has null shader.");
                    Assert.IsTrue(m.shader.isSupported, $"{r.name} shader {m.shader.name} unsupported.");
                    Assert.AreNotEqual("Hidden/InternalErrorShader", m.shader.name, r.name + " uses magenta error shader.");
                    Assert.AreNotEqual("Standard", m.shader.name, r.name + " still uses legacy Standard shader under URP.");
                }
            }

            // 5. Cross-zone Volume & Light handoff check: Jingyanggang (x=0) <-> Yanggu Market (x=100) <-> Wu House Indoor (x=130)
            var jingyangLateUpdate = typeof(JingyanggangUrpAtmosphere).GetMethod(
                "LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(jingyangLateUpdate);

            driver.TownPreview = false;
            driver.Hero.position = new Vector3(0f, 0f, 21f);
            jingyangLateUpdate.Invoke(jingyangAtmos, null);
            yangguAtmos.RefreshZoneState();
            Assert.AreEqual(1f, jingyangAtmos.GlobalVolume.weight, 1e-3f);
            Assert.AreEqual(0f, yangguAtmos.ActiveVolume.weight, 1e-3f);

            var dinnerState = YangguJourney.Load("1|51");
            while (dinnerState.StreetStep < Street.Dinner)
                dinnerState.AdvanceStreet(dinnerState.StreetStep);
            driver.BindJourneyForTest(dinnerState, preview: true);
            jingyangLateUpdate.Invoke(jingyangAtmos, null);
            yangguAtmos.RefreshZoneState();
            Assert.AreEqual(0f, jingyangAtmos.GlobalVolume.weight, 1e-3f);
            Assert.AreEqual(1f, yangguAtmos.ActiveVolume.weight, 1e-3f);
            Assert.AreEqual(YangguZone.WuHouseIndoorHall, yangguAtmos.CurrentMood.DominantZone);

            // 6. Cutscene Sightline Clearance Redline Verification:
            //    (a) TableShotT1 sightline from T1 camera (128.3, 1.52, 0.72) to tabletop center (128.3, 0.96, 3.14)
            //    (b) Overhead indoor camera (130, 6.7, -2.2) to hall center (130, 0.9, 4.0)
            //    (c) LeaveDoor crack shot (130.57, 1.23, 0.14) through doorway z=0.60 to Wu Da eye (130.57, 1.23, 0.94)
            var civicEnhancement = FindChildByName(town, "阳谷县 · URP市井风貌");
            Assert.IsNotNull(civicEnhancement);
            Vector3 t1Eye = TableShotT1.ReadPose(driver.Table).WorldPosition;
            Vector3 t1Look = TableShotT1.TablePoint(driver.Table, TableShotT1.LocalLookTarget);
            AssertSegmentUnobstructed(civicEnhancement, t1Eye, t1Look, "TableShotT1 dinner camera sightline");
            AssertSegmentUnobstructed(civicEnhancement, new Vector3(130f, 6.7f, -2.2f), new Vector3(130f, 0.9f, 4.0f), "Wu House overhead gameplay sightline");
            AssertSegmentUnobstructed(civicEnhancement, new Vector3(130.57f, 1.23f, 0.14f), new Vector3(130.57f, 1.23f, 0.94f), "LeaveDoor 1-finger crack sightline");
            AssertSegmentUnobstructed(civicEnhancement, new Vector3(100f, 1.55f, 48f), new Vector3(100f, 1.45f, 72f), "Zishi Street reunion & basket walk corridor");
        }

        [Test]
        public void StreetFbxAndCharacters_PreserveOriginalColorsAndClothTexturesAcrossEntryPoints()
        {
            JingyanggangDriver driver = JingyanggangSceneBuilder.BuildSceneForVerification();
            Transform town = FindChildByName(driver.transform.root, "阳谷县 · 南街至武家")
                             ?? GameObject.Find("阳谷县 · 南街至武家")?.transform;
            Assert.IsNotNull(town);

            // 1. Street.fbx Market preserves crimson lanterns (+ warm emission), autumn red/amber trees & teal shop awnings
            Transform street = FindChildByName(town, "紫石街");
            Assert.IsNotNull(street);
            Renderer market = street.Find("Market")?.GetComponent<Renderer>();
            Assert.IsNotNull(market);

            bool foundRedLantern = false;
            bool foundAutumnTree = false;
            bool foundTealAwning = false;
            foreach (var mat in market.sharedMaterials)
            {
                Assert.IsNotNull(mat);
                Color col = mat.GetColor("_BaseColor");
                if (mat.name.IndexOf("D44322", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    foundRedLantern = true;
                    Assert.Greater(col.r, col.g * 4f, "Street.fbx lantern material must preserve crimson red _BaseColor.");
                    Assert.Greater(col.r, col.b * 8f);
                    Assert.IsTrue(mat.IsKeywordEnabled("_EMISSION"), "Street.fbx crimson lantern should carry warm emission.");
                }
                else if (mat.name.IndexOf("BE6229", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         mat.name.IndexOf("CD8526", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    foundAutumnTree = true;
                    Assert.Greater(col.r, col.b * 5f, "Street.fbx autumn foliage must preserve warm red/ochre-orange _BaseColor.");
                }
                else if (mat.name.IndexOf("24615E", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    foundTealAwning = true;
                    Assert.Greater(col.g, col.r * 3f, "Street.fbx teal awning must preserve cyan-green _BaseColor.");
                }
            }
            Assert.IsTrue(foundRedLantern, "Must preserve D44322 crimson lantern slot in Street.fbx Market.");
            Assert.IsTrue(foundAutumnTree, "Must preserve autumn tree slots in Street.fbx Market.");
            Assert.IsTrue(foundTealAwning, "Must preserve 24615E teal awning slot in Street.fbx Market.");

            // 2. Wu Song & Wu Da (street Brother + indoor HomeBrother) retain Cloth/*_BaseColor textures after BindJourneyForTest
            var streetJourney = YangguJourney.Load("1|51");
            streetJourney.AdvanceStreet(Street.Entry);
            streetJourney.AdvanceStreet(Street.Crowd);
            driver.BindJourneyForTest(streetJourney, preview: true);

            AssertHasCharacterClothTextures(driver.Hero, "WuSong Hero");
            AssertHasCharacterClothTextures(driver.Brother, "WuDa Street Brother");
            AssertHasCharacterClothTextures(driver.HomeBrother, "WuDa Indoor HomeBrother");
        }

        [Test]
        public void CrossZoneIsolation_JingyanggangTigerFight_IsUnpollutedByYangguWarmLightingAndVolume()
        {
            JingyanggangDriver driver = JingyanggangSceneBuilder.BuildSceneForVerification();
            var yangguAtmos = driver.GetComponent<YangguUrpAtmosphere>();
            var jingyangAtmos = driver.GetComponent<JingyanggangUrpAtmosphere>();
            Assert.IsNotNull(yangguAtmos);
            Assert.IsNotNull(jingyangAtmos);

            // Step 1: Enter warm Yanggu Wu House Dinner (x = 130, road = Market) so warm Yanggu Volume & stove lights are active.
            var dinnerState = YangguJourney.Load("1|51");
            while (dinnerState.StreetStep < Street.Dinner)
                dinnerState.AdvanceStreet(dinnerState.StreetStep);
            driver.BindJourneyForTest(dinnerState, preview: true);
            yangguAtmos.ApplyImmediate(new Vector3(130f, 0f, 3.5f), Street.Dinner, inMarketRoad: true, useAces: true);
            Assert.IsTrue(yangguAtmos.ActiveVolume.enabled);
            Assert.AreEqual(1f, yangguAtmos.ActiveVolume.weight, 1e-4f);

            // Step 2: Move Hero & Camera back to Jingyanggang Tiger Fight (x < 65, z = 46, ChapterStage.Fight),
            // even while driver had previously been in Market preview!
            driver.TownPreview = false;
            driver.Hero.position = new Vector3(-0.3f, 0f, 43.2f);
            driver.View.position = new Vector3(-2.45f, 2.28f, 35.4f);
            yangguAtmos.RefreshZoneState();
            JingyangMoodSample expectedMoon = jingyangAtmos.ApplyImmediate(new Vector3(0f, 0f, 46f), ChapterStage.Fight, useAces: true);

            // Assert Yanggu Volume completely yields (weight = 0 and disabled) so Jingyanggang Volume (priority 10) is 100% unpolluted!
            Assert.AreEqual(0f, yangguAtmos.ActiveVolume.weight, 1e-4f, "Yanggu Volume weight must drop to 0 in Jingyanggang.");
            Assert.IsFalse(yangguAtmos.ActiveVolume.enabled, "Yanggu Volume must disable when Hero/Camera is at x < 65.");
            Assert.IsTrue(jingyangAtmos.GlobalVolume.enabled);
            Assert.AreEqual(1f, jingyangAtmos.GlobalVolume.weight, 1e-4f);

            // Assert directional moon light, Trilight ambient, fog & cold Volume temperature match cold moonlit TigerArena exactly.
            Light mainSun = jingyangAtmos.MainDirectionalLight;
            Assert.IsNotNull(mainSun);
            Assert.Greater(mainSun.color.b, mainSun.color.r, "Tiger arena main light must remain cold silver-blue moonlight.");
            Assert.AreEqual(expectedMoon.MainLightColor.r, mainSun.color.r, 1e-4f);
            Assert.AreEqual(expectedMoon.MainLightColor.b, mainSun.color.b, 1e-4f);

            Assert.Greater(RenderSettings.ambientSkyColor.b, RenderSettings.ambientSkyColor.r, "Tiger arena ambient sky must remain cold blue.");
            Assert.Greater(RenderSettings.ambientGroundColor.b, RenderSettings.ambientGroundColor.r, "Tiger arena ambient ground must remain cold blue.");
            Assert.Greater(RenderSettings.fogColor.b, RenderSettings.fogColor.r, "Tiger arena fog must remain cold night blue.");

            Assert.IsTrue(jingyangAtmos.ActiveVolumeProfile.TryGet(out WhiteBalance wb));
            Assert.LessOrEqual(wb.temperature.value, -28f, "Tiger arena WhiteBalance must stay at cold -30 moonlit temperature.");
        }

        private static void AssertHasCharacterClothTextures(Transform actorRoot, string label)
        {
            Assert.IsNotNull(actorRoot, label + " root is null.");
            int texturedCount = 0;
            foreach (var r in actorRoot.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    Texture tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
                    if (tex != null && tex.name.IndexOf("BaseColor", StringComparison.OrdinalIgnoreCase) >= 0)
                        texturedCount++;
                }
            }
            Assert.GreaterOrEqual(texturedCount, 4, label + " must preserve Cloth/*_BaseColor textures on URP Lit materials.");
        }

        private static void AssertSegmentUnobstructed(Transform root, Vector3 from, Vector3 to, string label)
        {
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr.GetComponent<TextMesh>() != null) continue;
                if (mr.name == "街尾薄霭景深层" || mr.name == "市井炊烟热气" || mr.name == "阳光浮尘微粒") continue;
                Bounds b = mr.bounds;
                // Sample 24 points along the camera-to-subject segment (excluding endpoints near floor/table)
                for (int s = 2; s <= 22; s++)
                {
                    Vector3 p = Vector3.Lerp(from, to, s / 24f);
                    Assert.IsFalse(b.Contains(p),
                        $"Sightline '{label}' is obstructed at {p} by added object '{mr.name}' (bounds={b}).");
                }
            }
        }

        private static Transform FindChildByName(Transform root, string targetName)
        {
            if (root == null) return null;
            var q = new Queue<Transform>();
            q.Enqueue(root);
            while (q.Count > 0)
            {
                var cur = q.Dequeue();
                if (cur.name == targetName) return cur;
                for (int i = 0; i < cur.childCount; i++)
                    q.Enqueue(cur.GetChild(i));
            }
            return null;
        }
    }
}

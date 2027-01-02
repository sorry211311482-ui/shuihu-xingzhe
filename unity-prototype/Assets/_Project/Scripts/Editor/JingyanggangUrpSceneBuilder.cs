#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Xingzhe.Arena;

namespace Xingzhe.Editor
{
    public sealed partial class JingyanggangSceneBuilder
    {
        public const string UrpResourceFolder = "Assets/_Project/Resources/Jingyanggang";
        public const string UrpAssetPath = UrpResourceFolder + "/JingyanggangURP.asset";
        public const string UrpRendererPath = UrpResourceFolder + "/JingyanggangURP_Renderer.asset";

        private JingyanggangMaterialLibrary _urpMaterials;
        private JingyanggangMicroDynamics _microDynamics;
        private JingyanggangUrpAtmosphere _atmosphere;

        [MenuItem("Xingzhe/Build Jingyanggang URP Scene")]
        public static void BuildUrpScene() => Build();

        public static JingyanggangDriver BuildSceneForVerification()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var builder = new JingyanggangSceneBuilder();
            builder.Assemble();
            EditorSceneManager.MarkSceneDirty(scene);
            return builder.townDriver;
        }

        public static UniversalRenderPipelineAsset EnsureProjectUrpPipelineAsset(bool assignGraphicsSettings = true)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Resources"))
                AssetDatabase.CreateFolder("Assets/_Project", "Resources");
            if (!AssetDatabase.IsValidFolder(UrpResourceFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Resources", "Jingyanggang");

            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(UrpRendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                var postData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                    "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                if (postData != null)
                    rendererData.postProcessData = postData;
                AssetDatabase.CreateAsset(rendererData, UrpRendererPath);
                ResourceReloader.ReloadAllNullIn(rendererData, "Packages/com.unity.render-pipelines.universal");
                EditorUtility.SetDirty(rendererData);
            }
            else if (rendererData.postProcessData == null)
            {
                rendererData.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                    "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                ResourceReloader.ReloadAllNullIn(rendererData, "Packages/com.unity.render-pipelines.universal");
                EditorUtility.SetDirty(rendererData);
            }

            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                ConfigureUrpPipelineQuality(urpAsset);
                AssetDatabase.CreateAsset(urpAsset, UrpAssetPath);
                EditorUtility.SetDirty(urpAsset);
                AssetDatabase.SaveAssets();
            }
            else
            {
                ConfigureUrpPipelineQuality(urpAsset);
                EditorUtility.SetDirty(urpAsset);
            }

            if (assignGraphicsSettings && GraphicsSettings.defaultRenderPipeline != urpAsset)
                GraphicsSettings.defaultRenderPipeline = urpAsset;

            return urpAsset;
        }

        private static void ConfigureUrpPipelineQuality(UniversalRenderPipelineAsset asset)
        {
            if (asset == null) return;
            asset.supportsHDR = true;
            asset.msaaSampleCount = 4;
            asset.shadowDistance = 85f;
            asset.shadowCascadeCount = 4;
            asset.supportsCameraDepthTexture = true;
            asset.maxAdditionalLightsCount = 8;

            var so = new SerializedObject(asset);
            var addLightsMode = so.FindProperty("m_AdditionalLightsRenderingMode");
            if (addLightsMode != null) addLightsMode.intValue = (int)LightRenderingMode.PerPixel;
            var softShadows = so.FindProperty("m_SoftShadowsSupported");
            if (softShadows != null) softShadows.boolValue = true;
            var mainLightRes = so.FindProperty("m_MainLightShadowmapResolution");
            if (mainLightRes != null) mainLightRes.intValue = 2048;
            var addLightShadows = so.FindProperty("m_AdditionalLightShadowsSupported");
            if (addLightShadows != null) addLightShadows.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private void AssembleJingyanggangUrpRidge(Transform world, JingyanggangDriver driver, Light sun, Camera view)
        {
            EnsureProjectUrpPipelineAsset(assignGraphicsSettings: true);

            const string yangguTexPath = "Assets/_Project/Models/Yanggu/";
            var normalImporter = AssetImporter.GetAtPath(yangguTexPath + "GneissNormal.png") as TextureImporter;
            if (normalImporter != null && normalImporter.textureType != TextureImporterType.NormalMap)
            {
                normalImporter.textureType = TextureImporterType.NormalMap;
                normalImporter.SaveAndReimport();
            }

            var externalTex = new JingyangExternalTextures
            {
                GneissAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(yangguTexPath + "Gneiss.png"),
                GneissNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(yangguTexPath + "GneissNormal.png"),
                SiltAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(yangguTexPath + "Silt.png"),
                RoadRutsAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Models/Guandao/Ruts.jpg")
            };

            _urpMaterials = new JingyanggangMaterialLibrary(externalTex);
            _microDynamics = world.gameObject.AddComponent<JingyanggangMicroDynamics>();
            _atmosphere = world.gameObject.AddComponent<JingyanggangUrpAtmosphere>();

            var envRoot = new GameObject("景阳冈 · 山林地貌").transform;
            envRoot.SetParent(world, false);

            // 1. Subterranean flat floor collider (top at y = -0.04 <= 0) + sculpted valley & winding dual-fork road meshes.
            BuildTerrainAndRoadMeshes(envRoot);

            // 2. Zone 1: Bifurcation crag (|x| <= 2.0, z = 7.4..12.6), left-fork mountain stream & torn bundle, Dusk Country Tavern.
            BuildBifurcationAndStream(envRoot);
            BuildCountryTavern(envRoot);

            // 3. Zone 2: Multi-layered dual-slope Song pines, gnarled deadwood, shrub/grass clusters & Northern-Song ink mountain silhouettes.
            BuildMountainForestAndDistantPeaks(envRoot);

            // 4. Zone 3: Ruined Mountain Shrine courtyard, stone steps, broken eaves silhouette, flickering candle & Official Notice.
            BuildRuinedMountainShrine(envRoot);

            // 5. Zone 4: Wet mossy Big Bluestone, 12.6m flat duel theater, outer ring (r >= 13.2m) jagged cliffs & wind-blown cliff pines.
            Light bluestoneRimLight = BuildBluestoneAndTigerArena(envRoot);

            // Guarantee zero decorative colliders above y = 0 anywhere inside the ridge environment.
            StripDecorativeColliders(envRoot);

            _atmosphere.Configure(driver, sun, view, _microDynamics, bluestoneRimLight);
        }

        private void BuildSculptedTiger(Transform world, JingyanggangDriver driver)
        {
            driver.Tiger = new GameObject("大虫").transform;
            driver.Tiger.position = new Vector3(0f, 0f, 51f);

            var fur = _urpMaterials.Get(JingyangSurfaceKind.TigerFur);
            var stripe = _urpMaterials.Get(JingyangSurfaceKind.TigerStripeInk);
            var amberEye = _urpMaterials.Get(JingyangSurfaceKind.TigerEyeAmber);

            // Muscular torso & haunches
            Decor(driver.Tiger, "虎身", fur, PrimitiveType.Sphere, new Vector3(0f, 0.80f, -0.08f), new Vector3(0.88f, 0.84f, 1.92f));
            Decor(driver.Tiger, "虎胸", fur, PrimitiveType.Sphere, new Vector3(0f, 0.86f, 0.56f), new Vector3(0.94f, 0.90f, 0.92f));
            Decor(driver.Tiger, "虎臀", fur, PrimitiveType.Sphere, new Vector3(0f, 0.84f, -0.72f), new Vector3(0.80f, 0.82f, 0.82f));

            // Song-ink tiger stripes across back and flanks
            for (int s = 0; s < 5; s++)
            {
                float z = -0.62f + s * 0.31f;
                Decor(driver.Tiger, "虎斑", stripe, PrimitiveType.Sphere,
                    new Vector3(0f, 0.90f, z), new Vector3(0.92f - Mathf.Abs(s - 2) * 0.04f, 0.68f, 0.11f));
            }

            // Telegraph head ("伏肩" driven by JingyanggangDriver.Head at local (0, 1, 1))
            driver.Head = Decor(driver.Tiger, "伏肩", fur, PrimitiveType.Cube,
                new Vector3(0f, 1f, 1f), new Vector3(0.72f, 0.68f, 0.72f));
            Decor(driver.Head, "虎吻", fur, PrimitiveType.Cube, new Vector3(0f, -0.14f, 0.46f), new Vector3(0.56f, 0.46f, 0.42f));
            Decor(driver.Head, "王字额纹", stripe, PrimitiveType.Cube, new Vector3(0f, 0.30f, 0.34f), new Vector3(0.38f, 0.07f, 0.36f));
            Decor(driver.Head, "王字竖纹", stripe, PrimitiveType.Cube, new Vector3(0f, 0.31f, 0.34f), new Vector3(0.08f, 0.08f, 0.44f));

            // Whipping tail ("尾" driven by JingyanggangDriver.Tail)
            driver.Tail = Decor(driver.Tiger, "尾", stripe, PrimitiveType.Cube,
                new Vector3(0f, 0.82f, -1.44f), new Vector3(0.11f, 0.11f, 1.32f));
            Decor(driver.Tail, "尾节", fur, PrimitiveType.Cube, new Vector3(0f, 0f, 0.18f), new Vector3(1.06f, 1.06f, 0.28f));

            foreach (int side in new[] { -1, 1 })
            {
                Decor(driver.Head, "耳", stripe, PrimitiveType.Cube,
                    new Vector3(side * 0.38f, 0.54f, -0.04f), new Vector3(0.24f, 0.28f, 0.20f));
                Decor(driver.Head, "虎目", amberEye, PrimitiveType.Sphere,
                    new Vector3(side * 0.26f, 0.10f, 0.50f), new Vector3(0.14f, 0.11f, 0.12f));

                foreach (int end in new[] { -1, 1 })
                {
                    var leg = Decor(driver.Tiger, "足", fur, PrimitiveType.Cube,
                        new Vector3(side * 0.30f, 0.38f, end * 0.58f), new Vector3(0.24f, 0.74f, 0.25f));
                    Decor(leg, "虎爪", stripe, PrimitiveType.Sphere,
                        new Vector3(0f, -0.44f, 0.18f), new Vector3(1.18f, 0.24f, 1.35f));
                }
            }

            StripDecorativeColliders(driver.Tiger);
            driver.Tiger.gameObject.SetActive(false);
        }

        private void FinalizeUrpSceneMaterials(Transform world, JingyanggangDriver driver)
        {
            if (_microDynamics != null && driver != null && driver.View != null)
                _microDynamics.BindTargets(driver.Hero, driver.View.GetComponent<Camera>());

            // Sanitize all renderers across Jingyanggang (x=0), WuSong/Tiger, Yanggu Town (x=100), and Guandao (x=260).
            JingyanggangMaterialLibrary.UpgradeRenderersForActivePipeline(world);
            if (driver != null)
            {
                if (driver.Hero != null) JingyanggangMaterialLibrary.UpgradeRenderersForActivePipeline(driver.Hero);
                if (driver.Tiger != null) JingyanggangMaterialLibrary.UpgradeRenderersForActivePipeline(driver.Tiger);
                if (driver.Route != null) JingyanggangMaterialLibrary.UpgradeRenderersForActivePipeline(driver.Route.transform);
            }
            if (town != null)
                JingyanggangMaterialLibrary.UpgradeRenderersForActivePipeline(town);
        }

        // ==================== TERRAIN & DUAL-FORK RAMMED-EARTH ROAD ====================

        private void BuildTerrainAndRoadMeshes(Transform parent)
        {
            var floorColliderGo = new GameObject("地基平面碰撞");
            floorColliderGo.transform.SetParent(parent, false);
            floorColliderGo.transform.localPosition = new Vector3(0f, -0.14f, 28f);
            var box = floorColliderGo.AddComponent<BoxCollider>();
            box.size = new Vector3(76f, 0.2f, 84f);

            // Sculpted valley ground: strictly y = -0.025 in all walkable corridors & 12.6m combat arena,
            // rising smoothly into multi-layered mountain slopes on both flanks.
            const int nx = 68;
            const int nz = 88;
            const float minX = -38f, maxX = 38f;
            const float minZ = -12f, maxZ = 72f;

            var verts = new Vector3[(nx + 1) * (nz + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[nx * nz * 6];

            for (int iz = 0; iz <= nz; iz++)
            {
                float tz = iz / (float)nz;
                float z = Mathf.Lerp(minZ, maxZ, tz);
                for (int ix = 0; ix <= nx; ix++)
                {
                    float tx = ix / (float)nx;
                    float x = Mathf.Lerp(minX, maxX, tx);
                    float y = SampleValleyHeight(x, z);
                    int idx = iz * (nx + 1) + ix;
                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx] = new Vector2((x - minX) * 0.12f, (z - minZ) * 0.12f);
                }
            }

            int t = 0;
            for (int iz = 0; iz < nz; iz++)
            {
                int row = iz * (nx + 1);
                int nextRow = (iz + 1) * (nx + 1);
                for (int ix = 0; ix < nx; ix++)
                {
                    int a = row + ix, b = row + ix + 1, c = nextRow + ix, d = nextRow + ix + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            }

            var valleyMesh = new Mesh { name = "景阳冈 · 起伏山林地形" };
            valleyMesh.vertices = verts;
            valleyMesh.uv = uvs;
            valleyMesh.triangles = tris;
            valleyMesh.RecalculateNormals();
            valleyMesh.RecalculateTangents();
            valleyMesh.RecalculateBounds();
            AddStaticMeshObject(parent, "山林", valleyMesh, _urpMaterials.Get(JingyangSurfaceKind.ForestGround));

            // Dual-route rammed-earth trail mesh (splits around central crag z=6..15, rejoins at tavern forecourt z=17..24,
            // narrows up past the ruined shrine z=25..38, and fans into the bluestone duel clearing).
            var roadVerts = new List<Vector3>();
            var roadUvs = new List<Vector2>();
            var roadTris = new List<int>();

            // Entry trail z = -6 .. 6.5
            AppendRibbon(roadVerts, roadUvs, roadTris, 14, -6f, 6.6f,
                z => 0f, z => Mathf.Lerp(2.4f, 2.8f, Mathf.InverseLerp(-6f, 6.6f, z)), -0.008f);
            // Left stream fork z = 6.0 .. 16.5
            AppendRibbon(roadVerts, roadUvs, roadTris, 18, 6.0f, 16.5f,
                z => -3.55f * Mathf.Sin(Mathf.InverseLerp(6.0f, 16.5f, z) * Mathf.PI),
                _ => 1.55f, -0.007f);
            // Right ridge fork z = 6.0 .. 16.5
            AppendRibbon(roadVerts, roadUvs, roadTris, 18, 6.0f, 16.5f,
                z => 3.55f * Mathf.Sin(Mathf.InverseLerp(6.0f, 16.5f, z) * Mathf.PI),
                _ => 1.55f, -0.007f);
            // Tavern compacted rammed-earth forecourt & main path z = 15.8 .. 25.0
            AppendRibbon(roadVerts, roadUvs, roadTris, 16, 15.8f, 25.0f,
                z => Mathf.Lerp(-0.35f, 0.25f, Mathf.InverseLerp(15.8f, 25f, z)),
                z => Mathf.Lerp(3.6f, 2.3f, Mathf.Abs(z - 20.5f) / 5f), -0.006f);
            // Upper shrine pass z = 24.5 .. 39.5
            AppendRibbon(roadVerts, roadUvs, roadTris, 22, 24.5f, 39.5f,
                z => 0.25f + 0.35f * Mathf.Sin((z - 24.5f) * 0.35f),
                z => Mathf.Lerp(2.1f, 1.75f, Mathf.InverseLerp(24.5f, 35f, z)), -0.006f);

            var roadMesh = new Mesh { name = "景阳冈 · 双路夯土山径" };
            roadMesh.SetVertices(roadVerts);
            roadMesh.SetUVs(0, roadUvs);
            roadMesh.SetTriangles(roadTris, 0);
            roadMesh.RecalculateNormals();
            roadMesh.RecalculateTangents();
            roadMesh.RecalculateBounds();
            AddStaticMeshObject(parent, "古道", roadMesh, _urpMaterials.Get(JingyangSurfaceKind.RammedEarthRoad));
        }

        private static float SampleValleyHeight(float x, float z)
        {
            // Keep the combat arena & camera orbit (radius 12.7m around (0,48)) completely flat.
            float arenaDist = Vector2.Distance(new Vector2(x, z), new Vector2(0f, 48f));
            if (arenaDist < 12.6f) return -0.025f;

            // Keep walkable exploration & tavern/stream/shrine footprint flat near y = -0.025.
            float corridorHalfWidth = z < 24.5f ? 6.8f : (z < 37.5f ? 3.2f : 4.2f);
            // Stream channel depression on left fork (x in [-6.8, -5.2], z in [0, 19])
            if (z >= 0f && z <= 19.5f && x >= -7.1f && x <= -5.1f)
            {
                float bank = 1f - Mathf.Abs((x + 6.0f) / 1.0f);
                return -0.025f - 0.14f * Mathf.Clamp01(bank);
            }

            float clearance;
            if (z >= 37.5f)
                clearance = Mathf.Max(0f, arenaDist - 12.6f);
            else
                clearance = Mathf.Max(0f, Mathf.Abs(x) - corridorHalfWidth);

            // Behind spawn and far beyond arena also rise gently into surrounding hills.
            if (z < -6f) clearance = Mathf.Max(clearance, (-6f - z) * 0.7f);
            if (z > 61f) clearance = Mathf.Max(clearance, (z - 61f) * 0.85f);

            if (clearance <= 0.001f) return -0.025f;

            float slope = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(clearance / 18f));
            float ridgeWave = 0.55f + 0.45f * Mathf.Sin(z * 0.14f + x * 0.09f) * Mathf.Cos(z * 0.07f - x * 0.12f);
            return -0.025f + slope * (6.8f + 3.6f * ridgeWave) + clearance * 0.14f;
        }

        private static void AppendRibbon(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            int steps, float zStart, float zEnd, Func<float, float> centerX, Func<float, float> halfWidth, float y)
        {
            int startVert = verts.Count;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float z = Mathf.Lerp(zStart, zEnd, t);
                float cx = centerX(z);
                float hw = halfWidth(z);
                verts.Add(new Vector3(cx - hw, y, z));
                verts.Add(new Vector3(cx + hw, y, z));
                uvs.Add(new Vector2(0f, z * 0.35f));
                uvs.Add(new Vector2(hw * 0.7f, z * 0.35f));

                if (i < steps)
                {
                    int row = startVert + i * 2;
                    tris.Add(row + 0); tris.Add(row + 2); tris.Add(row + 1);
                    tris.Add(row + 1); tris.Add(row + 2); tris.Add(row + 3);
                }
            }
        }

        // ==================== ZONE 1: BIFURCATION, STREAM, BUNDLE & TAVERN ====================

        private void BuildBifurcationAndStream(Transform parent)
        {
            var rockMat = _urpMaterials.Get(JingyangSurfaceKind.GneissRock);
            var mossMat = _urpMaterials.Get(JingyangSurfaceKind.StoneMoss);
            var streamMat = _urpMaterials.Get(JingyangSurfaceKind.MountainStream);
            var timberMat = _urpMaterials.Get(JingyangSurfaceKind.AgedTimber);
            var bannerMat = _urpMaterials.Get(JingyangSurfaceKind.WineBannerCloth);
            var noticeMat = _urpMaterials.Get(JingyangSurfaceKind.OfficialNoticePaper);

            // Multi-faceted bifurcation crag strictly inside |x| <= 2.0, z in [7.4, 12.6]
            var crag = new GameObject("分道山岩").transform;
            crag.SetParent(parent, false);
            crag.localPosition = new Vector3(0f, 0f, 10f);
            BuildRockCluster(crag, rockMat, mossMat, seed: 301,
                new Vector3(0f, 0.95f, 0f), new Vector3(3.1f, 2.2f, 4.3f), count: 7);
            // Crooked dwarf cliff pine perched atop the central bifurcation crag
            BuildSongPine(crag, new Vector3(0.15f, 1.85f, -0.25f), height: 2.3f, leanX: -12f, leanZ: 8f, seed: 311);

            // Left-fork jade mountain stream (x = -6.0, z = 1..19) + mossy river pebbles
            var stream = Decor(parent, "溪流", streamMat, PrimitiveType.Cube,
                new Vector3(-6.0f, -0.04f, 10.0f), new Vector3(1.35f, 0.03f, 18.5f));
            stream.localRotation = Quaternion.Euler(0f, -2.5f, 0f);

            var rng = new System.Random(409);
            for (int i = 0; i < 18; i++)
            {
                float sz = 1.5f + i * 0.98f;
                float side = (i % 2 == 0 ? -1f : 1f) * Mathf.Lerp(0.55f, 0.85f, (float)rng.NextDouble());
                var mat = i % 3 == 0 ? mossMat : rockMat;
                Decor(parent, "溪石", mat, PrimitiveType.Sphere,
                    new Vector3(-6.0f + side, -0.01f, sz),
                    new Vector3(0.45f + (i % 3) * 0.14f, 0.22f, 0.52f));
            }

            // Fallen dead tree trunk & torn traveller bundle at (-4, 0, 12) (height <= 0.45m)
            var fallenLog = Decor(parent, "溪畔倒木", _urpMaterials.Get(JingyangSurfaceKind.DeadwoodBark),
                PrimitiveType.Cylinder, new Vector3(-4.55f, 0.16f, 12.75f), new Vector3(0.28f, 0.95f, 0.26f));
            fallenLog.localRotation = Quaternion.Euler(86f, 34f, 12f);

            var bundleGroup = new GameObject("破包袱").transform;
            bundleGroup.SetParent(parent, false);
            bundleGroup.localPosition = new Vector3(-4.0f, 0f, 12.0f);
            Decor(bundleGroup, "包袱布", noticeMat, PrimitiveType.Sphere, new Vector3(0f, 0.19f, 0f), new Vector3(0.66f, 0.38f, 0.56f));
            Decor(bundleGroup, "包袱结", bannerMat, PrimitiveType.Cube, new Vector3(0.05f, 0.34f, -0.03f), new Vector3(0.24f, 0.09f, 0.18f))
                .localRotation = Quaternion.Euler(12f, 28f, -15f);
            Decor(bundleGroup, "散落竹篓", timberMat, PrimitiveType.Cylinder, new Vector3(-0.42f, 0.12f, -0.28f), new Vector3(0.28f, 0.14f, 0.28f))
                .localRotation = Quaternion.Euler(68f, -24f, 0f);
        }

        private void BuildCountryTavern(Transform parent)
        {
            var timber = _urpMaterials.Get(JingyangSurfaceKind.AgedTimber);
            var brick = _urpMaterials.Get(JingyangSurfaceKind.WeatheredBrick);
            var tile = _urpMaterials.Get(JingyangSurfaceKind.DarkRoofTile);
            var stoneMat = _urpMaterials.Get(JingyangSurfaceKind.GneissRock);
            var lanternPaper = _urpMaterials.Get(JingyangSurfaceKind.WarmLanternPaper);
            var bannerCloth = _urpMaterials.Get(JingyangSurfaceKind.WineBannerCloth);
            var bowlMat = _urpMaterials.Get(JingyangSurfaceKind.CeramicBowl);
            var liquorMat = _urpMaterials.Get(JingyangSurfaceKind.WineLiquor);

            // Country tavern hall ("酒肆") at x <= -3.7, z in [18.2, 23.8] — completely outside walkable x >= -2.0!
            var inn = new GameObject("酒肆").transform;
            inn.SetParent(parent, false);
            inn.localPosition = new Vector3(-6.35f, 0f, 21.0f);

            // Stone foundation plinth & rammed-earth/plaster main body
            Decor(inn, "酒肆石基", stoneMat, PrimitiveType.Cube, new Vector3(0f, 0.22f, 0f), new Vector3(4.9f, 0.44f, 5.6f));
            Decor(inn, "酒肆墙体", brick, PrimitiveType.Cube, new Vector3(0f, 1.72f, 0f), new Vector3(4.5f, 2.75f, 5.2f));

            // Corner & front timber pillars
            foreach (float pz in new[] { -2.45f, -0.85f, 0.85f, 2.45f })
                Decor(inn, "檐柱", timber, PrimitiveType.Cylinder, new Vector3(2.26f, 1.68f, pz), new Vector3(0.20f, 1.45f, 0.20f));

            // Warm glowing interior lattice window & open tavern doorway
            Decor(inn, "门框", timber, PrimitiveType.Cube, new Vector3(2.24f, 1.38f, 0f), new Vector3(0.14f, 2.25f, 1.42f));
            Decor(inn, "暖窗纸", lanternPaper, PrimitiveType.Cube, new Vector3(2.27f, 1.72f, 1.65f), new Vector3(0.06f, 0.92f, 1.12f));
            for (int l = -2; l <= 2; l++)
                Decor(inn, "窗棂", timber, PrimitiveType.Cube, new Vector3(2.31f, 1.72f, 1.65f + l * 0.20f), new Vector3(0.04f, 0.96f, 0.04f));

            // Double-pitched Song dark-tile roof & upturned flying eaves ("飞檐")
            var roofRoot = new GameObject("飞檐").transform;
            roofRoot.SetParent(parent, false);
            roofRoot.localPosition = new Vector3(-6.35f, 3.15f, 21.0f);
            Decor(roofRoot, "东瓦坡", tile, PrimitiveType.Cube, new Vector3(1.42f, 0.42f, 0f), new Vector3(3.35f, 0.18f, 6.2f))
                .localRotation = Quaternion.Euler(0f, 0f, -19f);
            Decor(roofRoot, "西瓦坡", tile, PrimitiveType.Cube, new Vector3(-1.42f, 0.42f, 0f), new Vector3(3.35f, 0.18f, 6.2f))
                .localRotation = Quaternion.Euler(0f, 0f, 19f);
            Decor(roofRoot, "正脊", tile, PrimitiveType.Cube, new Vector3(0f, 0.98f, 0f), new Vector3(0.32f, 0.26f, 6.38f));
            // Front thatched/timber wine stall awning extending toward x = -2.65 at y = 2.65m
            Decor(roofRoot, "酒棚披檐", timber, PrimitiveType.Cube, new Vector3(3.05f, -0.42f, 0f), new Vector3(1.65f, 0.10f, 4.8f))
                .localRotation = Quaternion.Euler(0f, 0f, -12f);

            // Outer wine table ("酒案") & 3 ceramic wine bowls ("酒碗") at (-3.0, 0.5, 21.0)
            var table = Decor(parent, "酒案", timber, PrimitiveType.Cube, new Vector3(-3.05f, 0.92f, 21.0f), new Vector3(0.96f, 0.10f, 2.95f));
            foreach (float lx in new[] { -3.42f, -2.68f })
                foreach (float lz in new[] { 19.75f, 22.25f })
                    Decor(parent, "案腿", timber, PrimitiveType.Cube, new Vector3(lx, 0.46f, lz), new Vector3(0.11f, 0.92f, 0.11f));

            for (int i = 0; i < 3; i++)
            {
                float bz = 20.45f + i * 0.52f;
                Decor(parent, "酒碗", bowlMat, PrimitiveType.Cylinder, new Vector3(-2.82f, 1.03f, bz), new Vector3(0.34f, 0.065f, 0.34f));
                Decor(parent, "碗中酒", liquorMat, PrimitiveType.Cylinder, new Vector3(-2.82f, 1.08f, bz), new Vector3(0.27f, 0.015f, 0.27f));
            }
            Decor(parent, "酒瓮", bowlMat, PrimitiveType.Sphere, new Vector3(-3.26f, 1.18f, 22.05f), new Vector3(0.42f, 0.48f, 0.42f));
            Decor(parent, "红封泥", bannerCloth, PrimitiveType.Cylinder, new Vector3(-3.26f, 1.41f, 22.05f), new Vector3(0.22f, 0.04f, 0.22f));

            // Layered wine jar stacks around the tavern forecourt (reusing Guandao/Jar.fbx when present, primitive fallback)
            var jarAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Guandao/Jar.fbx");
            Vector3[] jarSpots =
            {
                new Vector3(-3.85f, 0f, 18.45f), new Vector3(-4.35f, 0f, 18.20f), new Vector3(-4.10f, 0.56f, 18.32f),
                new Vector3(-3.80f, 0f, 23.40f), new Vector3(-4.32f, 0f, 23.65f), new Vector3(-3.45f, 0f, 18.85f)
            };
            for (int j = 0; j < jarSpots.Length; j++)
            {
                if (jarAsset != null)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(jarAsset, parent);
                    inst.name = "酒坛";
                    inst.transform.localPosition = jarSpots[j];
                    inst.transform.localRotation = Quaternion.Euler(0f, j * 47f, 0f);
                }
                else
                {
                    Decor(parent, "酒坛", timber, PrimitiveType.Sphere, jarSpots[j] + Vector3.up * 0.28f, new Vector3(0.52f, 0.58f, 0.52f));
                    Decor(parent, "酒坛封红", bannerCloth, PrimitiveType.Cylinder, jarSpots[j] + Vector3.up * 0.56f, new Vector3(0.30f, 0.05f, 0.30f));
                }
            }

            // Tall wine flagpole ("酒旗杆") & wind-swaying red wine banner ("酒旗") at (-3, 2.6, 19)
            Decor(parent, "酒旗杆", timber, PrimitiveType.Cylinder, new Vector3(-3.0f, 2.85f, 18.8f), new Vector3(0.13f, 2.85f, 0.13f));
            Decor(parent, "酒幌横竿", timber, PrimitiveType.Cylinder, new Vector3(-2.40f, 5.18f, 18.8f), new Vector3(0.07f, 0.72f, 0.07f))
                .localRotation = Quaternion.Euler(0f, 0f, 90f);

            var bannerPivot = new GameObject("酒旗").transform;
            bannerPivot.SetParent(parent, false);
            bannerPivot.localPosition = new Vector3(-2.38f, 5.12f, 18.8f);
            Decor(bannerPivot, "酒幌红绸", bannerCloth, PrimitiveType.Cube, new Vector3(0f, -1.05f, 0f), new Vector3(0.95f, 2.10f, 0.05f));
            Decor(bannerPivot, "酒幌靛边", tile, PrimitiveType.Cube, new Vector3(0f, -2.12f, 0f), new Vector3(1.02f, 0.14f, 0.06f));
            AddCalligraphyLabel(bannerPivot, "三\n碗\n不\n过\n冈", new Vector3(0f, -1.02f, -0.04f), 0f, 0.24f, new Color(1f, 0.90f, 0.68f));
            _microDynamics.RegisterWindNode(bannerPivot, JingyangWindKind.BannerCloth, 0.4f, 8.5f, 1.85f);

            // Two warm glowing tavern lanterns (eave lantern + flagpole lantern) with gentle breathing point lights!
            BuildHangingLantern(parent, "檐下暖灯", new Vector3(-3.35f, 2.48f, 20.85f),
                new Color(1.00f, 0.68f, 0.28f), intensity: 2.35f, range: 11.0f, flickerAmp: 0.26f, speed: 2.2f, phase: 0.3f, isCandle: false);
            BuildHangingLantern(parent, "酒幌灯笼", new Vector3(-2.82f, 3.65f, 18.85f),
                new Color(1.00f, 0.64f, 0.25f), intensity: 1.95f, range: 9.5f, flickerAmp: 0.24f, speed: 2.6f, phase: 1.7f, isCandle: false);
        }

        private void BuildHangingLantern(Transform parent, string label, Vector3 pos, Color lightColor,
            float intensity, float range, float flickerAmp, float speed, float phase, bool isCandle)
        {
            var timber = _urpMaterials.Get(JingyangSurfaceKind.AgedTimber);
            var paper = _urpMaterials.Get(JingyangSurfaceKind.WarmLanternPaper);

            var root = new GameObject(label).transform;
            root.SetParent(parent, false);
            root.localPosition = pos;

            var body = Decor(root, "灯芯", paper, PrimitiveType.Sphere, Vector3.zero,
                isCandle ? new Vector3(0.11f, 0.18f, 0.11f) : new Vector3(0.32f, 0.40f, 0.32f));
            if (!isCandle)
            {
                Decor(root, "灯盖", timber, PrimitiveType.Cylinder, new Vector3(0f, 0.21f, 0f), new Vector3(0.34f, 0.03f, 0.34f));
                Decor(root, "灯底", timber, PrimitiveType.Cylinder, new Vector3(0f, -0.21f, 0f), new Vector3(0.28f, 0.03f, 0.28f));
                _microDynamics.RegisterWindNode(root, JingyangWindKind.BannerCloth, phase, 4.2f, 1.5f);
            }

            var lightGo = new GameObject(label + "_光源");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = isCandle ? new Vector3(-0.22f, 0.12f, -0.18f) : new Vector3(0.25f, -0.12f, 0f);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = lightColor;
            pt.intensity = intensity;
            pt.range = range;
            pt.shadows = LightShadows.None;

            _microDynamics.RegisterWarmLight(pt, body.GetComponent<Renderer>(), intensity, flickerAmp, speed, phase, isCandle);
        }

        // ==================== ZONE 2: MULTI-LAYERED SONG FOREST & INK PEAKS ====================

        private void BuildMountainForestAndDistantPeaks(Transform parent)
        {
            var forestRoot = new GameObject("双路山林与远山").transform;
            forestRoot.SetParent(parent, false);

            var rockMat = _urpMaterials.Get(JingyangSurfaceKind.GneissRock);
            var mossMat = _urpMaterials.Get(JingyangSurfaceKind.StoneMoss);
            var shrubMat = _urpMaterials.Get(JingyangSurfaceKind.ShrubGrass);

            var rng = new System.Random(202701);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

            // Multi-layered pine & deadwood placement along z = -4 .. 37 on both mountain slopes,
            // strictly respecting walkable & camera clearance corridors!
            for (int row = 0; row < 22; row++)
            {
                float z = -3f + row * 1.9f;
                foreach (int side in new[] { -1, 1 })
                {
                    // Keep tavern building area clear on left side around z = 18..24
                    if (side < 0 && z > 17.2f && z < 24.4f) continue;
                    // Keep ruined shrine courtyard clear on right side around z = 28.5..34.8
                    if (side > 0 && z > 28.5f && z < 34.8f) continue;

                    float minClearX = z < 24.5f ? 6.6f : 4.2f;
                    if (side < 0 && z >= 1f && z <= 18.5f) minClearX = 7.4f; // outside left stream
                    // Keep pine canopy overhangs strictly outside the 12.2m 360° tiger-arena camera orbit!
                    float dzArena = z - 48f;
                    if (Mathf.Abs(dzArena) < 15.8f)
                    {
                        float arenaClearX = Mathf.Sqrt(Mathf.Max(0f, 15.8f * 15.8f - dzArena * dzArena));
                        minClearX = Mathf.Max(minClearX, arenaClearX);
                    }

                    float nearX = side * (minClearX + Next(0.4f, 2.4f));
                    float nearY = SampleValleyHeight(nearX, z);

                    if (row % 5 == 3 && side > 0)
                        BuildDeadwoodSnag(forestRoot, new Vector3(nearX, nearY, z), Next(3.4f, 5.1f), side * Next(-14f, -5f), row * 17 + side);
                    else
                        BuildSongPine(forestRoot, new Vector3(nearX, nearY, z), Next(4.8f, 7.6f),
                            leanX: -side * Next(4f, 11f), leanZ: Next(-5f, 6f), seed: row * 31 + (side + 2));

                    // Secondary mid-slope tree layer for deep Song mountain forest density
                    float midX = side * (minClearX + Next(4.8f, 10.5f));
                    float midZ = z + Next(-0.9f, 0.9f);
                    float midY = SampleValleyHeight(midX, midZ);
                    BuildSongPine(forestRoot, new Vector3(midX, midY, midZ), Next(6.2f, 9.4f),
                        leanX: -side * Next(2f, 8f), leanZ: Next(-4f, 4f), seed: 500 + row * 19 + side, registerWind: row % 2 == 0);
                }
            }

            // Undergrowth shrubs, mossy boulders & wind-swaying mountain grass tufts along trail borders
            for (int g = 0; g < 52; g++)
            {
                float z = Next(-2f, 37.2f);
                int side = g % 2 == 0 ? -1 : 1;
                if (side < 0 && z > 17.5f && z < 24.2f) side = 1;
                if (side > 0 && z > 29.2f && z < 33.8f) side = -1;

                float edgeX = z < 24.5f ? (side < 0 && z < 18f ? 6.9f : 5.7f) : 2.85f;
                float dzUndergrowth = z - 48f;
                if (Mathf.Abs(dzUndergrowth) < 14.5f)
                {
                    float arenaClear = Mathf.Sqrt(Mathf.Max(0f, 14.5f * 14.5f - dzUndergrowth * dzUndergrowth));
                    edgeX = Mathf.Max(edgeX, arenaClear);
                }
                float x = side * (edgeX + Next(0.2f, 3.2f));
                float y = SampleValleyHeight(x, z);

                var tuft = BuildGrassCluster(forestRoot, shrubMat, new Vector3(x, y, z), Next(0.65f, 1.25f), g);
                if (g % 2 == 0)
                    _microDynamics.RegisterWindNode(tuft, JingyangWindKind.GrassTuft, g * 0.7f, 7.5f, 2.3f);

                if (g % 4 == 0)
                {
                    Decor(forestRoot, "山石", g % 8 == 0 ? mossMat : rockMat, PrimitiveType.Sphere,
                        new Vector3(x + side * 0.55f, y + 0.25f, z + 0.35f),
                        new Vector3(Next(0.8f, 1.7f), Next(0.55f, 1.1f), Next(0.9f, 1.8f)))
                        .localRotation = Quaternion.Euler(Next(-12f, 12f), Next(0f, 180f), Next(-10f, 10f));
                }
            }

            // Northern-Song Ink-Wash Distant Mountain Silhouette Walls (near & far parallax ridges)
            BuildInkMountainHorizon(forestRoot, radiusX: 31f, centerZ: 28f, radiusZ: 46f,
                baseHeight: 11f, peakBoost: 11f, segments: 44, seed: 801,
                _urpMaterials.Get(JingyangSurfaceKind.InkMountainNear), "近景重峦剪影");
            BuildInkMountainHorizon(forestRoot, radiusX: 46f, centerZ: 30f, radiusZ: 62f,
                baseHeight: 17f, peakBoost: 16f, segments: 52, seed: 907,
                _urpMaterials.Get(JingyangSurfaceKind.InkMountainFar), "远景水墨群峰");
        }

        private Transform BuildSongPine(Transform parent, Vector3 basePos, float height, float leanX, float leanZ,
            int seed, bool registerWind = true)
        {
            var bark = _urpMaterials.Get(JingyangSurfaceKind.PineBark);
            var canopyLight = _urpMaterials.Get(JingyangSurfaceKind.PineCanopy);
            var canopyDark = _urpMaterials.Get(JingyangSurfaceKind.PineCanopyDark);

            var tree = new GameObject("苍松").transform;
            tree.SetParent(parent, false);
            tree.localPosition = basePos;
            tree.localRotation = Quaternion.Euler(leanZ, (seed * 53) % 360, leanX);

            // Lower & upper tapered gnarled trunk + reaching lateral bough
            float lowerH = height * 0.56f;
            float upperH = height * 0.48f;
            Decor(tree, "松干", bark, PrimitiveType.Cylinder,
                new Vector3(0f, lowerH * 0.5f, 0f), new Vector3(0.46f, lowerH * 0.5f, 0.44f));
            var upper = Decor(tree, "松上干", bark, PrimitiveType.Cylinder,
                new Vector3(0.12f, lowerH + upperH * 0.42f, 0.05f), new Vector3(0.30f, upperH * 0.48f, 0.30f));
            upper.localRotation = Quaternion.Euler(4f, 0f, -8f);

            var bough = Decor(tree, "横枝", bark, PrimitiveType.Cylinder,
                new Vector3(0.68f, height * 0.68f, 0.12f), new Vector3(0.16f, 0.85f, 0.16f));
            bough.localRotation = Quaternion.Euler(8f, (seed * 29) % 120, -68f);

            // Classic Song-painting layered flat horizontal pine needle pads ("平顶松冠")
            var crownPivot = new GameObject("松冠").transform;
            crownPivot.SetParent(tree, false);
            crownPivot.localPosition = new Vector3(0.14f, height * 0.78f, 0f);

            float spread = Mathf.Lerp(2.4f, 4.3f, Mathf.InverseLerp(3.5f, 9f, height));
            Decor(crownPivot, "顶冠", canopyLight, PrimitiveType.Sphere,
                new Vector3(0f, height * 0.18f, 0f), new Vector3(spread * 0.92f, 0.95f, spread * 0.86f));
            Decor(crownPivot, "中层松针", canopyDark, PrimitiveType.Sphere,
                new Vector3(0.62f, -0.12f, 0.18f), new Vector3(spread * 0.85f, 0.78f, spread * 0.78f));
            Decor(crownPivot, "迎客松枝冠", canopyLight, PrimitiveType.Sphere,
                new Vector3(-0.55f, 0.05f, -0.24f), new Vector3(spread * 0.74f, 0.72f, spread * 0.70f));

            if (registerWind && _microDynamics != null)
                _microDynamics.RegisterWindNode(crownPivot, JingyangWindKind.Canopy, seed * 0.61f, 3.6f, 1.15f);

            return tree;
        }

        private void BuildDeadwoodSnag(Transform parent, Vector3 basePos, float height, float lean, int seed)
        {
            var deadBark = _urpMaterials.Get(JingyangSurfaceKind.DeadwoodBark);
            var snag = new GameObject("枯木").transform;
            snag.SetParent(parent, false);
            snag.localPosition = basePos;
            snag.localRotation = Quaternion.Euler(3f, (seed * 67) % 360, lean);

            Decor(snag, "枯干", deadBark, PrimitiveType.Cylinder,
                new Vector3(0f, height * 0.48f, 0f), new Vector3(0.34f, height * 0.5f, 0.32f));
            Decor(snag, "寒枝左", deadBark, PrimitiveType.Cylinder,
                new Vector3(-0.42f, height * 0.72f, 0.08f), new Vector3(0.11f, 0.72f, 0.11f))
                .localRotation = Quaternion.Euler(12f, 0f, 54f);
            Decor(snag, "寒枝右", deadBark, PrimitiveType.Cylinder,
                new Vector3(0.38f, height * 0.84f, -0.10f), new Vector3(0.09f, 0.58f, 0.09f))
                .localRotation = Quaternion.Euler(-15f, 22f, -48f);
        }

        private Transform BuildGrassCluster(Transform parent, Material mat, Vector3 pos, float scale, int seed)
        {
            var root = new GameObject("灌草丛").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0f, (seed * 73) % 360, 0f);

            for (int b = 0; b < 3; b++)
            {
                float yaw = b * 58f - 58f;
                var blade = Decor(root, "草叶", mat, PrimitiveType.Cube,
                    new Vector3((b - 1) * 0.14f * scale, 0.30f * scale, 0f),
                    new Vector3(0.12f * scale, 0.64f * scale, 0.44f * scale));
                blade.localRotation = Quaternion.Euler(14f * (b - 1), yaw, (b - 1) * 16f);
            }
            return root;
        }

        private void BuildInkMountainHorizon(Transform parent, float radiusX, float centerZ, float radiusZ,
            float baseHeight, float peakBoost, int segments, int seed, Material mat, string meshName)
        {
            var verts = new List<Vector3>((segments + 1) * 2);
            var uvs = new List<Vector2>((segments + 1) * 2);
            var tris = new List<int>(segments * 6);

            for (int i = 0; i <= segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                float x = Mathf.Cos(angle) * radiusX;
                float z = centerZ + Mathf.Sin(angle) * radiusZ;

                float ridge = Mathf.Abs(Mathf.Sin(angle * 5f + seed * 0.13f)) * 0.55f +
                              Mathf.Abs(Mathf.Cos(angle * 9f - seed * 0.29f)) * 0.30f +
                              Mathf.Abs(Mathf.Sin(angle * 15f + 1.1f)) * 0.15f;
                // Higher monumental peak behind the tiger arena (+Z north horizon)!
                float northFocus = Mathf.Max(0f, Mathf.Sin(angle));
                float peakY = baseHeight + peakBoost * ridge + northFocus * 6.5f;

                verts.Add(new Vector3(x, -3f, z));
                verts.Add(new Vector3(x * 1.04f, peakY, z * 1.02f));
                uvs.Add(new Vector2(i * 0.25f, 0f));
                uvs.Add(new Vector2(i * 0.25f, 1f));

                if (i < segments)
                {
                    int b = i * 2;
                    // Double-sided inward-facing mountain curtain
                    tris.Add(b + 0); tris.Add(b + 1); tris.Add(b + 2);
                    tris.Add(b + 2); tris.Add(b + 1); tris.Add(b + 3);
                    tris.Add(b + 0); tris.Add(b + 2); tris.Add(b + 1);
                    tris.Add(b + 2); tris.Add(b + 3); tris.Add(b + 1);
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var go = AddStaticMeshObject(parent, meshName, mesh, mat);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ==================== ZONE 3: RUINED MOUNTAIN SHRINE & OFFICIAL NOTICE ====================

        private void BuildRuinedMountainShrine(Transform parent)
        {
            var brick = _urpMaterials.Get(JingyangSurfaceKind.WeatheredBrick);
            var stoneMat = _urpMaterials.Get(JingyangSurfaceKind.GneissRock);
            var mossMat = _urpMaterials.Get(JingyangSurfaceKind.StoneMoss);
            var timber = _urpMaterials.Get(JingyangSurfaceKind.AgedTimber);
            var tile = _urpMaterials.Get(JingyangSurfaceKind.DarkRoofTile);
            var noticePaper = _urpMaterials.Get(JingyangSurfaceKind.OfficialNoticePaper);
            var sealMat = _urpMaterials.Get(JingyangSurfaceKind.VermilionSeal);

            // Walkable trail here is x in [-1.0, 1.6], camera x in [-0.32, 2.28].
            // Keep all shrine masonry at x >= 2.65 on the right and x <= -2.65 on the left!
            var shrine = new GameObject("破败山神庙").transform;
            shrine.SetParent(parent, false);
            shrine.localPosition = new Vector3(0f, 0f, 31.2f);

            // Right-side weathered stone steps leading up to the shrine yard
            for (int step = 0; step < 3; step++)
            {
                Decor(shrine, "山神庙石阶", stoneMat, PrimitiveType.Cube,
                    new Vector3(2.85f + step * 0.52f, 0.08f + step * 0.14f, 0.2f),
                    new Vector3(0.58f, 0.16f + step * 0.08f, 3.2f));
            }

            // Mottled broken brick courtyard walls & tilted mossy stone stele
            Decor(shrine, "斑驳残墙南", brick, PrimitiveType.Cube, new Vector3(4.35f, 1.05f, -2.15f), new Vector3(2.3f, 2.1f, 0.34f))
                .localRotation = Quaternion.Euler(0f, -6f, 2f);
            Decor(shrine, "残墙缺口", brick, PrimitiveType.Cube, new Vector3(3.55f, 0.58f, -2.12f), new Vector3(0.95f, 1.16f, 0.36f));
            Decor(shrine, "斑驳残墙北", brick, PrimitiveType.Cube, new Vector3(4.55f, 1.25f, 2.35f), new Vector3(2.5f, 2.5f, 0.34f));
            Decor(shrine, "残碑", stoneMat, PrimitiveType.Cube, new Vector3(3.65f, 0.88f, 1.72f), new Vector3(0.24f, 1.76f, 0.78f))
                .localRotation = Quaternion.Euler(4f, -14f, 7f);
            Decor(shrine, "碑座苍苔", mossMat, PrimitiveType.Cube, new Vector3(3.65f, 0.18f, 1.72f), new Vector3(0.54f, 0.36f, 1.05f));

            // Ruined shrine hall & dramatic broken upturned eave silhouette against the cold night fog
            Decor(shrine, "山神庙台基", stoneMat, PrimitiveType.Cube, new Vector3(6.15f, 0.35f, 0.25f), new Vector3(3.2f, 0.70f, 4.2f));
            Decor(shrine, "破庙残壁", brick, PrimitiveType.Cube, new Vector3(6.45f, 1.85f, 0.25f), new Vector3(2.4f, 2.45f, 3.6f));
            foreach (float pz in new[] { -1.35f, 1.85f })
                Decor(shrine, "朽柱", timber, PrimitiveType.Cylinder, new Vector3(5.05f, 1.80f, pz), new Vector3(0.22f, 1.45f, 0.22f));

            var brokenRoof = Decor(shrine, "破庙飞檐剪影", tile, PrimitiveType.Cube,
                new Vector3(5.75f, 3.35f, 0.25f), new Vector3(3.4f, 0.18f, 4.6f));
            brokenRoof.localRotation = Quaternion.Euler(3f, 0f, 17f);
            Decor(shrine, "翘角残脊", tile, PrimitiveType.Cube,
                new Vector3(4.35f, 3.05f, -1.95f), new Vector3(0.95f, 0.22f, 0.28f))
                .localRotation = Quaternion.Euler(-18f, 12f, 28f);

            // Opposite left-side broken wall stub & ruined stone lantern framing the narrow pass (x <= -2.75)
            Decor(shrine, "西侧断垣", brick, PrimitiveType.Cube, new Vector3(-3.35f, 0.72f, -0.45f), new Vector3(0.38f, 1.44f, 2.8f));
            Decor(shrine, "残石灯", stoneMat, PrimitiveType.Cylinder, new Vector3(-2.95f, 0.55f, 1.45f), new Vector3(0.36f, 0.55f, 0.36f));

            // Official Notice Board ("县榜") at world (3.0, 1.4, 31.0) & Vermilion Official Seal ("官印") at (3.0, 1.0, 30.88)
            var noticeBoard = new GameObject("县榜").transform;
            noticeBoard.SetParent(parent, false);
            noticeBoard.localPosition = new Vector3(3.0f, 1.42f, 31.0f);
            noticeBoard.localRotation = Quaternion.Euler(0f, -16f, 0f);

            Decor(noticeBoard, "榜牌木框", timber, PrimitiveType.Cube, Vector3.zero, new Vector3(1.52f, 2.15f, 0.12f));
            Decor(noticeBoard, "榜牌帽檐", tile, PrimitiveType.Cube, new Vector3(0f, 1.16f, -0.04f), new Vector3(1.78f, 0.14f, 0.42f))
                .localRotation = Quaternion.Euler(-8f, 0f, 0f);
            foreach (float px in new[] { -0.66f, 0.66f })
                Decor(noticeBoard, "榜柱", timber, PrimitiveType.Cylinder, new Vector3(px, -0.35f, 0.02f), new Vector3(0.12f, 1.45f, 0.12f));

            var paperSheet = Decor(noticeBoard, "榜文宣纸", noticePaper, PrimitiveType.Cube,
                new Vector3(0f, 0.06f, -0.075f), new Vector3(1.24f, 1.72f, 0.02f));
            _microDynamics.RegisterWindNode(paperSheet, JingyangWindKind.NoticePaper, 1.1f, 3.2f, 2.4f);

            Decor(parent, "官印", sealMat, PrimitiveType.Cube,
                new Vector3(2.94f, 1.06f, 30.86f), new Vector3(0.36f, 0.36f, 0.03f))
                .localRotation = Quaternion.Euler(0f, -16f, 4f);
            AddCalligraphyLabel(noticeBoard, "陽谷縣示\n猛虎傷人\n結伴過岡", new Vector3(0f, 0.14f, -0.095f), 0f, 0.18f,
                new Color(0.14f, 0.11f, 0.09f));

            // Residual flickering shrine candle inside a stone niche right beside the notice board,
            // creating warm amber contrast against the cold moonlight to guide the player's eye!
            Decor(parent, "残龛石台", stoneMat, PrimitiveType.Cube, new Vector3(3.45f, 0.58f, 29.85f), new Vector3(0.62f, 1.16f, 0.62f));
            BuildHangingLantern(parent, "山神庙残烛", new Vector3(3.38f, 1.26f, 29.85f),
                new Color(1.00f, 0.56f, 0.20f), intensity: 2.15f, range: 6.8f, flickerAmp: 0.44f, speed: 3.4f, phase: 2.4f, isCandle: true);
        }

        // ==================== ZONE 4: BIG BLUESTONE & MOONLIT TIGER DUEL THEATER ====================

        private Light BuildBluestoneAndTigerArena(Transform parent)
        {
            var wetBluestone = _urpMaterials.Get(JingyangSurfaceKind.WetBluestone);
            var mossMat = _urpMaterials.Get(JingyangSurfaceKind.StoneMoss);
            var rockMat = _urpMaterials.Get(JingyangSurfaceKind.GneissRock);
            var earthMat = _urpMaterials.Get(JingyangSurfaceKind.RammedEarthRoad);
            var shrubMat = _urpMaterials.Get(JingyangSurfaceKind.ShrubGrass);

            // 1. Iconic Smooth Dew-Wet Big Bluestone ("青石") at (-2.55, 0, 38.8) — low reclining boulder (height <= 0.80m,
            // distance 9.55m from (0,48), outside 7m combat circle and below camera sightline).
            var bluestoneRoot = new GameObject("青石").transform;
            bluestoneRoot.SetParent(parent, false);
            bluestoneRoot.localPosition = new Vector3(-2.55f, 0f, 38.8f);
            bluestoneRoot.localRotation = Quaternion.Euler(0f, 18f, 0f);

            var slabMesh = CreateSculptedBluestoneMesh();
            AddStaticMeshObject(bluestoneRoot, "微湿大青石主岩", slabMesh, wetBluestone);

            // Crevice & base moss layers ("石缝苔藓层次")
            Decor(bluestoneRoot, "石缝苍苔", mossMat, PrimitiveType.Sphere, new Vector3(-0.38f, 0.54f, 0.14f), new Vector3(1.15f, 0.16f, 0.42f))
                .localRotation = Quaternion.Euler(5f, 24f, -6f);
            Decor(bluestoneRoot, "青石根苔", mossMat, PrimitiveType.Sphere, new Vector3(0.75f, 0.14f, -0.45f), new Vector3(1.35f, 0.24f, 0.88f));
            Decor(bluestoneRoot, "伴生卧石", wetBluestone, PrimitiveType.Sphere, new Vector3(-1.35f, 0.26f, -0.55f), new Vector3(1.15f, 0.52f, 0.95f));

            // Dedicated cold silver-moonlight grazing rim light over the wet Big Bluestone
            var rimGo = new GameObject("青石冷月高光");
            rimGo.transform.SetParent(bluestoneRoot, false);
            rimGo.transform.localPosition = new Vector3(0.8f, 2.6f, 1.4f);
            var rimLight = rimGo.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.color = new Color(0.68f, 0.84f, 1.00f);
            rimLight.intensity = 1.95f;
            rimLight.range = 8.5f;
            rimLight.shadows = LightShadows.None;

            // 2. Flat y=0 Tiger Duel Clearing ("虎场", center (0, 0, 48)):
            // Outer stone-earth floor disc + inlaid flat gneiss slabs marking the 7m combat ring (height <= 0.015m).
            Decor(parent, "虎场", earthMat, PrimitiveType.Cylinder,
                new Vector3(0f, -0.025f, 48f), new Vector3(24.5f, 0.02f, 24.5f));
            Decor(parent, "乱石冈心石坪", rockMat, PrimitiveType.Cylinder,
                new Vector3(0f, -0.016f, 48f), new Vector3(13.8f, 0.015f, 13.8f));

            for (int k = 0; k < 20; k++)
            {
                float a = (k / 20f) * Mathf.PI * 2f;
                float r = 7.25f + (k % 2) * 0.35f;
                Vector3 pos = new Vector3(Mathf.Cos(a) * r, -0.008f, 48f + Mathf.Sin(a) * r);
                var flag = Decor(parent, "战圈界石", k % 3 == 0 ? mossMat : rockMat, PrimitiveType.Cube,
                    pos, new Vector3(1.15f + (k % 3) * 0.25f, 0.024f, 0.62f));
                flag.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f + (k % 3) * 9f, 0f);
            }

            // 3. Outer Dramatic Amphitheater of Jagged Cliffs, Weird Boulders & Windswept Cliff Pines:
            // Strictly placed at radius >= 14.4m around (0, 0, 48) (leaving the south entry throat z < 40.5 open),
            // so the 360-degree lock-on camera (max orbit radius 11.1m) NEVER clips or gets occluded!
            var arenaRing = new GameObject("乱石冈断崖怪石圈").transform;
            arenaRing.SetParent(parent, false);
            arenaRing.localPosition = new Vector3(0f, 0f, 48f);

            const int cliffCount = 24;
            for (int i = 0; i < cliffCount; i++)
            {
                float angle = (i / (float)cliffCount) * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                // Leave south trail approach throat open around angle = -PI/2 (dir.y < -0.86)
                if (dir.y < -0.84f && Mathf.Abs(dir.x) < 0.46f) continue;

                float radius = 15.6f + (i % 3) * 1.45f;
                Vector3 pos = new Vector3(dir.x * radius, SampleValleyHeight(dir.x * radius, 48f + dir.y * radius) - 0.15f, dir.y * radius);
                float cliffH = 2.8f + (i % 4) * 1.35f + Mathf.Max(0f, dir.y) * 1.6f;

                var cragNode = new GameObject("断崖怪石").transform;
                cragNode.SetParent(arenaRing, false);
                cragNode.localPosition = pos;
                cragNode.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg + i * 19f, 0f);
                BuildRockCluster(cragNode, i % 5 == 0 ? wetBluestone : rockMat, mossMat,
                    seed: 700 + i, center: new Vector3(0f, cliffH * 0.42f, 0f),
                    size: new Vector3(3.2f, cliffH, 2.8f), count: 4);

                // Windswept outer cliff pines & grass tufts casting moving moonlit bough shadows!
                if (i % 2 == 0)
                {
                    float treeR = radius + 3.2f;
                    Vector3 treePos = new Vector3(dir.x * treeR, SampleValleyHeight(dir.x * treeR, 48f + dir.y * treeR), dir.y * treeR);
                    BuildSongPine(arenaRing, treePos, 6.8f + (i % 3) * 1.4f,
                        leanX: -dir.x * 10f, leanZ: -dir.y * 8f, seed: 1200 + i, registerWind: true);
                }

                var grass = BuildGrassCluster(arenaRing, shrubMat,
                    new Vector3(dir.x * 12.95f, 0f, dir.y * 12.95f), 1.05f, 900 + i);
                _microDynamics.RegisterWindNode(grass, JingyangWindKind.GrassTuft, i * 0.9f, 10.5f, 2.6f);
            }

            return rimLight;
        }

        private static Mesh CreateSculptedBluestoneMesh()
        {
            // Broad, smooth, natural bevelled reclining boulder (3.2m x 0.78m x 2.4m) with high-density normals for wet moonlight sheen.
            const int rings = 10;
            const int slices = 20;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float phi = v * Mathf.PI * 0.5f; // upper dome 0..PI/2
                float yProfile = Mathf.Pow(Mathf.Sin(phi), 0.62f); // flat reclining top table
                float radProfile = Mathf.Cos(phi);

                for (int s = 0; s <= slices; s++)
                {
                    float u = s / (float)slices;
                    float theta = u * Mathf.PI * 2f;
                    float lump = 1f + 0.08f * Mathf.Sin(theta * 3f + 0.7f) + 0.05f * Mathf.Cos(theta * 5f - phi * 2f);
                    float x = Mathf.Cos(theta) * 1.58f * radProfile * lump;
                    float z = Mathf.Sin(theta) * 1.18f * radProfile * lump;
                    float y = yProfile * 0.76f - 0.04f;

                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(x * 0.45f + 0.5f, z * 0.45f + 0.5f));
                }
            }

            int stride = slices + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < slices; s++)
                {
                    int a = r * stride + s;
                    int b = a + 1;
                    int c = (r + 1) * stride + s;
                    int d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }

            var mesh = new Mesh { name = "大青石雕塑网格" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildRockCluster(Transform parent, Material rockMat, Material mossMat, int seed,
            Vector3 center, Vector3 size, int count)
        {
            var rng = new System.Random(seed);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

            Decor(parent, "主岩", rockMat, PrimitiveType.Cube, center, size * 0.78f)
                .localRotation = Quaternion.Euler(Next(-10f, 10f), Next(0f, 90f), Next(-8f, 8f));

            for (int i = 0; i < count; i++)
            {
                Vector3 offset = new Vector3(
                    Next(-0.36f, 0.36f) * size.x,
                    Next(-0.32f, 0.34f) * size.y,
                    Next(-0.36f, 0.36f) * size.z);
                Vector3 subSize = new Vector3(
                    size.x * Next(0.35f, 0.65f),
                    size.y * Next(0.35f, 0.72f),
                    size.z * Next(0.35f, 0.65f));
                var shape = i % 2 == 0 ? PrimitiveType.Cube : PrimitiveType.Sphere;
                var mat = (i == count - 1) ? mossMat : rockMat;
                Decor(parent, "叠石", mat, shape, center + offset, subSize)
                    .localRotation = Quaternion.Euler(Next(-18f, 18f), Next(0f, 180f), Next(-16f, 16f));
            }
        }

        // ==================== HELPERS (ZERO DECORATIVE COLLIDERS) ====================

        private static Transform Decor(Transform parent, string label, Material material, PrimitiveType shape,
            Vector3 localPos, Vector3 localScale)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = label;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            return go.transform;
        }

        private static GameObject AddStaticMeshObject(Transform parent, string label, Mesh mesh, Material material)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static void AddCalligraphyLabel(Transform parent, string text, Vector3 localPos, float yaw, float size, Color tint)
        {
            var label = new GameObject("题字").AddComponent<TextMesh>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = localPos;
            label.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.font = Font.CreateDynamicFontFromOSFont(
                new[] { "Songti SC", "PingFang SC", "Microsoft YaHei", "Noto Serif CJK SC", "Arial" }, 64);
            var mr = label.GetComponent<MeshRenderer>();
            mr.sharedMaterial = label.font.material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            label.fontSize = 64;
            label.characterSize = size / 6.4f;
            label.lineSpacing = 0.92f;
            label.text = text;
            label.color = tint;
        }

        public static int StripDecorativeColliders(Transform root)
        {
            if (root == null) return 0;
            int removed = 0;
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
            {
                if (col == null) continue;
                // Keep only the subterranean floor plane whose top is strictly <= 0.001f.
                if (col.gameObject.name == "地基平面碰撞") continue;
                UnityEngine.Object.DestroyImmediate(col);
                removed++;
            }
            return removed;
        }
    }
}
#endif

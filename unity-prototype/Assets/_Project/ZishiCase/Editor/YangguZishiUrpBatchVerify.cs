#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Xingzhe.Arena;
using Xingzhe.Editor;
using Xingzhe.Progression;

namespace Xingzhe.ZishiCase.Editor
{
    public static class YangguZishiUrpBatchVerify
    {
        public static void RenderAllVerificationCaptures()
        {
            string outDir = System.Environment.GetEnvironmentVariable("YANGGU_ZISHI_CAPTURE_DIR");
            if (string.IsNullOrEmpty(outDir))
                outDir = "/tmp/yanggu-zishi-urp-captures";
            Directory.CreateDirectory(outDir);

            var urpAsset = JingyanggangSceneBuilder.EnsureProjectUrpPipelineAsset(assignGraphicsSettings: true);
            if (urpAsset == null)
                throw new InvalidOperationException("Failed to load or create JingyanggangURP.asset.");
            QualitySettings.renderPipeline = urpAsset;

            bool prevAsyncShaderCompile = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                RenderAllVerificationCapturesInternal(outDir);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = prevAsyncShaderCompile;
            }
        }

        private static void RenderAllVerificationCapturesInternal(string outDir)
        {
            // ==================== PART A: MAINLINE YANGGU TOWN, WU HOUSE & JINGYANGGANG REGRESSION ====================
            JingyanggangDriver driver = JingyanggangSceneBuilder.BuildSceneForVerification();
            var yangguAtmos = driver.GetComponent<YangguUrpAtmosphere>();
            var yangguDyn = driver.GetComponent<YangguMicroDynamics>();
            var jingyangAtmos = driver.GetComponent<JingyanggangUrpAtmosphere>();
            var jingyangDyn = driver.GetComponent<JingyanggangMicroDynamics>();
            var mainCam = driver.View != null ? driver.View.GetComponent<Camera>() : null;

            if (yangguAtmos == null || yangguDyn == null || jingyangAtmos == null || mainCam == null)
                throw new InvalidOperationException("Missing URP atmosphere, dynamics, or camera on assembled scene.");

            var jingyangLateUpdate = typeof(JingyanggangUrpAtmosphere).GetMethod(
                "LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            // Warm up URP shader variants & color-grading LUT synchronously before first capture so Frame 0 never uses dummy shaders.
            WarmupCameraShaders(mainCam);

            // 1. Zishi Street Market Panorama: staggered bluestone paving, swaying shop banners ("餅/米/茶/鞋/飯/酒"),
            //    hanging red lanterns, Wu Da with bamboo steamer yoke, Lion Tower & distant North City Gate Watchtower silhouette.
            var streetJourney = YangguJourney.Load("1|51");
            streetJourney.AdvanceStreet(Street.Entry);
            streetJourney.AdvanceStreet(Street.Crowd);
            driver.BindJourneyForTest(streetJourney, preview: true);
            driver.Hero.position = new Vector3(99.85f, 0f, 52.2f);
            driver.Hero.forward = Vector3.forward;
            var stride = driver.Hero.GetComponent<WuSongStride>();
            if (stride != null)
            {
                typeof(WuSongStride).GetMethod("Awake",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(stride, null);
                stride.Pose(0.18f, 0.05f, false);
            }
            if (driver.Brother != null)
            {
                var bakerPose = driver.Brother.GetComponent<BakerPose>();
                if (bakerPose != null)
                {
                    typeof(BakerPose).GetMethod("Start",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(bakerPose, null);
                    typeof(BakerPose).GetMethod("LateUpdate",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(bakerPose, null);
                }
            }
            mainCam.transform.position = new Vector3(100.45f, 2.32f, 47.6f);
            jingyangLateUpdate?.Invoke(jingyangAtmos, null);
            yangguAtmos.ApplyImmediate(driver.Hero.position, Street.Brother, inMarketRoad: true, useAces: true);
            yangguDyn.StepSimulation(0.8f);
            CaptureAndVerify(mainCam, Path.Combine(outDir, "01_yanggu_zishi_street_panorama.png"),
                eye: new Vector3(100.45f, 2.32f, 47.6f), lookAt: new Vector3(99.90f, 1.85f, 70.0f));

            // 2. County Yamen Gate to South Street Perspective: vermilion gate pillars, stone drums, mossy-dado Song houses,
            //    magistrate desk & silver, armory rack, schoolyard & distant Zishi Street depth.
            var courtJourney = new YangguJourney();
            courtJourney.ClearTiger();
            driver.BindJourneyForTest(courtJourney, preview: true);
            driver.Hero.position = new Vector3(100.1f, 0f, 7.2f);
            driver.Hero.forward = Vector3.forward;
            if (stride != null) stride.Pose(0.16f, 0.05f, false);
            yangguAtmos.ApplyImmediate(driver.Hero.position, Street.Entry, inMarketRoad: false, useAces: true);
            yangguDyn.StepSimulation(0.5f);
            CaptureAndVerify(mainCam, Path.Combine(outDir, "02_yanggu_county_yamen_south_street.png"),
                eye: new Vector3(100.75f, 2.55f, 0.4f), lookAt: new Vector3(99.85f, 1.65f, 18.5f));

            // 3. Wu House Main Hall Indoor Warm Lighting & Hearth/Table Hierarchy:
            //    West lattice-window soft cool skylight, 4-legged square table with 3 bowls & new chopsticks,
            //    warm brick stove with cast-iron cauldron, bamboo steamer & rising cooking steam.
            var dinnerJourney = YangguJourney.Load("1|51");
            while (dinnerJourney.StreetStep < Street.Dinner)
                dinnerJourney.AdvanceStreet(dinnerJourney.StreetStep);
            driver.BindJourneyForTest(dinnerJourney, preview: true);
            TableShotT1.PlaceSeats(driver.Table, driver.HomeBrother, driver.Hero, driver.SisterInLaw);
            TableShotT1.PlaceDinnerBowls(driver.Table, driver.Bowls, driver.transform);
            yangguAtmos.ApplyImmediate(new Vector3(130f, 0f, 3.5f), Street.Dinner, inMarketRoad: true, useAces: true);
            yangguDyn.StepSimulation(0.9f);
            CaptureAndVerify(mainCam, Path.Combine(outDir, "03_yanggu_wuhouse_indoor_warm_hearth.png"),
                eye: new Vector3(130.65f, 2.48f, -0.35f), lookAt: new Vector3(129.15f, 0.98f, 4.45f));

            // 4. Wu House Cutscene Fixed TableShotT1 Verification (exact T1 camera pose & FOV = 36 deg, zero occlusion!).
            var t1Pose = TableShotT1.ReadPose(driver.Table);
            float prevFov = mainCam.fieldOfView;
            mainCam.fieldOfView = t1Pose.FieldOfView;
            CaptureAndVerifyPose(mainCam, Path.Combine(outDir, "04_yanggu_wuhouse_cutscene_t1.png"),
                t1Pose.WorldPosition, t1Pose.WorldRotation);
            mainCam.fieldOfView = prevFov;

            // 5. Cross-Scene Jingyanggang URP Regression Check (x = 0 Moonlit Big Bluestone & Tiger Duel Theater).
            driver.TownPreview = false;
            driver.Hero.position = new Vector3(-0.3f, 0f, 43.2f);
            driver.Hero.forward = Vector3.forward;
            if (driver.Staff != null) driver.Staff.gameObject.SetActive(true);
            driver.Tiger.gameObject.SetActive(true);
            driver.Tiger.position = new Vector3(0.25f, 0f, 48.6f);
            driver.Tiger.forward = -Vector3.forward;
            mainCam.transform.position = new Vector3(-2.45f, 2.28f, 35.4f);
            yangguAtmos.RefreshZoneState();
            jingyangAtmos.ApplyImmediate(new Vector3(0f, 0f, 46f), ChapterStage.Fight, useAces: true);
            if (jingyangDyn != null) jingyangDyn.StepSimulation(0.6f);
            CaptureAndVerify(mainCam, Path.Combine(outDir, "05_regression_jingyanggang_moonlit_urp.png"),
                eye: new Vector3(-2.45f, 2.28f, 35.4f), lookAt: new Vector3(-0.35f, 1.15f, 46.2f));

            // ==================== PART B: ZISHICASE ORTHOGRAPHIC URP SUSPENSE SANDBOX ====================
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string tempSave = Path.Combine(Path.GetTempPath(), "zishicase-urp-verify-" + Guid.NewGuid().ToString("N") + ".json");
            var caseRoot = new GameObject("紫石街疑案 · 实机截图校验");
            try
            {
                var preview = caseRoot.AddComponent<CasePreview>();
                preview.enabled = false;
                var streetFbx = AssetDatabase.LoadAssetAtPath<GameObject>(CasePreview.StreetAsset);
                var bowlFbx = AssetDatabase.LoadAssetAtPath<GameObject>(CasePreview.BowlAsset);
                preview.Initialize(tempSave, streetFbx, bowlFbx);

                // 6. ZishiCase Tokyo Kaifeng Prefectural Courier Compound: blue-brick courtyard, vermilion pillars,
                //    case dossier scrolls & cool dawn-mist skylight.
                preview.Process(new CaseInput { StartDelivered = true }, 0.02f);
                DriveCasePreview(preview, new Vector2(0f, 2.6f));
                preview.Process(new CaseInput { Use = true }, 0.02f); // preview.deliver_warrant
                CaptureAndVerifyOrtho(preview.PreviewCamera, Path.Combine(outDir, "06_zishicase_tokyo_kaifeng_compound.png"));

                // Travel back to Yanggu Zishi Street
                DriveCasePreview(preview, new Vector2(4.2f, 0.8f));
                preview.Process(new CaseInput { Use = true }, 0.02f); // preview.return_to_yanggu

                // 7. ZishiCase Yanggu Zishi Street Orthographic Panorama (County Yamen, wet bluestone normal reflections,
                //    reused Street.fbx Yamen/Gate/Stalls, ground investigation anchors & CaseHud).
                DriveCasePreview(preview, new Vector2(0.4f, 8.2f));
                CaptureAndVerifyOrtho(preview.PreviewCamera, Path.Combine(outDir, "07_zishicase_ortho_street_panorama.png"));

                // 8. ZishiCase Wu House Cold Hearth / Sealed Door / Chipped Bowl & Wang Po Teahouse Curtain Closeup:
                //    Knock & talk to Pan Jinlian so Wu House opens and Wang Po appears at her teahouse!
                DriveCasePreview(preview, new Vector2(0f, 17.6f));
                DriveCasePreview(preview, new Vector2(-1.65f, 17.6f));
                preview.Process(new CaseInput { Use = true }, 0.02f); // event.knock
                preview.Process(new CaseInput { Use = true }, 0.02f); // event.ask_pan
                DriveCasePreview(preview, new Vector2(-3.8f, 17.6f));
                DriveCasePreview(preview, new Vector2(-5.15f, 18.2f));
                preview.Process(new CaseInput { Use = true }, 0.02f); // event.inspect_bowl
                CaptureAndVerifyOrtho(preview.PreviewCamera, Path.Combine(outDir, "08_zishicase_wuhouse_cold_hearth_teahouse.png"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(caseRoot);
                if (File.Exists(tempSave)) File.Delete(tempSave);
            }

            Debug.Log("YANGGU_ZISHI_CAPTURES_ALL_PASS dir=" + outDir);
        }

        private static void WarmupCameraShaders(Camera camera)
        {
            if (camera == null) return;
            var rt = new RenderTexture(256, 144, 24, RenderTextureFormat.ARGB32);
            var prev = camera.targetTexture;
            try
            {
                camera.targetTexture = rt;
                camera.Render();
            }
            finally
            {
                camera.targetTexture = prev;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static void DriveCasePreview(CasePreview preview, Vector2 goal)
        {
            for (int i = 0; i < 240; i++)
            {
                Vector2 delta = goal - preview.Position;
                if (delta.sqrMagnitude < 0.001f) return;
                preview.Process(new CaseInput { Move = delta.normalized, Run = true }, Mathf.Min(0.05f, delta.magnitude / 5.9f));
            }
        }

        private static void CaptureAndVerify(Camera camera, string filePath, Vector3 eye, Vector3 lookAt)
        {
            Quaternion rot = Quaternion.LookRotation((lookAt - eye).normalized, Vector3.up);
            CaptureAndVerifyPose(camera, filePath, eye, rot);
        }

        private static void CaptureAndVerifyOrtho(Camera camera, string filePath)
        {
            Canvas.ForceUpdateCanvases();
            CaptureAndVerifyPose(camera, filePath, camera.transform.position, camera.transform.rotation);
        }

        private static void CaptureAndVerifyPose(Camera camera, string filePath, Vector3 eye, Quaternion rotation)
        {
            const int width = 1280;
            const int height = 720;

            camera.transform.SetPositionAndRotation(eye, rotation);

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4
            };
            var prevTarget = camera.targetTexture;
            var prevActive = RenderTexture.active;

            try
            {
                camera.targetTexture = rt;
                Canvas.ForceUpdateCanvases();
                camera.Render();

                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                Color32[] pixels = tex.GetPixels32();
                int magentaPixels = 0;
                double lumSum = 0.0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 c = pixels[i];
                    if (c.r > 235 && c.b > 235 && c.g < 25)
                        magentaPixels++;
                    lumSum += (c.r * 0.299 + c.g * 0.587 + c.b * 0.114) / 255.0;
                }
                double avgLum = lumSum / pixels.Length;

                byte[] png = tex.EncodeToPNG();
                File.WriteAllBytes(filePath, png);
                UnityEngine.Object.DestroyImmediate(tex);

                Debug.Log($"YANGGU_ZISHI_SHOT file={Path.GetFileName(filePath)} avgLum={avgLum:F3} magentaPixels={magentaPixels} pipeline={GraphicsSettings.currentRenderPipeline?.GetType().Name}");
                if (magentaPixels != 0)
                    throw new InvalidOperationException($"Magenta missing-shader pixels detected in {filePath}: magentaPixels={magentaPixels}!");
                if (avgLum < 0.02 || avgLum > 0.96)
                    throw new InvalidOperationException($"Abnormal frame luminance in {filePath}: avgLum={avgLum:F3}");
            }
            finally
            {
                camera.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
#endif

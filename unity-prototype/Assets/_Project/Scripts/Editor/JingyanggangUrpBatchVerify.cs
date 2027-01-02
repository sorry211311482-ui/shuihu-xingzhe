#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Xingzhe.Arena;

namespace Xingzhe.Editor
{
    public static class JingyanggangUrpBatchVerify
    {
        public static void GenerateUrpAssetsAndSave()
        {
            var asset = JingyanggangSceneBuilder.EnsureProjectUrpPipelineAsset(assignGraphicsSettings: true);
            if (asset == null)
                throw new InvalidOperationException("Failed to create or load JingyanggangURP.asset.");
            AssetDatabase.SaveAssets();
            Debug.Log($"JINGYANG_URP_ASSET_READY path={JingyanggangSceneBuilder.UrpAssetPath} hdr={asset.supportsHDR} shadowDist={asset.shadowDistance}");
        }

        public static void RenderMultiZoneVerificationCaptures()
        {
            string outDir = System.Environment.GetEnvironmentVariable("JINGYANG_CAPTURE_DIR");
            if (string.IsNullOrEmpty(outDir))
                outDir = "/tmp/jingyanggang-urp-captures";
            Directory.CreateDirectory(outDir);

            GenerateUrpAssetsAndSave();
            JingyanggangDriver driver = JingyanggangSceneBuilder.BuildSceneForVerification();
            var atmosphere = driver.GetComponent<JingyanggangUrpAtmosphere>();
            var dynamics = driver.GetComponent<JingyanggangMicroDynamics>();
            var camera = driver.View.GetComponent<Camera>();

            if (atmosphere == null || dynamics == null || camera == null)
                throw new InvalidOperationException("Missing URP atmosphere, dynamics, or main camera on built scene.");

            dynamics.StepSimulation(0.8f);

            // 1. Dual-route bifurcation crag, jade stream, torn bundle & distant red wine banner
            driver.Hero.position = new Vector3(-3.6f, 0f, 10.4f);
            driver.Hero.forward = new Vector3(0.22f, 0f, 0.97f).normalized;
            atmosphere.ApplyImmediate(driver.Hero.position, ChapterStage.Forest, useAces: true);
            dynamics.StepSimulation(0.5f);
            CaptureShot(camera, Path.Combine(outDir, "01_dual_route_stream_crag.png"),
                eye: new Vector3(-4.6f, 2.15f, 5.8f), lookAt: new Vector3(-1.8f, 1.35f, 15.2f));

            // 2. Zone 1: Dusk Country Tavern ("三碗不过冈"), warm breathing lanterns, rammed-earth court & wine jars
            driver.Hero.position = new Vector3(-1.2f, 0f, 20.6f);
            driver.Hero.forward = new Vector3(-0.6f, 0f, 0.8f).normalized;
            atmosphere.ApplyImmediate(driver.Hero.position, ChapterStage.Forest, useAces: true);
            dynamics.StepSimulation(0.5f);
            CaptureShot(camera, Path.Combine(outDir, "02_tavern_dusk_lanterns.png"),
                eye: new Vector3(1.85f, 2.15f, 16.0f), lookAt: new Vector3(-3.8f, 1.85f, 21.2f));

            // 3. Zone 2: Ascent Dual-Slope Forest, Song flat-crowned pines, deadwood, ink peaks & cold cyan mist
            driver.Hero.position = new Vector3(0.2f, 0f, 25.5f);
            driver.Hero.forward = Vector3.forward;
            atmosphere.ApplyImmediate(driver.Hero.position, ChapterStage.Ascent, useAces: true);
            dynamics.StepSimulation(0.5f);
            CaptureShot(camera, Path.Combine(outDir, "03_ascent_forest_cyan_mist.png"),
                eye: new Vector3(0.75f, 2.10f, 21.6f), lookAt: new Vector3(0.3f, 2.25f, 33.5f));

            // 4. Zone 3: Ruined Mountain Shrine courtyard, broken eaves silhouette & warm candle Official Notice
            driver.Hero.position = new Vector3(0.6f, 0f, 30.2f);
            driver.Hero.forward = new Vector3(0.42f, 0f, 0.91f).normalized;
            atmosphere.ApplyImmediate(driver.Hero.position, ChapterStage.Ascent, useAces: true);
            dynamics.StepSimulation(0.5f);
            CaptureShot(camera, Path.Combine(outDir, "04_ruined_shrine_notice.png"),
                eye: new Vector3(-0.95f, 1.98f, 26.8f), lookAt: new Vector3(3.6f, 1.72f, 31.3f));

            // 5. Zone 4: Moonlit Wet Big Bluestone & High-Contrast Tiger Duel Theater
            driver.Hero.position = new Vector3(-0.3f, 0f, 43.2f);
            driver.Hero.forward = Vector3.forward;
            driver.Tiger.gameObject.SetActive(true);
            driver.Tiger.position = new Vector3(0.25f, 0f, 48.6f);
            driver.Tiger.forward = -Vector3.forward;
            atmosphere.ApplyImmediate(new Vector3(0f, 0f, 46f), ChapterStage.Fight, useAces: true);
            dynamics.StepSimulation(0.5f);
            CaptureShot(camera, Path.Combine(outDir, "05_moonlit_bluestone_tiger_duel.png"),
                eye: new Vector3(-2.45f, 2.28f, 35.4f), lookAt: new Vector3(-0.35f, 1.15f, 46.2f));

            // 6. Cross-scene Yanggu Town Zishi Street URP compatibility check (x=100)
            driver.TownPreview = true;
            driver.Hero.position = new Vector3(100f, 0f, 48f);
            driver.Hero.forward = Vector3.forward;
            atmosphere.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
            CaptureShot(camera, Path.Combine(outDir, "06_cross_scene_yanggu_town_urp.png"),
                eye: new Vector3(100.7f, 2.35f, 43.5f), lookAt: new Vector3(100f, 1.5f, 56f));

            Debug.Log("JINGYANG_CAPTURES_PASS dir=" + outDir);
        }

        private static void CaptureShot(Camera camera, string filePath, Vector3 eye, Vector3 lookAt)
        {
            const int width = 1280;
            const int height = 720;

            camera.transform.position = eye;
            camera.transform.LookAt(lookAt);

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4
            };
            var prevTarget = camera.targetTexture;
            var prevActive = RenderTexture.active;

            try
            {
                camera.targetTexture = rt;
                camera.Render();

                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                // Mathematically assert zero magenta Missing-Shader error pixels!
                Color32[] pixels = tex.GetPixels32();
                int magentaCount = 0;
                double lumSum = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 c = pixels[i];
                    if (c.r > 235 && c.b > 235 && c.g < 25)
                        magentaCount++;
                    lumSum += (c.r * 0.299 + c.g * 0.587 + c.b * 0.114) / 255.0;
                }
                double avgLum = lumSum / pixels.Length;
                float magentaRatio = magentaCount / (float)pixels.Length;

                byte[] png = tex.EncodeToPNG();
                File.WriteAllBytes(filePath, png);
                UnityEngine.Object.DestroyImmediate(tex);

                Debug.Log($"JINGYANG_SHOT file={Path.GetFileName(filePath)} avgLum={avgLum:F3} magentaPixels={magentaCount} ({magentaRatio:P4}) pipeline={GraphicsSettings.currentRenderPipeline?.GetType().Name}");
                if (magentaRatio > 0.001f)
                    throw new InvalidOperationException($"Magenta missing-shader pixels detected in {filePath}: {magentaCount} pixels!");
                if (avgLum < 0.01 || avgLum > 0.98)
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

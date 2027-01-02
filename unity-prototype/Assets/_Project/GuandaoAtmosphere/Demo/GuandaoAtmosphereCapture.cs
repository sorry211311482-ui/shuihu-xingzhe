using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Xingzhe.Arena;
using Xingzhe.Progression;

namespace Xingzhe.GuandaoAtmosphere.Demo
{
    [DefaultExecutionOrder(1000)]
    public sealed class GuandaoAtmosphereCapture : MonoBehaviour
    {
        const int Width = 1280, Height = 720;
        const int WarmupFrames = 45, SampleFrames = 180;
        readonly WaitForEndOfFrame endOfFrame = new WaitForEndOfFrame();

        GuandaoAtmosphereDemo demo;
        string output;
        Vector3 position;
        Quaternion rotation;
        bool fixedCamera;
        bool sampling;
        int drawChecks, restoreChecks, protectedFrames;
        DepthTextureMode baseDepth;
        Color baseClearColor, baseFogColor, baseAmbient, baseEquator, baseGround, baseSunColor;
        float baseSunIntensity, baseShadow;
        AmbientMode baseAmbientMode;
        FogMode baseFogMode;
        bool baseFog;
        Quaternion baseSunRotation;

        public static string OutputArgument()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-guandao-capture");
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        public void StartCapture(GuandaoAtmosphereDemo sample, string directory)
        {
            demo = sample;
            output = directory;
            Directory.CreateDirectory(output);
            // Keep render and screenshot coroutines running while the capture window loses focus.
            Application.runInBackground = true;
            Application.logMessageReceived += FailOnException;
            StartCoroutine(Run());
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= FailOnException;
            Camera.onPreRender -= CheckDraw;
            Camera.onPostRender -= CheckRestore;
        }

        static void FailOnException(string condition, string stack, LogType type)
        {
            if (type == LogType.Exception) Application.Quit(1);
        }

        void LateUpdate()
        {
            if (fixedCamera) demo.View.transform.SetPositionAndRotation(position, rotation);
        }

        IEnumerator Run()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Screen.SetResolution(Width, Height, FullScreenMode.Windowed);
            demo.driver.enabled = false;
            var view = demo.View;
            var route = demo.driver.Route;
            var sceneBaseline = RoutePosition(1.45f, 28.7f, 2.62f);
            position = sceneBaseline;
            rotation = Quaternion.LookRotation(RoutePosition(-3.9f, 42.6f, 2.72f) - position);
            fixedCamera = true;
            var roadHud = route.GetComponentInChildren<Canvas>();
            roadHud.enabled = false;

            demo.atmosphere.Quality = GuandaoAtmosphereQuality.Off;
            while (!SplashScreen.isFinished) yield return null;
            yield return Frames(12);
            SaveBaseline();
            Camera.onPreRender += CheckDraw;
            Camera.onPostRender += CheckRestore;
            Debug.Log($"GUANDAO ENV {Application.unityVersion}; graphics={SystemInfo.graphicsDeviceType}; device={SystemInfo.graphicsDeviceName}; " +
                $"resolution={Screen.width}x{Screen.height}; pipeline={(GraphicsSettings.currentRenderPipeline ? "SRP" : "Built-in")}; " +
                $"color={QualitySettings.activeColorSpace}; vsync={QualitySettings.vSyncCount}; target={Application.targetFrameRate}; " +
                $"MSAA={QualitySettings.antiAliasing}; renderPath={view.actualRenderingPath}; timing={FrameTimingManager.IsFeatureEnabled()}");
            string pose = FormattableString.Invariant($"eye={position:F3}, rotation={rotation.eulerAngles:F3}, fov={view.fieldOfView:F2}");
            Debug.Log($"GUANDAO FIXED {pose}");

            yield return Screenshot("01-baseline", 0);
            demo.atmosphere.Quality = GuandaoAtmosphereQuality.High;
            yield return Screenshot("02-sunny", 0);
            yield return Screenshot("03-dusk", 1);
            yield return Screenshot("04-rain-night", 2);
            demo.atmosphere.Quality = GuandaoAtmosphereQuality.Low;
            yield return Screenshot("05-rain-night-low", 2);

            var schedule = new[]
            {
                GuandaoAtmosphereQuality.Off, GuandaoAtmosphereQuality.Low, GuandaoAtmosphereQuality.High,
                GuandaoAtmosphereQuality.High, GuandaoAtmosphereQuality.Low, GuandaoAtmosphereQuality.Off
            };
            using (var csv = new StreamWriter(Path.Combine(output, "performance-frames.csv")))
            {
                csv.WriteLine("run,quality,frame,wall_ms,cpu_frame_ms,gpu_frame_ms");
                for (int i = 0; i < schedule.Length; i++)
                    yield return Measure(schedule[i], i + 1, csv);
            }

            fixedCamera = false;
            roadHud.enabled = true;
            yield return IntenseCombat();
            demo.atmosphere.Quality = GuandaoAtmosphereQuality.High;
            yield return Screenshot("06-combat-rain-night", 2);

            Require(drawChecks > 0 && restoreChecks > 0 && protectedFrames > 0,
                "Expected native draw, restore and protected combat callbacks.");
            route.Leave();
            yield return Frames(4);
            Require(!route.gameObject.activeSelf && view.GetCommandBuffers(CameraEvent.BeforeForwardAlpha).Length == 0,
                "Leaving the route removed the camera command.");
            CheckBaseline();
            int drawsBeforeReentry = drawChecks;
            // The renderer registers its restoration callback again when the route reactivates.
            Camera.onPostRender -= CheckRestore;
            demo.driver.PreviewHighway();
            Camera.onPostRender += CheckRestore;
            yield return Frames(4);
            Require(route.gameObject.activeSelf && drawChecks > drawsBeforeReentry,
                "Re-entering the generated route did not restore atmosphere rendering.");
            route.Leave();
            yield return Frames(4);
            CheckBaseline();
            Debug.Log($"GUANDAO PASS {drawChecks} scoped draws, {restoreChecks} restores, {protectedFrames} protected combat draws; route exit and re-entry clean");
            Application.Quit();
        }

        Vector3 RoutePosition(float x, float z, float height) => demo.driver.Route.World(x, z) + Vector3.up * height;

        IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return endOfFrame;
        }

        IEnumerator Screenshot(string id, int preset)
        {
            demo.SetPreset(preset);
            RoadWeather sourceWeather = demo.WeatherSource.ReadWeather();
            Require(preset == 2 ? sourceWeather is { Rain: > .9f, Wetness: 1f } && sourceWeather.Wind.sqrMagnitude > .25f
                : sourceWeather.Rain == 0f, "Preview preset did not go through the existing road weather source.");
            yield return Frames(5);
            var capture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            var previousTarget = RenderTexture.active;
            RenderTexture.active = null;
            capture.ReadPixels(new Rect(0, 0, capture.width, capture.height), 0, 0, false);
            RenderTexture.active = previousTarget;
            File.WriteAllBytes(Path.Combine(output, id + ".png"), capture.EncodeToPNG());
            Debug.Log($"GUANDAO CAPTURE {id} {capture.width}x{capture.height}; combat={demo.Game.Active}; " +
                      $"quality={demo.atmosphere.Quality}; eye={demo.View.transform.position:F3}");
            Destroy(capture);
        }

        IEnumerator Measure(GuandaoAtmosphereQuality quality, int run, StreamWriter csv)
        {
            demo.atmosphere.Quality = quality;
            sampling = true;
            yield return Frames(WarmupFrames);
            bool native = FrameTimingManager.IsFeatureEnabled();
            var timing = new FrameTiming[1];
            var wall = new List<double>(SampleFrames);
            var cpu = new List<double>(SampleFrames);
            var gpu = new List<double>(SampleFrames);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int frame = 1; frame <= SampleFrames; frame++)
            {
                if (native) FrameTimingManager.CaptureFrameTimings();
                yield return endOfFrame;
                double milliseconds = watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                wall.Add(milliseconds);
                var captured = native && FrameTimingManager.GetLatestTimings(1, timing) != 0;
                double frameCpu = captured ? timing[0].cpuFrameTime : 0;
                double frameGpu = captured ? timing[0].gpuFrameTime : 0;
                if (frameCpu > 0) cpu.Add(frameCpu);
                if (frameGpu > 0) gpu.Add(frameGpu);
                csv.WriteLine(FormattableString.Invariant($"{run},{quality},{frame},{milliseconds:F4},{frameCpu:F4},{frameGpu:F4}"));
            }
            sampling = false;
            csv.Flush();
            Debug.Log(FormattableString.Invariant($"GUANDAO PERF {quality} run={run} n={wall.Count} wall-p50={Percentile(wall, .5):F3} wall-p95={Percentile(wall, .95):F3} cpu-p50={Percentile(cpu, .5):F3} gpu-p50={Percentile(gpu, .5):F3} gpu-n={gpu.Count}"));
        }

        static double Percentile(List<double> times, double fraction)
        {
            if (times.Count == 0) return 0;
            return times.OrderBy(value => value).ElementAt(Mathf.CeilToInt((float)(times.Count * fraction)) - 1);
        }

        IEnumerator IntenseCombat()
        {
            Highway game = demo.Game;
            game.X = -.15f;
            game.Z = 55.85f;
            game.Tick(0, 0, false, false, false);
            Require(game.Active, "Courtyard combat did not start.");
            // Fixture jumps to the final courtyard wave through the normal reinforcement transition.
            while (game.Wave < 2)
            {
                foreach (var foe in game.Foes) foe.Hp = 0;
                game.Tick(0, 0, false, false, false);
            }
            var boss = game.Foes[0];
            boss.Hp = 224;
            if (!game.Journey.Staff) game.Journey.EquipStaff();
            boss.X = game.X + .78f;
            boss.Z = game.Z + 2.08f;
            game.Foes[1].X = -2.35f;
            game.Foes[1].Z = game.Z + .75f;
            game.Foes[1].Stun = 200;
            game.Foes[2].X = 3.1f;
            game.Foes[2].Z = game.Z + 2.65f;
            game.Foes[2].Stun = 200;
            demo.driver.Route.ResetActors();
            yield return Frames(2);

            for (int i = 0; i < 200 && boss.Tell != 1; i++)
                game.Tick(0, 0, false, false, false);
            Require(boss.Tell == 1, "Existing enemy AI did not reach the boss strike.");
            game.Tick(0, 0, false, false, true);
            Require(game.Counter > 0, "Existing guard timing did not trigger a parry.");
            Debug.Log($"GUANDAO COMBAT wave={game.Wave + 1}/{game.Waves}; bossHp={boss.Hp}; guardCounter={game.Counter}; {game.Feedback}");
            yield return Frames(25);
        }

        void SaveBaseline()
        {
            baseDepth = demo.View.depthTextureMode;
            baseClearColor = demo.View.backgroundColor;
            baseFog = RenderSettings.fog;
            baseFogMode = RenderSettings.fogMode;
            baseFogColor = RenderSettings.fogColor;
            baseAmbientMode = RenderSettings.ambientMode;
            baseAmbient = RenderSettings.ambientSkyColor;
            baseEquator = RenderSettings.ambientEquatorColor;
            baseGround = RenderSettings.ambientGroundColor;
            baseSunColor = demo.sun.color;
            baseSunIntensity = demo.sun.intensity;
            baseShadow = demo.sun.shadowStrength;
            baseSunRotation = demo.sun.transform.rotation;
        }

        void CheckDraw(Camera camera)
        {
            if (sampling || camera != demo.View) return;
            if (!demo.atmosphere.isActiveAndEnabled || demo.atmosphere.Quality == GuandaoAtmosphereQuality.Off)
            {
                CheckBaseline();
                return;
            }

            Require((camera.depthTextureMode & DepthTextureMode.Depth) != 0 &&
                    camera.GetCommandBuffers(CameraEvent.BeforeForwardAlpha).Length == 1, "Active drawing did not bind depth and command.");
            if (demo.Game.Active)
            {
                Require(demo.sun.intensity >= .55f && RenderSettings.ambientSkyColor.r >= .46f &&
                        RenderSettings.fogDensity <= .026f * .47f + .0001f,
                    "Live courtyard did not apply the combat light and fog limits.");
                protectedFrames++;
            }
            drawChecks++;
        }

        void CheckRestore(Camera camera)
        {
            if (sampling || camera != demo.View) return;
            CheckBaseline();
            restoreChecks++;
        }

        void CheckBaseline()
        {
            Require(demo.View.depthTextureMode == baseDepth && demo.View.backgroundColor == baseClearColor &&
                    demo.View.GetCommandBuffers(CameraEvent.BeforeForwardAlpha).Length == 0 &&
                    RenderSettings.fog == baseFog && RenderSettings.fogMode == baseFogMode &&
                    RenderSettings.fogColor == baseFogColor && Mathf.Approximately(RenderSettings.fogDensity, .026f) &&
                    RenderSettings.ambientMode == baseAmbientMode && RenderSettings.ambientSkyColor == baseAmbient &&
                    RenderSettings.ambientEquatorColor == baseEquator && RenderSettings.ambientGroundColor == baseGround &&
                    demo.sun.color == baseSunColor && Mathf.Approximately(demo.sun.intensity, baseSunIntensity) &&
                    Mathf.Approximately(demo.sun.shadowStrength, baseShadow) &&
                    Quaternion.Angle(demo.sun.transform.rotation, baseSunRotation) < .01f,
                "Camera, sunlight, or scene ambient/fog did not return to the route baseline.");
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}

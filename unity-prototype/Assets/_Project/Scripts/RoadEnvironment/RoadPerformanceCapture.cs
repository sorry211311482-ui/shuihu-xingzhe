using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Xingzhe.Arena;

namespace Xingzhe.RoadEnvironment
{
    [DefaultExecutionOrder(1020)]
    sealed class RoadPerformanceCapture : MonoBehaviour
    {
        const int WarmupFrames = 90;
        const int MeasuredFrames = 240;
        static readonly RoadWeatherPreset[] Presets = { RoadWeatherPreset.Clear, RoadWeatherPreset.Dusk, RoadWeatherPreset.RainNight };
        static readonly RoadQuality[] Grades = { RoadQuality.Performance, RoadQuality.Balanced, RoadQuality.High };
        readonly FrameTiming[] timings = new FrameTiming[1];
        JingyanggangDriver driver;
        RoadEnvironmentController weather;
        Camera lens;
        string output;
        bool scenicView;
        bool isolateGeometry;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartWhenRequested()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-songfengBenchmark");
            if (at < 0 || at + 1 >= args.Length) return;
            var runner = new GameObject("Songfeng performance capture").AddComponent<RoadPerformanceCapture>();
            runner.output = args[at + 1];
            runner.isolateGeometry = Array.IndexOf(args, "-songfengIsolateGeometry") >= 0;
            Application.logMessageReceived += FailOnException;
        }

        static void FailOnException(string condition, string stack, LogType type)
        {
            if (type == LogType.Exception) Application.Quit(1);
        }

        void OnDestroy() => Application.logMessageReceived -= FailOnException;

        IEnumerator Start()
        {
            driver = FindAnyObjectByType<JingyanggangDriver>();
            weather = driver.Route.GetComponent<RoadEnvironmentController>();
            lens = driver.View.GetComponent<Camera>();
            if (!weather) throw new InvalidOperationException("Expected the playable Songfeng road.");
            Directory.CreateDirectory(output);
            yield return null;
            yield return null;

            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            File.WriteAllText(Path.Combine(output, "player-hardware.txt"),
                $"Unity={Application.unityVersion}\nOS={SystemInfo.operatingSystem}\nCPU={SystemInfo.processorType}\nRAM_MiB={SystemInfo.systemMemorySize}\nGPU={SystemInfo.graphicsDeviceName}\nAPI={SystemInfo.graphicsDeviceType}\nScreen={Screen.width}x{Screen.height}\nCamera={lens.pixelWidth}x{lens.pixelHeight}\nDisplay={Screen.currentResolution}\nVSync={QualitySettings.vSyncCount}\nTargetFPS={Application.targetFrameRate}\nFrameTiming={FrameTimingManager.IsFeatureEnabled()}\n");

            using (var writer = File.CreateText(Path.Combine(output, "frame-times.csv")))
            {
                writer.WriteLine("scenario,weather,quality,sample,frame_ms,cpu_ms,gpu_ms");
                driver.enabled = false;
                scenicView = true;
                var road = driver.Route.EnvironmentGame;
                road.X = -1.35f;
                road.Z = 32.3f;
                driver.Route.ResetActors();
                if (isolateGeometry)
                {
                    weather.SelectWeather(RoadWeatherPreset.Clear, true);
                    for (int i = 0; i < 90; i++) yield return null;
                    SaveProof("with-actors");
                    IsolateActors(driver.Hero, driver.Route.Men);
                    SaveProof("without-actors");
                    Application.Quit(0);
                    yield break;
                }
                foreach (var preset in Presets)
                    foreach (var quality in Grades)
                    {
                        yield return Sample(writer, "station", preset, quality);
                        if (quality == RoadQuality.Balanced) SaveProof(preset.ToString());
                    }

                scenicView = false;
                road.Retry();
                driver.Route.ResetActors();
                foreach (var quality in Grades)
                    yield return Sample(writer, "active-wave", RoadWeatherPreset.RainNight, quality, true);
            }
            File.WriteAllText(Path.Combine(output, "completed.txt"), "9 fixed-camera station samples and 3 live-wave samples.");
            Debug.Log($"SONGFENG PERFORMANCE {output}, {Screen.width}x{Screen.height}");
            Application.Quit(0);
        }

        IEnumerator Sample(StreamWriter writer, string scenario, RoadWeatherPreset preset, RoadQuality quality, bool play = false)
        {
            weather.SelectWeather(preset, true);
            weather.SelectQuality(quality);
            int recoveries = 0;
            if (play) yield return EnterCombat();
            for (int i = 0; i < WarmupFrames + MeasuredFrames;)
            {
                if (play)
                {
                    if (!weather.CombatVisibility)
                    {
                        if (++recoveries > 6) throw new InvalidOperationException("Benchmark repeatedly lost the first wave.");
                        yield return EnterCombat();
                    }
                    PlayDefensively(i);
                }
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                if (play && !weather.CombatVisibility) continue;

                if (i >= WarmupFrames)
                {
                    var present = FrameTimingManager.GetLatestTimings(1, timings);
                    writer.WriteLine(FormattableString.Invariant(
                        $"{scenario},{preset},{quality},{i - WarmupFrames},{(double)Time.unscaledDeltaTime * 1000:F4},{(present > 0 ? timings[0].cpuFrameTime : 0):F4},{(present > 0 ? timings[0].gpuFrameTime : 0):F4}"));
                }
                i++;
            }
            writer.Flush();
        }

        IEnumerator EnterCombat()
        {
            if (driver.Route.EnvironmentDefeated)
            {
                PlayFrame(Vector3.zero, retry: true);
                yield return null;
            }
            float deadline = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < deadline && !weather.CombatVisibility)
            {
                PlayFrame(Vector3.forward);
                yield return null;
            }
            if (!weather.CombatVisibility)
                throw new InvalidOperationException("The playable driver did not reach the first active wave.");
        }

        void PlayDefensively(int frame)
        {
            int position = frame % 60;
            var side = (frame / 60) % 2 == 1 ? Vector3.right : Vector3.left;
            PlayFrame(position < 22 ? side : Vector3.zero, guard: position > 0 && position < 37,
                dodge: position == 0);
        }

        void PlayFrame(Vector3 movement, bool retry = false, bool guard = false, bool dodge = false)
        {
            driver.ApplyRecordedHighwayInput(movement, false, false, retry, false, guard, dodge, Time.unscaledDeltaTime);
        }

        void IsolateActors(Transform hero, Transform[] foes)
        {
            using var log = File.CreateText(Path.Combine(output, "actor-bounds.txt"));
            foreach (var actor in new[] { hero, foes[0], foes[1], foes[2] })
            {
                log.WriteLine($"Actor {actor.name} at {actor.position}");
                foreach (var renderer in actor.GetComponentsInChildren<Renderer>(true))
                {
                    log.WriteLine($"{renderer.name} bounds {renderer.bounds} forced off {renderer.forceRenderingOff}");
                    renderer.forceRenderingOff = true;
                }
            }
        }

        void SaveProof(string name)
        {
            var previous = RenderTexture.active;
            int width = lens.pixelWidth, height = lens.pixelHeight;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                lens.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                lens.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(output, name + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                lens.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(pixels);
            }
        }

        void LateUpdate()
        {
            if (!scenicView || !lens) return;
            var position = driver.Route.World(.95f, 29.4f) + Vector3.up * 2.55f;
            lens.transform.SetPositionAndRotation(position, Quaternion.LookRotation(new Vector3(-.19f, -.139f, 1)));
        }
    }
}

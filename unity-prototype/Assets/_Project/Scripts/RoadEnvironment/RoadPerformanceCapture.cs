#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartWhenRequested()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-songfengBenchmark");
            if (at < 0 || at + 1 >= args.Length) return;
            var runner = new GameObject("Songfeng performance capture").AddComponent<RoadPerformanceCapture>();
            runner.output = args[at + 1];
        }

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
                foreach (var preset in Presets)
                    foreach (var quality in Grades)
                        yield return Sample(writer, "station", preset, quality);

                SaveProof();
                scenicView = false;
                driver.enabled = true;
                var keyboard = InputSystem.AddDevice<Keyboard>();
                keyboard.MakeCurrent();
                try
                {
                    foreach (var quality in Grades)
                        yield return Sample(writer, "active-wave", RoadWeatherPreset.RainNight, quality, keyboard);
                }
                finally
                {
                    InputSystem.RemoveDevice(keyboard);
                }
            }
            File.WriteAllText(Path.Combine(output, "completed.txt"), "9 fixed-camera station samples and 3 live-wave samples.");
            Debug.Log($"SONGFENG PERFORMANCE {output}, {Screen.width}x{Screen.height}");
            Application.Quit(0);
        }

        IEnumerator Sample(StreamWriter writer, string scenario, RoadWeatherPreset preset, RoadQuality quality, Keyboard keyboard = null)
        {
            weather.SelectWeather(preset, true);
            weather.SelectQuality(quality);
            int recoveries = 0;
            if (keyboard != null) yield return EnterCombat(keyboard);
            for (int i = 0; i < WarmupFrames + MeasuredFrames;)
            {
                if (keyboard != null)
                {
                    if (!weather.CombatVisibility)
                    {
                        if (++recoveries > 6) throw new InvalidOperationException("Benchmark repeatedly lost the first wave.");
                        yield return EnterCombat(keyboard);
                    }
                    PlayDefensively(keyboard, i);
                }
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                if (keyboard != null && !weather.CombatVisibility) continue;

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

        IEnumerator EnterCombat(Keyboard keyboard)
        {
            if (driver.Route.EnvironmentDefeated)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                yield return null;
            }
            float deadline = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < deadline && !weather.CombatVisibility)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                yield return null;
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            if (!weather.CombatVisibility)
                throw new InvalidOperationException("The playable driver did not reach the first active wave.");
        }

        static void PlayDefensively(Keyboard keyboard, int frame)
        {
            bool right = (frame / 60) % 2 == 1;
            int position = frame % 60;
            var direction = right ? Key.D : Key.A;
            var keys = position == 0 ? new KeyboardState(direction, Key.Space) :
                position < 22 ? new KeyboardState(direction, Key.F) :
                position < 37 ? new KeyboardState(Key.F) : new KeyboardState();
            InputSystem.QueueStateEvent(keyboard, keys);
        }

        void SaveProof()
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
                File.WriteAllBytes(Path.Combine(output, "player-station.png"), pixels.EncodeToPNG());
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
#endif

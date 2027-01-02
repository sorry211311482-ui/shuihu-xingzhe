using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using Xingzhe.Arena;
using Xingzhe.RoadEnvironment;
using Debug = UnityEngine.Debug;

// This component is staged only for test builds. It never launches from ordinary gameplay.
[DefaultExecutionOrder(2100)]
public sealed class VegetationOffscreenBench : MonoBehaviour
{
    const int Width = 1920;
    const int Height = 1080;
    const int Warmup = 45;
    const int Samples = 120;
    const int Rounds = 3;
    static readonly string[] Views = { "shoulder", "station", "approach" };
    static readonly Vector3[] Positions = {
        new Vector3(3.68f, 1.34f, 46.8f), new Vector3(.95f, 2.55f, 29.4f), new Vector3(.60f, 6.8f, 12f)
    };
    static readonly Vector3[] Directions = {
        new Vector3(.575f, -.17f, 1), new Vector3(-.19f, -.139f, 1), new Vector3(.09f, -.18f, 1)
    };
    static readonly RoadWeatherPreset[] Weathers = { RoadWeatherPreset.Clear, RoadWeatherPreset.Dusk, RoadWeatherPreset.RainNight };
    string destination;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        var args = Environment.GetCommandLineArgs();
        int opt = Array.IndexOf(args, "-vegetationOffscreen");
        if (opt < 0 || opt >= args.Length - 1) return;
        new GameObject("Offscreen comparison").AddComponent<VegetationOffscreenBench>().destination = args[opt + 1];
    }

    IEnumerator Start()
    {
        Application.runInBackground = true;
        Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 0;
        var driver = FindAnyObjectByType<JingyanggangDriver>();
        if (!driver) throw new InvalidOperationException("Missing benchmark scene driver.");
        yield return null;
        yield return null;
        var route = driver.Route;
        var weather = route.GetComponent<RoadEnvironmentController>();
        if (!weather || !weather.TryReadGround(route.World(0, 30), out _))
            throw new InvalidOperationException("The environmental scene did not initialize.");
        weather.SelectQuality(RoadQuality.Balanced);
        driver.enabled = false;
        var camera = driver.View.GetComponent<Camera>();
        camera.enabled = false;
        var output = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
        var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        camera.targetTexture = output;
        camera.aspect = Width / (float)Height;
        Directory.CreateDirectory(destination);
        File.WriteAllText(Path.Combine(destination, "hardware.txt"), FormattableString.Invariant(
            $"Unity={Application.unityVersion}\nOS={SystemInfo.operatingSystem}\nCPU={SystemInfo.processorType}\nGPU={SystemInfo.graphicsDeviceName}\nAPI={SystemInfo.graphicsDeviceType}\nCamera={camera.pixelWidth}x{camera.pixelHeight}\nFOV={camera.fieldOfView}\nLOD bias={QualitySettings.lodBias}\nVSync={QualitySettings.vSyncCount}\nQuality=Balanced\nRT={output.width}x{output.height}, {output.format}\nWarmup={Warmup}\nSamples={Samples}\nRounds={Rounds}\n"));
        using var triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        using var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        try
        {
            using var writer = File.CreateText(Path.Combine(destination, "frame-times.csv"));
            writer.WriteLine("view,weather,round,sample,submit_ms,render_sync_ms,triangles,draws");
            using var poses = File.CreateText(Path.Combine(destination, "measured-poses.tsv"));
            poses.WriteLine("view\tweather\tround\tworld_position\teuler_angles");
            var stopwatch = new Stopwatch();
            for (int round = 0; round < Rounds; round++)
            {
                for (int variant = 0; variant < Views.Length * Weathers.Length; variant++)
                {
                    // Rotate the order on each round to reduce warm-cache and thermal order bias.
                    int order = (variant + 4 * round) % (Views.Length * Weathers.Length);
                    int view = order / Weathers.Length;
                    RoadWeatherPreset preset = Weathers[order % Weathers.Length];
                    weather.SelectWeather(preset, true);
                    var at = Positions[view];
                    var position = route.World(at.x, at.z) + Vector3.up * at.y;
                    var rotation = Quaternion.LookRotation(Directions[view]);
                    yield return null;
                    yield return null;
                    for (int i = -Warmup; i < Samples; i++)
                    {
                        // The original preview keeps updating the camera even with the driver disabled.
                        camera.transform.SetPositionAndRotation(position, rotation);
                        Shader.SetGlobalFloat("_RoadClock", (i + Warmup) / 60f);
                        var previous = RenderTexture.active;
                        stopwatch.Restart();
                        camera.Render();
                        double submit = stopwatch.Elapsed.TotalMilliseconds;
                        RenderTexture.active = output;
                        pixel.ReadPixels(new Rect(Width / 2, Height / 2, 1, 1), 0, 0, false);
                        double sync = stopwatch.Elapsed.TotalMilliseconds;
                        RenderTexture.active = previous;
                        if (Vector3.Distance(camera.transform.position, position) > .001f ||
                            Quaternion.Angle(camera.transform.rotation, rotation) > .05f)
                            throw new InvalidOperationException($"Unexpected camera pose for {Views[view]}.");
                        if (i == 0)
                            poses.WriteLine(FormattableString.Invariant($"{Views[view]}\t{preset}\t{round}\t{camera.transform.position:F4}\t{camera.transform.eulerAngles:F4}"));
                        yield return null;
                        if (i >= 0)
                            writer.WriteLine(FormattableString.Invariant($"{Views[view]},{preset},{round},{i},{submit:F4},{sync:F4},{(triangles.Valid ? triangles.LastValue : -1)},{(draws.Valid ? draws.LastValue : -1)}"));
                    }
                    writer.Flush();
                }
            }
            File.WriteAllText(Path.Combine(destination, "completed.txt"), "27 passes × 120 offscreen samples completed.");
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(output);
            Destroy(pixel);
        }
        Debug.Log("Offscreen vegetation comparison complete: " + destination);
        Application.Quit(0);
    }
}

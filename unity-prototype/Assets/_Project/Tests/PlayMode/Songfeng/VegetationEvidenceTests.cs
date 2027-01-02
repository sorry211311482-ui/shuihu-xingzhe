#if UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Xingzhe.Arena;
using Xingzhe.Progression;
using Xingzhe.RoadEnvironment;
using Object = UnityEngine.Object;

public sealed class VegetationEvidenceTests
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    const int MotionFps = 24;
    const int MotionFrames = 240;
    static readonly RoadWeatherPreset[] Presets = {
        RoadWeatherPreset.Clear, RoadWeatherPreset.Dusk, RoadWeatherPreset.RainNight
    };

    [UnityTest]
    [Timeout(240000)]
    public IEnumerator MatchedCamerasAndContinuousRoadPass()
    {
        var args = Environment.GetCommandLineArgs();
        var index = Array.IndexOf(args, "-vegetationEvidence");
        Assert.GreaterOrEqual(index, 0);
        var output = args[index + 1];
        Directory.CreateDirectory(output);
        var frames = Path.Combine(output, "motion");
        Directory.CreateDirectory(frames);
        Assert.AreNotEqual(GraphicsDeviceType.Null, SystemInfo.graphicsDeviceType);
        EditorSceneManager.LoadSceneInPlayMode("Assets/SongfengWeatherDemo.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        yield return null;
        var driver = Object.FindAnyObjectByType<JingyanggangDriver>();
        var route = driver.Route;
        var weather = route.GetComponent<RoadEnvironmentController>();
        var camera = driver.View.GetComponent<Camera>();
        var road = (Highway)typeof(JingyanggangDriver).GetField("highway", Private).GetValue(driver);
        var control = typeof(JingyanggangDriver).GetMethod("DriveHighway", Private);
        driver.enabled = false;
        camera.enabled = false;
        int previousCapture = Time.captureFramerate;
        Time.captureFramerate = MotionFps;
        try
        {
            road.X = -1.35f;
            road.Z = 32.3f;
            control.Invoke(driver, new object[] { Vector3.zero, false, false, false, false, 1f / MotionFps });
            route.ResetActors();
            weather.SelectQuality(RoadQuality.Balanced);

            using var layout = File.CreateText(Path.Combine(output, "scene-inventory.tsv"));
            layout.WriteLine("name\tparent\ttriangles\tworld-center\tworld-size");
            foreach (var mesh in route.GetComponentsInChildren<MeshFilter>())
            {
                if (!(mesh.name.StartsWith("Pine", StringComparison.Ordinal) || mesh.name.StartsWith("Reeds", StringComparison.Ordinal) ||
                      mesh.name.StartsWith("Grass", StringComparison.Ordinal) || mesh.name == "路肩草丛" || mesh.name == "辙")) continue;
                var render = mesh.GetComponent<MeshRenderer>();
                layout.WriteLine(FormattableString.Invariant($"{mesh.name}\t{mesh.transform.parent.name}\t{Triangles(mesh.sharedMesh)}\t{render.bounds.center:F3}\t{render.bounds.size:F3}"));
            }
            layout.Flush();
            float deepest = 0;
            using (var pictures = new Picture(camera, 1440, 810))
            using (var states = File.CreateText(Path.Combine(output, "weather-samples.tsv")))
            {
                states.WriteLine("preset\twetness\train\twind\tfirm\tmud\tpuddle\tleaves\tground-height-offset-m");
                foreach (var preset in Presets)
                {
                    weather.SelectWeather(preset, true);
                    yield return null;
                    yield return null;
                    var materials = route.transform.Find("官道 · 松风驿/辙").GetComponent<Renderer>().sharedMaterial;
                    Assert.AreEqual("Songfeng/Mud", materials.shader.name);
                    Assert.IsNotNull(materials.GetTexture("_BumpMap"));
                    Assert.IsNotNull(materials.GetTexture("_MainTex"));
                    Assert.AreEqual(weather.Wetness, Shader.GetGlobalFloat("_RoadWetness"), .0005);
                    var counts = new int[4];
                    deepest = 0;
                    for (int z = 10; z < 67; z++)
                        foreach (float x in new[] { -4.5f, -1.34f, 0, 1.34f, 4.5f })
                        {
                            Assert.IsTrue(weather.TryReadGround(route.World(x, z), out var sample));
                            Assert.That(Mathf.Abs(sample.Point.y - route.World(x, z).y), Is.LessThan(.03f));
                            if (sample.Surface == RoadSurface.Firm) counts[0]++;
                            else if (sample.Surface == RoadSurface.Mud) counts[1]++;
                            else if (sample.Surface == RoadSurface.Puddle) counts[2]++;
                            else if (sample.Surface == RoadSurface.Leaves) counts[3]++;
                            deepest = Mathf.Max(deepest, Mathf.Abs(sample.Point.y - route.World(x, z).y));
                        }
                    Assert.IsTrue(preset == RoadWeatherPreset.RainNight ? counts[2] > 20 && counts[1] > 0 : counts[0] > 50 && counts[2] == 0);
                    states.WriteLine(FormattableString.Invariant($"{preset}\t{weather.Wetness:F3}\t{weather.Climate.Rain:F3}\t{weather.Climate.Wind.magnitude:F3}\t{counts[0]}\t{counts[1]}\t{counts[2]}\t{counts[3]}\t{deepest:F3}"));
                    camera.transform.SetPositionAndRotation(route.World(.95f, 29.4f) + Vector3.up * 2.55f,
                        Quaternion.LookRotation(new Vector3(-.19f, -.139f, 1)));
                    pictures.Save(Path.Combine(output, preset + "-station.png"), 1.75f);
                    camera.transform.SetPositionAndRotation(route.World(3.68f, 46.8f) + Vector3.up * 1.34f,
                        Quaternion.LookRotation(new Vector3(.575f, -.17f, 1)));
                    pictures.Save(Path.Combine(output, preset + "-shoulder.png"), 1.75f);
                    camera.transform.SetPositionAndRotation(route.World(.17f, 47.4f) + Vector3.up * .56f,
                        Quaternion.LookRotation(new Vector3(.092f, -.16f, 1)));
                    pictures.Save(Path.Combine(output, preset + "-ruts.png"), 1.75f);
                    if (preset == RoadWeatherPreset.Clear)
                        pictures.Save(Path.Combine(output, "Clear-ruts-parallax-disabled.png"), 1.75f,
                            route.World(90, 120));
                    if (preset == RoadWeatherPreset.RainNight)
                        pictures.Save(Path.Combine(output, "RainNight-ruts-phase2.png"), 2.08f);
                }
            }

            weather.SelectWeather(RoadWeatherPreset.Clear, true);
            var climateField = typeof(RoadEnvironmentController).GetField("climate", Private);
            var wetnessField = typeof(RoadEnvironmentController).GetField("wetness", Private);
            var publishWeather = typeof(RoadEnvironmentController).GetMethod("LateUpdate", Private);
            var blendDuration = (float)typeof(RoadEnvironmentController)
                .GetField("BlendSeconds", BindingFlags.Static | BindingFlags.NonPublic).GetRawConstantValue();
            var weatherFrom = weather.Climate;
            var weatherTo = weatherFrom;
            var currentWeather = weatherFrom;
            float elapsed = blendDuration;
            float wetness = 0;
            using var video = new Picture(camera, 1152, 648);
            using var track = File.CreateText(Path.Combine(output, "motion-path.tsv"));
            track.WriteLine("frame\tx\ty\tz\tweather\train\twetness\twind_magnitude");
            for (int frame = 0; frame < MotionFrames; frame++)
            {
                if (frame == 62 || frame == 130)
                {
                    var preset = frame == 62 ? RoadWeatherPreset.Dusk : RoadWeatherPreset.RainNight;
                    weather.SelectWeather(preset);
                    weatherFrom = currentWeather;
                    weatherTo = RoadClimate.Sample(RoadClimate.PresetTime(preset), preset);
                    elapsed = 0;
                }
                float fraction = frame / (MotionFrames - 1f);
                float z = Mathf.Lerp(10.1f, 76.5f, fraction);
                float x = 1.05f + Mathf.Sin(fraction * 4.9f) * 1.35f;
                float y = 2.3f + Mathf.Sin(fraction * 3.2f) * .28f;
                var wanted = route.World(x, z) + Vector3.up * y;
                var rotation = Quaternion.LookRotation(new Vector3(-.22f + Mathf.Sin(fraction * 6.1f) * .28f, -.13f, 1));
                yield return null;
                // Replay the game's blend and wetness curves on the recording clock. GPU readback can change wall-clock time per frame.
                elapsed += 1f / MotionFps;
                currentWeather = RoadClimate.Blend(weatherFrom, weatherTo,
                    Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / blendDuration)));
                wetness = RoadClimate.WetnessAfter(wetness, currentWeather.Rain, 1f / MotionFps);
                climateField.SetValue(weather, currentWeather);
                wetnessField.SetValue(weather, wetness);
                publishWeather.Invoke(weather, null);
                camera.transform.SetPositionAndRotation(wanted, rotation);
                video.Save(Path.Combine(frames, $"{frame:D4}.png"), frame / (float)MotionFps + 1.75f);
                Assert.Less(Vector3.Distance(camera.transform.position, wanted), .001f, $"Camera pose at frame {frame}");
                Assert.Less(Quaternion.Angle(camera.transform.rotation, rotation), .05f, $"Camera rotation at frame {frame}");
                var actual = route.transform.InverseTransformPoint(camera.transform.position);
                track.WriteLine(FormattableString.Invariant($"{frame}\t{actual.x:F4}\t{actual.y:F4}\t{actual.z:F4}\t{weather.Weather}\t{weather.Climate.Rain:F4}\t{weather.Wetness:F4}\t{weather.Climate.Wind.magnitude:F4}"));
            }
            Assert.Greater(weather.Wetness, .65f);
        }
        finally
        {
            Time.captureFramerate = previousCapture;
            camera.enabled = true;
        }
    }

    static long Triangles(Mesh mesh)
    {
        long indices = 0;
        for (int part = 0; part < mesh.subMeshCount; part++) indices += mesh.GetIndexCount(part);
        return indices / 3;
    }

    sealed class Picture : IDisposable
    {
        readonly Camera camera;
        readonly RenderTexture target;
        readonly Texture2D pixels;
        readonly RenderTexture oldTarget;
        readonly float oldAspect;
        public Picture(Camera camera, int width, int height)
        {
            this.camera = camera;
            oldTarget = camera.targetTexture;
            oldAspect = camera.aspect;
            target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            camera.targetTexture = target;
            camera.aspect = width / (float)height;
        }
        public void Save(string path, float clock, Vector3? distantParallaxAnchor = null)
        {
            var previous = RenderTexture.active;
            var hero = Shader.GetGlobalVector("_RoadHero");
            try
            {
                Shader.SetGlobalFloat("_RoadClock", clock);
                if (distantParallaxAnchor.HasValue) Shader.SetGlobalVector("_RoadHero", distantParallaxAnchor.Value);
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                if (distantParallaxAnchor.HasValue) Shader.SetGlobalVector("_RoadHero", hero);
            }
        }
        public void Dispose()
        {
            camera.targetTexture = oldTarget;
            camera.aspect = oldAspect;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
        }
    }
}
#endif

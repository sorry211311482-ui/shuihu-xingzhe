#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Xingzhe.Arena;
using Xingzhe.RoadEnvironment;
using Object = UnityEngine.Object;

public sealed class SongfengVegetationPlayTests
{
    const int Layer = 30;
    const int PixelSize = 224;
    JingyanggangDriver driver;
    RoadEnvironmentController weather;
    Camera probe;
    RenderTexture target;
    Texture2D readback;
    string output;
    Color oldAmbient;
    AmbientMode oldAmbientMode;
    bool oldFog;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Assert.AreNotEqual(GraphicsDeviceType.Null, SystemInfo.graphicsDeviceType);
        EditorSceneManager.LoadSceneInPlayMode("Assets/SongfengWeatherDemo.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        yield return null;
        driver = Object.FindAnyObjectByType<JingyanggangDriver>();
        weather = driver.Route.GetComponent<RoadEnvironmentController>();
        driver.enabled = false;
        driver.View.GetComponent<Camera>().enabled = false;
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-vegetationProof");
        output = index < 0 ? Application.temporaryCachePath : args[index + 1];
        Directory.CreateDirectory(output);
        probe = new GameObject("Only for render tests").AddComponent<Camera>();
        probe.enabled = false;
        probe.fieldOfView = 58;
        probe.clearFlags = CameraClearFlags.SolidColor;
        probe.backgroundColor = Color.black;
        probe.cullingMask = 1 << Layer;
        probe.allowHDR = false;
        target = new RenderTexture(PixelSize, PixelSize, 24, RenderTextureFormat.ARGB32);
        readback = new Texture2D(PixelSize, PixelSize, TextureFormat.RGB24, false);
        probe.targetTexture = target;
        oldAmbientMode = RenderSettings.ambientMode;
        oldAmbient = RenderSettings.ambientLight;
        oldFog = RenderSettings.fog;
    }

    [TearDown]
    public void TearDown()
    {
        RenderSettings.ambientMode = oldAmbientMode;
        RenderSettings.ambientLight = oldAmbient;
        RenderSettings.fog = oldFog;
        Object.Destroy(probe.gameObject);
        Object.Destroy(target);
        Object.Destroy(readback);
    }

    [UnityTest]
    public IEnumerator PatchesUseAllThreeLodsAndReverseTheSameTransition()
    {
        var route = driver.Route;
        var groups = route.GetComponentsInChildren<LODGroup>();
        Assert.AreEqual(80, groups.Length);
        var oldTrees = route.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "Pine" || r.name == "Reeds").ToArray();
        Assert.AreEqual(4, oldTrees.Length);
        Assert.IsTrue(oldTrees.All(r => !r.enabled));
        Assert.IsEmpty(groups.SelectMany(g => g.GetComponentsInChildren<Collider>()));
        using var evidence = File.CreateText(Path.Combine(output, "native-lod-sweep.tsv"));
        evidence.WriteLine("species\tdirection\tdistance_m\tprojected_height\trender_mask");
        foreach (string species in new[] { "Grass", "Reeds", "Pine" })
        {
            var group = groups.First(g => g.name == species + "_05");
            Assert.AreEqual(LODFadeMode.CrossFade, group.fadeMode);
            Assert.IsFalse(group.animateCrossFading);
            var tiers = group.GetLODs();
            Assert.AreEqual(3, tiers.Length);
            var watchers = new List<VegetationDrawProbe>();
            foreach (var tier in tiers)
            {
                var render = tier.renderers.Single();
                render.gameObject.layer = Layer;
                render.shadowCastingMode = ShadowCastingMode.Off;
                var watcher = render.gameObject.AddComponent<VegetationDrawProbe>();
                watcher.Camera = probe;
                watchers.Add(watcher);
            }
            var outward = new int[34];
            var inward = new int[outward.Length];
            for (int direction = 0; direction < 2; direction++)
            {
                for (int i = 0; i < outward.Length; i++)
                {
                    int sample = direction == 0 ? i : outward.Length - i - 1;
                    float projected = Mathf.Lerp(.81f, .14f, sample / (outward.Length - 1f));
                    float distance = PointCamera(group, projected);
                    yield return null;
                    foreach (var watcher in watchers) watcher.Seen = false;
                    probe.Render();
                    int mask = 0;
                    for (int t = 0; t < watchers.Count; t++)
                        if (watchers[t].Seen) mask |= 1 << t;
                    evidence.WriteLine(FormattableString.Invariant($"{species}\t{direction}\t{distance:F3}\t{projected:F3}\t{mask}"));
                    if (direction == 0) outward[sample] = mask;
                    else inward[sample] = mask;
                }
            }
            int[] expected = { 1, 3, 2, 6, 4 };
            CollectionAssert.AreEqual(expected, Changes(outward), $"{species} moving away");
            CollectionAssert.AreEqual(expected, Changes(inward), $"{species} approaching");
            // Unity may submit the incoming renderer at the boundary of a quantized dither band.
            // Compare the measured boundaries to one sample of spatial resolution, and test raster coverage separately.
            foreach (int mask in expected)
                Assert.LessOrEqual(Mathf.Abs(Array.IndexOf(outward, mask) - Array.IndexOf(inward, mask)), 1,
                    $"{species}, mask {mask} moved more than one projected-size sample");
            foreach (var watcher in watchers) watcher.gameObject.layer = 0;
        }
        evidence.Flush();
        weather.enabled = false;
        Assert.IsTrue(oldTrees.All(r => r.enabled));
        Assert.IsTrue(groups.All(g => !g.gameObject.activeInHierarchy));
        weather.enabled = true;
        yield return null;
        yield return null;
        Assert.IsTrue(oldTrees.All(r => !r.enabled));
        Assert.IsTrue(groups.All(g => g.gameObject.activeInHierarchy));
    }

    [UnityTest]
    public IEnumerator DitherMaintainsCoverageAndRealShaderKeepsRootsFixed()
    {
        // A controlled mesh and the same shipped shader isolate the GPU behavior from fog and overlapping branches.
        weather.SelectWeather(RoadWeatherPreset.Clear, true);
        yield return null;
        RenderSettings.fog = false;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.white;
        var shader = Resources.Load<Shader>("RoadEnvironment/Vegetation");
        Assert.IsTrue(shader && shader.isSupported);
        var mat = new Material(shader);
        var objectRoot = new GameObject("Vegetation shader proof");
        objectRoot.transform.position = Vector3.up * 30;
        var group = objectRoot.AddComponent<LODGroup>();
        var quads = new[] { Plane(objectRoot.transform, mat, Color.red), Plane(objectRoot.transform, mat, Color.green), Plane(objectRoot.transform, mat, Color.blue) };
        try
        {
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = false;
            group.SetLODs(new[] {
                new LOD(.50f, new[] { quads[0] }) { fadeTransitionWidth = .21f },
                new LOD(.25f, new[] { quads[1] }) { fadeTransitionWidth = .35f },
                new LOD(0f, new[] { quads[2] })
            });
            group.RecalculateBounds();
            using var data = File.CreateText(Path.Combine(output, "shader-proof.tsv"));
            data.WriteLine("height\tred\tgreen\tblue\tclear");
            int redGreen = 0, greenBlue = 0;
            for (float size = .64f; size >= .18f; size -= .015f)
            {
                PointCamera(group, size);
                yield return null;
                var colors = ReadPixels();
                int red = 0, green = 0, blue = 0, clear = 0;
                for (int y = PixelSize / 2 - 8; y < PixelSize / 2 + 8; y++)
                    for (int x = PixelSize / 2 - 8; x < PixelSize / 2 + 8; x++)
                    {
                        var color = colors[y * PixelSize + x];
                        if (color.r > 30 && color.r > color.g * 2) red++;
                        else if (color.g > 30 && color.g > color.b * 2) green++;
                        else if (color.b > 30 && color.b > color.r * 2) blue++;
                        else clear++;
                    }
                data.WriteLine(FormattableString.Invariant($"{size:F3}\t{red}\t{green}\t{blue}\t{clear}"));
                if (red > 5 && green > 5) redGreen++;
                if (green > 5 && blue > 5) greenBlue++;
                Assert.LessOrEqual(clear, 5, $"Complementary dither exposed background at {size:F2}");
            }
            Assert.Greater(redGreen, 0);
            Assert.Greater(greenBlue, 0);

            group.enabled = false;
            foreach (var quad in quads) quad.enabled = false;
            var blade = Plane(objectRoot.transform, mat, Color.white, .103f, true);
            probe.orthographic = true;
            probe.orthographicSize = .72f;
            probe.transform.SetPositionAndRotation(objectRoot.transform.position + Vector3.back * 4, Quaternion.identity);
            var centers = new int[2, 2];
            var rootRow = Mathf.RoundToInt((.5f - .48f / 1.44f) * PixelSize);
            var tipRow = Mathf.RoundToInt((.5f + .37f / 1.44f) * PixelSize);
            for (int i = 0; i < 2; i++)
            {
                Shader.SetGlobalVector("_RoadWind", i == 0 ? Vector4.zero : new Vector4(1.7f, 0, 0, 0));
                Shader.SetGlobalFloat("_RoadClock", .72f);
                var colors = ReadPixels();
                centers[i, 0] = CenterOfBrightPixels(colors, rootRow);
                centers[i, 1] = CenterOfBrightPixels(colors, tipRow);
            }
            Assert.LessOrEqual(Mathf.Abs(centers[1, 0] - centers[0, 0]), 2);
            Assert.Greater(centers[1, 1] - centers[0, 1], 12);
            data.WriteLine($"calm_root_px\t{centers[0, 0]}\tcalm_tip_px\t{centers[0, 1]}");
            data.WriteLine($"rain_root_px\t{centers[1, 0]}\train_tip_px\t{centers[1, 1]}");
            Object.Destroy(blade.GetComponent<MeshFilter>().sharedMesh);
        }
        finally
        {
            foreach (var quad in quads) Object.Destroy(quad.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(objectRoot);
            Object.Destroy(mat);
        }
    }

    static IEnumerable<int> Changes(int[] masks) =>
        masks.Where((mask, index) => index == 0 || mask != masks[index - 1]);

    float PointCamera(LODGroup group, float projected)
    {
        float tangent = Mathf.Tan(probe.fieldOfView * .5f * Mathf.Deg2Rad);
        float distance = group.size * QualitySettings.lodBias / (2 * tangent * projected);
        var center = group.transform.TransformPoint(group.localReferencePoint);
        var direction = new Vector3(.01f, -.12f, 1).normalized;
        probe.transform.SetPositionAndRotation(center - direction * distance, Quaternion.LookRotation(direction));
        return distance;
    }

    Color32[] ReadPixels()
    {
        var previous = RenderTexture.active;
        try
        {
            probe.Render();
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0, 0, PixelSize, PixelSize), 0, 0);
            readback.Apply();
            return readback.GetPixels32();
        }
        finally { RenderTexture.active = previous; }
    }

    static int CenterOfBrightPixels(Color32[] colors, int y)
    {
        int count = 0, sum = 0;
        for (int x = 0; x < PixelSize; x++)
            if (colors[y * PixelSize + x].r >= 30)
            {
                count++;
                sum += x;
            }
        Assert.Greater(count, 0);
        return sum / count;
    }

    static MeshRenderer Plane(Transform parent, Material material, Color dye, float halfWidth = .5f, bool bend = false)
    {
        var obj = new GameObject("Weighted plane") { layer = Layer };
        obj.transform.SetParent(parent, false);
        Color low = dye, high = dye;
        low.a = 0;
        high.a = bend ? 1 : 0;
        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(-halfWidth, -.5f, 0), new Vector3(halfWidth, -.5f, 0),
                new Vector3(halfWidth, .5f, 0), new Vector3(-halfWidth, .5f, 0) },
            triangles = new[] { 0, 3, 2, 0, 2, 1 },
            colors = new[] { low, low, high, high },
            uv = new[] { Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero }
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        var render = obj.AddComponent<MeshRenderer>();
        render.sharedMaterial = material;
        render.shadowCastingMode = ShadowCastingMode.Off;
        return render;
    }
}

public sealed class VegetationDrawProbe : MonoBehaviour
{
    public Camera Camera;
    public bool Seen;
    void OnWillRenderObject()
    {
        if (UnityEngine.Camera.current == Camera) Seen = true;
    }
}
#endif

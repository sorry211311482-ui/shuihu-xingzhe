using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Xingzhe.Arena;
using Xingzhe.GuandaoAtmosphere;
using Xingzhe.GuandaoAtmosphere.Demo;
using Xingzhe.Progression;
using Object = UnityEngine.Object;

public sealed class SongfengJarAtmosphereTests
{
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly MethodInfo Drive = typeof(JingyanggangDriver).GetMethod("DriveHighway", PrivateInstance);
    static readonly FieldInfo Attack = typeof(JingyanggangDriver).GetField("attack", PrivateInstance);
    static readonly FieldInfo AtmosphereMaterial = typeof(GuandaoAtmosphereController).GetField("material", PrivateInstance);
    static readonly FieldInfo AtmosphereProfile = typeof(GuandaoAtmosphereController).GetField("profile", PrivateInstance);
    static readonly FieldInfo AtmospherePass = typeof(GuandaoAtmosphereController).GetField("pass", PrivateInstance);
    const float CameraFov = 51f;

    GuandaoAtmosphereDemo demo;
    JingyanggangDriver driver;
    HighwayView route;
    Highway road;
    Gamepad pad;
    Transform nearest;
    Transform farther;
    int previousCaptureRate;
    string screenshotDirectory;

    [UnitySetUp]
    public IEnumerator OpenDeliveredPreview()
    {
        previousCaptureRate = Time.captureFramerate;
        Time.captureFramerate = 60;
        yield return SceneManager.LoadSceneAsync("SongfengJarQa");
        yield return null;
        demo = Object.FindAnyObjectByType<GuandaoAtmosphereDemo>();
        Assert.That(demo, Is.Not.Null);
        driver = demo.driver;
        route = driver.Route;
        road = demo.Game;
        Assert.That(road, Is.Not.Null);
        Assert.That(road.Journey.Posts, Is.EqualTo(1));
        Assert.That(road.Z, Is.EqualTo(37));
        Assert.That(route.gameObject.activeInHierarchy, Is.True);
        Assert.That(demo.atmosphere.isActiveAndEnabled, Is.True);
        Assert.That(demo.atmosphere.Quality, Is.EqualTo(GuandaoAtmosphereQuality.High));
        Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null));
        Assert.That(GraphicsSettings.currentRenderPipeline, Is.Null);
        driver.enabled = false;

        var row = route.KnockbackJars
            .Where(jar => jar.localPosition.x < 0f && Mathf.Abs(jar.localPosition.z - Highway.Second) < 8f)
            .OrderBy(jar => jar.localPosition.z)
            .ToArray();
        Assert.That(row, Has.Length.EqualTo(4));
        nearest = row[row.Length - 1];
        farther = row[row.Length - 2];
        Assert.That(Array.IndexOf(route.KnockbackJars, farther), Is.LessThan(Array.IndexOf(route.KnockbackJars, nearest)));

        pad = InputSystem.AddDevice<Gamepad>();
        screenshotDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "evidence", "screenshots"));
        Directory.CreateDirectory(screenshotDirectory);
    }

    [TearDown]
    public void RemoveTestInput()
    {
        if (pad != null) InputSystem.RemoveDevice(pad);
        Time.captureFramerate = previousCaptureRate;
    }

    [UnityTest]
    public IEnumerator SunnyAtThirteen() => VerifyPreset(0, "01-sunny", 13f, 0f);

    [UnityTest]
    public IEnumerator DuskAtSeventeenFortyFive() => VerifyPreset(1, "02-dusk", 17.75f, 0f);

    [UnityTest]
    public IEnumerator RainNightAtTwentyTwoThirty() => VerifyPreset(2, "03-rain-night", 22.5f, .92f);

    IEnumerator VerifyPreset(int preset, string key, float hour, float rain)
    {
        demo.SetPreset(preset);
        var foe = StageIdenticalStrike();
        Step();
        for (int frame = 0; frame < 6; frame++) yield return null;
        Capture(key, "before", hour, rain);

        int hp = road.Hp;
        var shards = StrikeNearestJar(foe, key);
        float hitAt = Time.time;
        var shard = shards.GetComponentsInChildren<MeshFilter>()[0].transform;
        Vector3 shardStart = shard.position;
        for (int frame = 0; frame < 8; frame++) yield return null;
        Assert.That(Vector3.Distance(shardStart, shard.position), Is.GreaterThan(.03f));
        Capture(key, "impact", hour, rain);

        while (shards.gameObject.activeSelf && Time.time - hitAt < 4f) yield return null;
        float recycleSeconds = Time.time - hitAt;
        Assert.That(shards.gameObject.activeSelf, Is.False);
        Assert.That(recycleSeconds, Is.InRange(3.34f, 3.47f));
        AssertOnlyNearestIsBroken();
        Assert.That(road.Hp, Is.EqualTo(hp));
        Debug.Log($"JAR ATMOS {key} recycle elapsed={recycleSeconds:F3}s active={shards.gameObject.activeSelf} hp={road.Hp} broken=1");

        yield return ConfirmDeathAndRetry(foe, shards, key, "after-recycle");

        foe = StageIdenticalStrike();
        var reused = StrikeNearestJar(foe, key);
        Assert.That(reused, Is.SameAs(shards));
        Assert.That(shards.gameObject.activeSelf, Is.True);
        yield return ConfirmDeathAndRetry(foe, shards, key, "with-live-shards");
        Debug.Log($"JAR ATMOS PASS {key} same riposte, nearest jar only, no heal, timed recycle and death retry");
    }

    Highway.Foe StageIdenticalStrike()
    {
        Assert.That(route.KnockbackJars.Count(jar => jar.gameObject.activeSelf), Is.EqualTo(14));
        Assert.That(route.Breakables.All(prop => prop.gameObject.activeSelf), Is.True);
        float z = nearest.localPosition.z + .05f;
        var foe = new Highway.Foe(0, -4.8f, z) { Stun = 240 };
        road.Active = true;
        road.Foes.Clear();
        road.Foes.Add(foe);
        road.X = -4.65f;
        road.Z = z + 1.45f;
        road.Hp = road.Journey.MaxHp - 30;
        route.SpawnWave();
        return foe;
    }

    void Step(bool attack = false)
    {
        Attack.SetValue(driver, attack);
        try {
            Drive.Invoke(driver, new object[] { Vector3.zero, false, false, false, false, 1f / 60f });
        }
        finally {
            Attack.SetValue(driver, false);
        }
    }

    Transform StrikeNearestJar(Highway.Foe foe, string key)
    {
        Vector2 start = new Vector2(foe.X, foe.Z);
        int hp = road.Hp;
        int contact = road.Contacts;
        road.Counter = 44;
        Step(attack: true);
        for (int frame = 0; frame < 35 && road.Contacts == contact; frame++) Step();

        Assert.That(road.Contacts, Is.EqualTo(contact + 1));
        Assert.That(road.Riposte, Is.True);
        Assert.That(foe.Max - foe.Hp, Is.EqualTo(road.Journey.Damage + 34));
        Assert.That(foe.X, Is.EqualTo(start.x));
        Assert.That(start.y, Is.GreaterThan(nearest.localPosition.z));
        Assert.That(nearest.localPosition.z, Is.GreaterThan(farther.localPosition.z));
        Assert.That(foe.Z, Is.LessThan(farther.localPosition.z));
        foreach (var candidate in new[] { nearest, farther }) {
            var surface = candidate.GetComponentsInChildren<MeshRenderer>(true);
            float radius = surface.Max(mesh => Mathf.Max(mesh.bounds.extents.x, mesh.bounds.extents.z));
            Assert.That(Mathf.Abs(candidate.localPosition.x - foe.X), Is.LessThan(.6f + radius));
        }
        AssertOnlyNearestIsBroken();
        Assert.That(road.Hp, Is.EqualTo(hp));

        var shards = nearest.parent.Cast<Transform>().Single(item => item.name == "JarBits(Clone)");
        Assert.That(shards.position, Is.EqualTo(nearest.position));
        Assert.That(shards.gameObject.activeInHierarchy, Is.True);
        Assert.That(shards.GetComponentsInChildren<MeshFilter>(), Has.Length.EqualTo(24));
        Assert.That(shards.GetComponentsInChildren<Collider>(), Is.Empty);
        Debug.Log($"JAR ATMOS {key} riposte hero=({road.X:F3},{road.Z:F3}) " +
            $"foe=({start.x:F3},{start.y:F3})->({foe.X:F3},{foe.Z:F3}) damage={foe.Max - foe.Hp} " +
            $"jarZ={nearest.localPosition.z:F3} fartherJarZ={farther.localPosition.z:F3} broken=1 shards=24 hp={hp}->{road.Hp}");
        return shards;
    }

    void AssertOnlyNearestIsBroken()
    {
        Assert.That(route.KnockbackJars.Where(jar => !jar.gameObject.activeSelf), Is.EqualTo(new[] { nearest }));
        Assert.That(farther.gameObject.activeInHierarchy, Is.True);
        Assert.That(route.Breakables.All(prop => prop.gameObject.activeSelf), Is.True);
    }

    IEnumerator ConfirmDeathAndRetry(Highway.Foe foe, Transform shards, string key, string phase)
    {
        // Stage one HP and an incoming strike, then take lethal damage through the normal combat tick.
        road.Hp = 1;
        road.Freeze = 0;
        foe.X = road.X;
        foe.Z = road.Z - 1.45f;
        foe.Tell = 1;
        foe.Stun = 0;
        foe.Recover = 0;
        Step();
        Assert.That(road.Hp, Is.Zero);
        Assert.That(road.Hurt, Is.GreaterThan(0));
        AssertOnlyNearestIsBroken();
        bool liveAtDeath = shards.gameObject.activeSelf;
        Assert.That(liveAtDeath, Is.EqualTo(phase == "with-live-shards"));

        pad.MakeCurrent();
        driver.enabled = true;
        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.Start));
        for (int frame = 0; frame < 15 && road.Hp == 0; frame++) yield return null;
        driver.enabled = false;
        InputSystem.QueueStateEvent(pad, new GamepadState());
        yield return null;

        Assert.That(road.Hp, Is.EqualTo(road.Journey.MaxHp));
        Assert.That(road.Journey.Posts, Is.EqualTo(1));
        Assert.That(road.Z, Is.EqualTo(37));
        Assert.That(road.Active, Is.False);
        Assert.That(route.KnockbackJars.Count(jar => jar.gameObject.activeSelf), Is.EqualTo(14));
        Assert.That(route.Breakables.All(prop => prop.gameObject.activeSelf), Is.True);
        Assert.That(shards.gameObject.activeSelf, Is.False);
        Debug.Log($"JAR ATMOS {key} retry phase={phase} deathHp=0 activeShardsAtDeath={liveAtDeath} " +
            $"checkpoint={road.Z} restoredJars=14 inactiveShards={(!shards.gameObject.activeSelf)} hp={road.Hp}/{road.Journey.MaxHp}");
    }

    sealed class RenderObservation
    {
        public int Draws;
        public int AtmosphereCommands;
        public DepthTextureMode Depth;
        public RenderingPath Path;
        public float Sun;
        public Color SunTint;
        public float Fog;
        public bool FogEnabled;
        public int WarmLights;
        public int Pass;
        public string Shader;
        public Vector4 Conditions;
        public Vector4 Air;
        public Vector4 Wind;
    }

    void Capture(string key, string phase, float hour, float rain)
    {
        var view = demo.View;
        var observation = new RenderObservation();
        void Record(Camera camera)
        {
            if (camera != view) return;
            observation.Draws++;
            observation.AtmosphereCommands = camera.GetCommandBuffers(CameraEvent.BeforeForwardAlpha)
                .Count(command => command.name == "Guandao Atmosphere");
            observation.Depth = camera.depthTextureMode;
            observation.Path = camera.actualRenderingPath;
            observation.Sun = demo.sun.intensity;
            observation.SunTint = demo.sun.color;
            observation.Fog = RenderSettings.fogDensity;
            observation.FogEnabled = RenderSettings.fog;
            observation.WarmLights = route.GetComponentsInChildren<Light>()
                .Count(light => light.name == "Guandao warm fill" && light.enabled);
            var material = (Material)AtmosphereMaterial.GetValue(demo.atmosphere);
            if (!material) return;
            observation.Pass = (int)AtmospherePass.GetValue(demo.atmosphere);
            observation.Shader = material.shader.name;
            observation.Conditions = material.GetVector("_GuandaoConditions");
            observation.Air = material.GetVector("_GuandaoAir");
            observation.Wind = material.GetVector("_GuandaoWind");
        }

        var previousTarget = view.targetTexture;
        var previousActive = RenderTexture.active;
        Vector3 previousPosition = view.transform.position;
        Quaternion previousRotation = view.transform.rotation;
        float previousFov = view.fieldOfView;
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        Vector3 shotPosition = route.World(-2.1f, 63.2f) + Vector3.up * 2.65f;
        Vector3 aim = route.World(-4.9f, 57.9f) + Vector3.up * .75f;
        string name = key + "-" + phase + ".png";
        Camera.onPreRender += Record;
        try {
            view.transform.SetPositionAndRotation(shotPosition, Quaternion.LookRotation(aim - shotPosition));
            view.fieldOfView = CameraFov;
            view.targetTexture = target;
            view.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            File.WriteAllBytes(Path.Combine(screenshotDirectory, name), image.EncodeToPNG());
        }
        finally {
            Camera.onPreRender -= Record;
            view.targetTexture = previousTarget;
            view.fieldOfView = previousFov;
            view.transform.SetPositionAndRotation(previousPosition, previousRotation);
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(image);
        }

        var profile = (GuandaoAtmosphereProfile)AtmosphereProfile.GetValue(demo.atmosphere);
        Assert.That(profile.name, Is.EqualTo("SongfengPost"));
        var presetWeather = demo.WeatherSource.ReadWeather();
        var expected = profile.Evaluate(hour, rain, combat: true);
        Debug.Log($"JAR ATMOS RENDER {key} {phase} hour={hour:F2} gpu={SystemInfo.graphicsDeviceType} path={observation.Path} " +
            $"draws={observation.Draws} commands={observation.AtmosphereCommands} depth={observation.Depth} pass={observation.Pass} " +
            $"sun={observation.Sun:F3} tint=({observation.SunTint.r:F3},{observation.SunTint.g:F3},{observation.SunTint.b:F3}) " +
            $"fog={observation.Fog:F5} conditions=({observation.Conditions.x:F3},{observation.Conditions.y:F3}," +
            $"{observation.Conditions.z:F3},{observation.Conditions.w:F3}) wind=({observation.Wind.x:F3},{observation.Wind.y:F3}) " +
            $"lamps={observation.WarmLights} camera=({shotPosition.x:F2},{shotPosition.y:F2},{shotPosition.z:F2}) fov={CameraFov} png={name}");

        Assert.That(road.Active && road.Hp > 0, Is.True);
        Assert.That(observation.Draws, Is.EqualTo(1));
        Assert.That(observation.AtmosphereCommands, Is.EqualTo(1));
        Assert.That(observation.Depth.HasFlag(DepthTextureMode.Depth), Is.True);
        Assert.That(observation.Path, Is.EqualTo(RenderingPath.Forward));
        Assert.That(observation.Pass, Is.Zero);
        Assert.That(observation.Shader, Is.EqualTo(profile.atmosphereShader.name));
        Assert.That(presetWeather.Rain, Is.EqualTo(rain).Within(.001f));
        var conditions = new Vector4(rain, expected.Darkness, expected.Lamp, presetWeather.Wetness);
        Assert.That(Vector4.Distance(observation.Conditions, conditions), Is.LessThan(.001f));
        var air = new Vector4(expected.FogNear, expected.FogCap, expected.Beam, expected.RainGain);
        Assert.That(Vector4.Distance(observation.Air, air), Is.LessThan(.001f));
        Assert.That(observation.Sun, Is.EqualTo(expected.Light.intensity).Within(.001f));
        Assert.That(Vector4.Distance(observation.SunTint, expected.Light.sunlight), Is.LessThan(.001f));
        Assert.That(observation.FogEnabled, Is.True);
        Assert.That(observation.Fog, Is.EqualTo(.026f * expected.Light.fogScale).Within(.0001f));
        Assert.That(observation.WarmLights, Is.EqualTo(expected.Lamp > .025f ? 2 : 0));
        if (rain > 0f) {
            Assert.That(presetWeather.Wetness, Is.EqualTo(1f));
            var drawnWind = new Vector2(observation.Wind.x, observation.Wind.y);
            Assert.That(Vector2.Distance(drawnWind, new Vector2(-.544f, .408f)), Is.LessThan(.001f));
        }
        else {
            Assert.That(observation.Wind, Is.EqualTo(Vector4.zero));
        }
    }
}

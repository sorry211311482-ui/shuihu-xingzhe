#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Xingzhe.Arena;
using Xingzhe.Progression;
using Xingzhe.RoadEnvironment;
using Object = UnityEngine.Object;

public sealed class SongfengAnimationIntegrationTests
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    const int Width = 1280, Height = 720;

    struct CameraShot
    {
        public Vector3 Position;
        public Quaternion Rotation;

        public CameraShot(Vector3 position, Vector3 lookAt)
        {
            Position = position;
            Rotation = Quaternion.LookRotation(lookAt - position);
        }
    }

    readonly List<string> checks = new List<string>();
    readonly List<(string lane, int frame, string actor, RoadFootfall step)> landings =
        new List<(string, int, string, RoadFootfall)>();
    JingyanggangDriver driver;
    HighwayView route;
    Highway road;
    RoadEnvironmentController weather;
    Camera lens;
    Transform heroHand, foeHand, heroFoot, heroHead, leftWrist, foeLeftWrist;
    MeshRenderer rain;
    StreamWriter timeline;
    string output, phase;
    int rate, previousRate, previousTargetRate, shotIndex, realGroundMismatches;
    RenderTexture target;
    Texture2D pixels;
    MethodInfo drive;
    FieldInfo attackField;

    [UnitySetUp]
    public IEnumerator LoadFrozenScene()
    {
        string[] args = Environment.GetCommandLineArgs();
        int flag = Array.IndexOf(args, "-animationEvidence");
        Assert.That(flag, Is.GreaterThanOrEqualTo(0));
        bool fast = TestContext.CurrentContext.Test.Name.Contains("120Hz", StringComparison.Ordinal);
        rate = fast ? 120 : 30;
        output = Path.Combine(args[flag + 1], fast ? "play-120" : "play-30");
        Directory.CreateDirectory(output);
        checks.Clear();
        landings.Clear();
        realGroundMismatches = shotIndex = 0;
        previousRate = Time.captureFramerate;
        previousTargetRate = Application.targetFrameRate;
        Time.captureFramerate = rate;
        Application.targetFrameRate = rate;
        EditorSceneManager.LoadSceneInPlayMode("Assets/SongfengWeatherDemo.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        yield return null;
        yield return null;

        driver = Object.FindAnyObjectByType<JingyanggangDriver>();
        Assert.That(driver, Is.Not.Null);
        route = driver.Route;
        road = Read<Highway>(driver, "highway");
        drive = typeof(JingyanggangDriver).GetMethod("DriveHighway", Private);
        attackField = typeof(JingyanggangDriver).GetField("attack", Private);
        // The scene initializes normally. Drive its existing input method with repeatable inputs.
        driver.enabled = false;
        weather = route.GetComponent<RoadEnvironmentController>();
        lens = driver.View.GetComponent<Camera>();
        rain = route.GetComponentsInChildren<MeshRenderer>(true)
            .Single(renderer => renderer.sharedMaterial && renderer.sharedMaterial.shader.name == "Songfeng/Rain");
        Pass(driver.TownPreview && road.Journey.Departed && ReferenceEquals(route.CharacterEnvironment, weather),
            "Saved Songfeng scene initialized the real environment provider and temporary road progress.");
        Pass(route.Men.All(actor => actor.GetComponent<RoadCharacterAnimation>()) &&
            driver.Hero.GetComponent<RoadCharacterAnimation>(), "Wu Song and all three raider instances have the animation layer.");
        Pass(lens.GetComponent<RoadOpaqueEffects>().isActiveAndEnabled && route.GetComponent("GuandaoAtmosphereController"),
            "The original skybox and camera atmosphere are enabled.");

        heroHand = Bone(driver.Hero, "RightHand");
        foeHand = Bone(route.Men[1], "RightHand");
        heroFoot = Bone(driver.Hero, "LeftFoot");
        heroHead = Bone(driver.Hero, "Head");
        leftWrist = Bone(driver.Hero, "LeftHand");
        foeLeftWrist = Bone(route.Men[1], "LeftHand");
        Watch(driver.Hero, "WuSong");
        for (int i = 0; i < route.Men.Length; i++) Watch(route.Men[i], "Raider" + i);
        timeline = new StreamWriter(Path.Combine(output, "timeline.csv"));
        timeline.WriteLine("frame,section,preset,rain,wetness,wind,material_rain,wind_meshes,combat,model_active,guard,hp,posts,wave,hero_x,hero_z,raider_x,raider_z,hero_left_hand_y,foe_left_hand_y,footfalls,footprints,pool_pieces,pool_ripples,dt,file");
    }

    [TearDown]
    public void ReleaseCapture()
    {
        timeline?.Dispose();
        timeline = null;
        if (pixels) Object.DestroyImmediate(pixels);
        if (target) Object.DestroyImmediate(target);
        Time.captureFramerate = previousRate;
        Application.targetFrameRate = previousTargetRate;
        if (output == null) return;
        File.WriteAllLines(Path.Combine(output, "checks.txt"), checks);
        File.WriteAllLines(Path.Combine(output, "footfalls.csv"),
            new[] { "section,frame,actor,side,surface,x,y,z,normal_x,normal_y,normal_z" }
            .Concat(landings.Select(item =>
            {
                var ground = item.step.Ground;
                var point = ground.Point - route.transform.position;
                var normal = ground.Normal;
                return FormattableString.Invariant(
                    $"{item.lane},{item.frame},{item.actor},{(item.step.IsLeft ? "L" : "R")},{ground.Surface},{point.x:F4},{ground.Point.y:F4},{point.z:F4},{normal.x:F5},{normal.y:F5},{normal.z:F5}");
            })));
    }

    [UnityTest]
    public IEnumerator ActualWeatherComparisonGuardExitRetryAndFootfalls()
    {
        target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        Directory.CreateDirectory(Path.Combine(output, "frames"));
        weather.SelectQuality(RoadQuality.High);
        var station = new CameraShot(At(.9f, 29.45f, 1.55f), At(-.77f, 35.88f, 1.26f));
        PoseScene(-.64f, 33.05f, .76f, 33.58f);
        driver.Hero.rotation = Quaternion.LookRotation(new Vector3(.10f, 0, -.99f));
        Vector3 fixedHero = driver.Hero.position;
        Vector3 fixedRaider = route.Men[1].position;

        weather.SelectWeather(RoadWeatherPreset.Clear, true);
        yield return Wait(24);
        CheckWeather(RoadWeatherPreset.Clear, raining: false);
        float clearHero = leftWrist.position.y;
        float clearRaider = foeLeftWrist.position.y;
        phase = "station-clear";
        for (int i = 0; i < 48; i++) { yield return null; Capture(station); }

        weather.SelectWeather(RoadWeatherPreset.RainNight, true);
        phase = "station-rain-onset";
        for (int i = 0; i < 26; i++) { yield return null; Capture(station); }
        CheckWeather(RoadWeatherPreset.RainNight, raining: true);
        Pass(Vector3.Distance(fixedHero, driver.Hero.position) < .001f &&
            Vector3.Distance(fixedRaider, route.Men[1].position) < .001f, "Same hero and raider root poses for the paired weather shots.");
        Pass(leftWrist.position.y > clearHero + .26f && foeLeftWrist.position.y > clearRaider + .25f,
            FormattableString.Invariant($"Rain shelter raised the free wrists by {leftWrist.position.y-clearHero:F3} m (hero), {foeLeftWrist.position.y-clearRaider:F3} m (raider)."));
        phase = "station-rain";
        for (int i = 0; i < 48; i++) { yield return null; Capture(station); }

        // Move the actors along the existing surface. Leave ample distance before the first encounter.
        for (int lane = 0; lane < 3; lane++)
            yield return WalkLane(lane, film: true);

        road.Retry();
        Assert.IsTrue(road.Journey.EquipBlade());
        PoseScene(.04f, 18.3f, .12f, 19.88f);
        road.Foes[0].Recover = 80;
        road.Foes[1].Recover = 80;
        var guardShot = new CameraShot(At(2.87f, 15.30f, 2.16f), At(.13f, 19.27f, 1.06f));
        weather.SelectWeather(RoadWeatherPreset.Clear, true);
        Drive(guard: true);
        yield return Wait(8);
        Pass(road.Active && road.Blocking && weather.CombatVisibility && driver.DaoModel.gameObject.activeInHierarchy,
            "The equipped blade guard is active in the real encounter.");
        road.Freeze = 2;
        yield return null;
        var guardPosition = GuardPosition();
        var guardRotation = GuardRotation();
        phase = "guard-clear";
        for (int i = 0; i < 25; i++) { yield return null; Capture(guardShot); }

        weather.SelectWeather(RoadWeatherPreset.RainNight, true);
        yield return Wait(14);
        CheckWeather(RoadWeatherPreset.RainNight, raining: true);
        float gripError = guardPosition.Zip(GuardPosition(), Vector3.Distance).Max();
        float rotationError = guardRotation.Zip(GuardRotation(), Quaternion.Angle).Max();
        Pass(road.Blocking && gripError < .002f && rotationError < .15f,
            FormattableString.Invariant($"Equal guard wrists, weapons, head and sole under clear and rain; max {gripError:F5} m, {rotationError:F4} deg."));
        phase = "guard-rain";
        for (int i = 0; i < 25; i++) { yield return null; Capture(guardShot); }

        road.Freeze = 0;
        for (int i = 0; i < 8; i++) { Drive(guard: true); yield return null; }
        Highway.Impact? observed = null;
        road.Contact += (impact, x, z, dx, dz) => observed = impact;
        road.Foes[0].Tell = 1;
        phase = "rain-guard-impact";
        Drive(guard: true);
        yield return null;
        for (int i = 0; i < 21; i++) { Capture(guardShot); Drive(guard: true); yield return null; }
        Pass(observed == Highway.Impact.Guard || observed == Highway.Impact.Parry,
            "The existing enemy attack delivered a guard/parry contact in rain.");

        // Stage the final two opponents. Their hit and the checkpoint transition run through the real combat model.
        road.Wave = road.Waves - 1;
        road.Foes[0].X = road.X - .12f; road.Foes[0].Z = road.Z + 1.26f;
        road.Foes[1].X = road.X + .16f; road.Foes[1].Z = road.Z + 1.52f;
        foreach (var foe in road.Foes) { foe.Hp = 1; foe.Tell = 0; foe.Strike = 0; foe.Recover = 60; }
        phase = "combat-finishes";
        float combatHand = leftWrist.position.y;
        bool attackSeen = false;
        for (int i = 0; i < 29 && road.Journey.Posts == 0; i++)
        {
            Drive(hit: i == 0);
            yield return null;
            attackSeen |= road.Swing > 0;
            Capture(guardShot);
        }
        Pass(attackSeen && road.Journey.Posts == 1 && !road.Active, "An authored equipped attack completed the staged wave through the real combat model.");
        phase = "post-combat";
        var recoveryShot = new CameraShot(At(1.81f, 21.36f, 1.77f), At(.06f, 18.12f, 1.19f));
        for (int i = 0; i < 49; i++) { yield return null; Capture(recoveryShot); }
        Pass(!weather.CombatVisibility && leftWrist.position.y > combatHand + .19f,
            FormattableString.Invariant($"After the fight the free wrist rose by {leftWrist.position.y-combatHand:F3} m and environment combat mode cleared."));

        // As in the production retry path, a real enemy strike reaches zero HP before Enter/retry.
        PoseScene(0f, 56.3f, .2f, 57.28f);
        road.Hp = 1;
        road.Foes[0].Tell = 1;
        Drive();
        yield return null;
        Pass(road.Hp == 0 && observed == Highway.Impact.Hurt, "A real enemy strike produced the staged defeat.");
        phase = "defeat";
        var lostShot = new CameraShot(At(2.38f, 59.38f, 1.87f), At(.05f, 56.45f, 1.05f));
        for (int i = 0; i < 19; i++) { Capture(lostShot); yield return null; }
        int stepsBeforeRetry = landings.Count;
        long marksBeforeRetry = weather.FootprintsCreated;
        phase = "retry";
        Drive(retry: true);
        yield return null;
        Pass(road.Journey.Posts == 1 && road.Z == 37 && road.Hp == road.Journey.MaxHp && road.Energy == 100 &&
            !weather.CombatVisibility && weather.Weather == RoadWeatherPreset.RainNight &&
            ReferenceEquals(route.CharacterEnvironment, weather), "Retry returned to z=37 with full HP, stamina and the same real rain preset.");
        Pass(landings.Count == stepsBeforeRetry && Pool(false) == 0, "Retry emitted no teleport footfall and cleared active footfall renderers.");
        var checkpointShot = new CameraShot(At(1.82f, 34.02f, 1.73f), At(-.54f, 38.08f, 1.27f));
        for (int i = 0; i < 37; i++) { yield return null; Capture(checkpointShot); }
        Pass(landings.Count == stepsBeforeRetry && leftWrist.position.y > combatHand + .19f,
            $"Shelter rebuilt at the checkpoint without a stationary footfall. Environment footprint history {marksBeforeRetry} -> {weather.FootprintsCreated}.");

        route.Leave();
        yield return null;
        Pass(route.CharacterEnvironment == null && lens.clearFlags == CameraClearFlags.SolidColor &&
            !lens.GetComponent<RoadOpaqueEffects>().isActiveAndEnabled && !rain.gameObject.activeInHierarchy,
            "Leaving the road detached the weather provider and restored the external camera.");
        Call(driver, "BeginHighway");
        yield return Wait(23);
        Pass(ReferenceEquals(route.CharacterEnvironment, weather) && weather.Weather == RoadWeatherPreset.RainNight &&
            Visible(rain) && lens.GetComponent<RoadOpaqueEffects>().isActiveAndEnabled,
            "Re-entering the road restored the original rainy environment and animation bindings.");
        CheckLandings();
    }

    [UnityTest]
    public IEnumerator ActualGroundAt120HzWithSixtyHertzTravel()
    {
        weather.SelectQuality(RoadQuality.Balanced);
        weather.SelectWeather(RoadWeatherPreset.RainNight, true);
        yield return Wait(3);
        CheckWeather(RoadWeatherPreset.RainNight, raining: true);
        for (int lane = 0; lane < 3; lane++)
            yield return WalkLane(lane, film: false);
        CheckLandings();
    }

    IEnumerator WalkLane(int lane, bool film)
    {
        string[] sections = { "mud-lane", "rut-lane", "shoulder-lane" };
        float[] x = { .03f, 1.34f, 4.45f };
        phase = sections[lane];
        PoseScene(x[lane], 4.2f, x[lane], 34.8f);
        var before = landings.Count;
        var startMarks = weather.FootprintsCreated;
        var pastHero = driver.Hero.position;
        var pastFoe = route.Men[1].position;
        int moveHero = 0, stillHero = 0, moveFoe = 0, stillFoe = 0;
        float maxStepError = 0;
        int maxPieces = 0, maxRipples = 0;
        int strideRenders = rate / 60;
        int frames = rate == 120 ? 364 : 94;
        for (int i = 0; i < frames; i++)
        {
            if (rate == 30 || i % strideRenders == 1) road.Foes[0].Z -= .0335f * (60f / Mathf.Min(rate, 60));
            Drive(Vector3.forward * .5f);
            yield return null;
            CountTravel(driver.Hero.position, ref pastHero, ref moveHero, ref stillHero);
            CountTravel(route.Men[1].position, ref pastFoe, ref moveFoe, ref stillFoe);
            maxStepError = Mathf.Max(maxStepError, Mathf.Abs(Time.deltaTime - 1f / rate));
            maxPieces = Mathf.Max(maxPieces, Pool(false));
            maxRipples = Mathf.Max(maxRipples, Pool(true));
            // Film the actual road edge/vehicle rut with a close side camera on the hero.
            if (film && i is >= 10 and < 74)
            {
                var actor = driver.Hero.position;
                Capture(new CameraShot(actor + new Vector3(lane == 2 ? -1.9f : 1.95f, 1.27f, 2.44f),
                    actor + Vector3.up * .65f));
            }
            else
                FrameRow(null);
        }
        var events = landings.Skip(before).GroupBy(e => $"{e.actor}.{e.step.Ground.Surface}")
            .Select(g => $"{g.Key}={g.Count()}");
        Pass(!road.Active && landings.Count > before && weather.FootprintsCreated > startMarks && maxPieces > 0,
            $"{rate} Hz {phase}: {string.Join(", ",events)}, footprints +{weather.FootprintsCreated-startMarks}, active pieces {maxPieces}, ripples {maxRipples}.");
        if (lane == 1) Pass(maxRipples > 0, $"{rate} Hz native puddle contacts activated the character ripple renderer.");
        if (rate == 120)
            Pass(Mathf.Abs(moveHero - stillHero) <= 3 && Mathf.Abs(moveFoe - stillFoe) <= 3 && maxStepError < .0002f,
                FormattableString.Invariant($"120 Hz {phase}: hero move/hold {moveHero}/{stillHero}; raider {moveFoe}/{stillFoe}; max timestep deviation {maxStepError:F7}s."));
    }

    void CheckLandings()
    {
        Pass(realGroundMismatches == 0, "All footfalls matched the original scene provider at the sole, including the road plane and normal.");
        foreach (string actor in new[] { "WuSong", "Raider1" })
            foreach (var surface in new[] { RoadSurface.Mud, RoadSurface.Puddle, RoadSurface.Leaves })
                Pass(landings.Any(item => item.actor == actor && item.step.Ground.Surface == surface),
                    $"{rate} Hz {actor} generated a real {surface} footfall.");
        Pass(landings.GroupBy(item => (item.frame, item.actor, item.step.IsLeft)).All(group => group.Count() == 1),
            "No per-foot duplicate landing in a rendered frame.");
    }

    void CheckWeather(RoadWeatherPreset expected, bool raining)
    {
        var sample = weather.ReadWeather();
        Pass(ReferenceEquals(route.CharacterEnvironment, weather) && weather.Weather == expected &&
            Mathf.Abs(sample.Rain - (raining ? 1f : 0f)) < .0001f &&
            Mathf.Abs(sample.Wetness - (raining ? 1f : 0f)) < .0001f && Visible(rain) == raining,
            FormattableString.Invariant($"{expected}: actual rain {sample.Rain:F2}, wetness {sample.Wetness:F2}, wind {sample.Wind.magnitude:F3}, native rain renderer enabled={Visible(rain)}."));
    }

    void PoseScene(float x, float z, float foeX, float foeZ)
    {
        road.X = x; road.Z = z; road.FaceX = 0; road.FaceZ = 1;
        road.Foes[0].X = foeX; road.Foes[0].Z = foeZ;
        road.Foes[1].X = -4.4f; road.Foes[1].Z = z < 20f ? 26f : 45f;
        route.ResetActors(restoreJars: false);
        typeof(JingyanggangDriver).GetField("accumulator", Private).SetValue(driver, 0f);
    }

    Vector3[] GuardPosition() => new[] { driver.Hero.position, heroHand.position, driver.DaoModel.position,
        heroFoot.position, foeHand.position, route.Weapons[1].position };
    Quaternion[] GuardRotation() => new[] { heroHand.rotation, driver.DaoModel.rotation, heroHead.rotation,
        heroFoot.rotation, foeHand.rotation, route.Weapons[1].rotation };

    void Drive(Vector3 motion = default, bool guard = false, bool hit = false, bool retry = false)
    {
        attackField.SetValue(driver, hit);
        drive.Invoke(driver, new object[] { motion, false, false, retry, guard, 1f / rate });
    }

    void Watch(Transform transform, string actor)
    {
        transform.GetComponent<RoadCharacterAnimation>().Footfall += step =>
        {
            bool valid = weather.TryReadGround(step.Ground.Point, out var sceneGround) &&
                sceneGround.Surface == step.Ground.Surface &&
                Vector3.Distance(sceneGround.Point, step.Ground.Point) < .002f &&
                Vector3.Angle(sceneGround.Normal, step.Ground.Normal) < .1f &&
                Vector3.Angle(sceneGround.Normal, Vector3.up) < .1f;
            if (!valid) realGroundMismatches++;
            landings.Add((phase, Time.frameCount, actor, step));
        };
    }

    static bool Visible(Renderer renderer) => renderer.enabled && renderer.gameObject.activeInHierarchy;

    int Pool(bool ring)
    {
        var pool = route.transform.Find("Road footfalls");
        if (!pool) return 0;
        return pool.GetComponentsInChildren<MeshRenderer>(true).Count(renderer => Visible(renderer) &&
            (!ring || renderer.GetComponent<MeshFilter>().sharedMesh.name == "Puddle ripple"));
    }

    int ActiveWindMeshes(Transform actor) =>
        actor.GetComponentsInChildren<MeshRenderer>(true).Count(renderer => Visible(renderer) &&
            renderer.name.StartsWith("Wind-driven ", StringComparison.Ordinal));

    void FrameRow(string file)
    {
        var sample = weather.ReadWeather();
        timeline.WriteLine(FormattableString.Invariant(
            $"{Time.frameCount},{phase},{weather.Weather},{sample.Rain:F3},{sample.Wetness:F3},{sample.Wind.magnitude:F4},{Visible(rain)},{ActiveWindMeshes(driver.Hero)+ActiveWindMeshes(route.Men[1])},{weather.CombatVisibility},{road.Active},{road.Blocking},{road.Hp},{road.Journey.Posts},{road.Wave},{road.X:F4},{road.Z:F4},{road.Foes[0].X:F4},{road.Foes[0].Z:F4},{leftWrist.position.y:F4},{foeLeftWrist.position.y:F4},{landings.Count},{weather.FootprintsCreated},{Pool(false)},{Pool(true)},{Time.deltaTime:F7},{file}"));
    }

    void Capture(CameraShot shot)
    {
        lens.transform.SetPositionAndRotation(shot.Position, shot.Rotation);
        var oldTarget = lens.targetTexture;
        var oldActive = RenderTexture.active;
        var oldAspect = lens.aspect;
        try
        {
            lens.targetTexture = target;
            lens.aspect = Width / (float)Height;
            Canvas.ForceUpdateCanvases();
            lens.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            pixels.Apply(false);
            string file = $"{shotIndex++:D4}.jpg";
            File.WriteAllBytes(Path.Combine(output, "frames", file), pixels.EncodeToJPG(93));
            FrameRow(file);
            string record = Path.Combine(output, "camera-" + phase + ".txt");
            if (!File.Exists(record))
                File.WriteAllText(record, FormattableString.Invariant($"{shot.Position:F5}, {shot.Rotation:F6}, {lens.fieldOfView:F3}\n"));
        }
        finally
        {
            RenderTexture.active = oldActive;
            lens.aspect = oldAspect;
            lens.targetTexture = oldTarget;
        }
    }

    void Pass(bool ok, string message)
    {
        checks.Add((ok ? "PASS " : "FAIL ") + message);
        Assert.IsTrue(ok, message);
    }

    Vector3 At(float x, float z, float y) => route.World(x,z) + Vector3.up * y;
    static Transform Bone(Transform t, string bone) => t.GetComponentsInChildren<Transform>(true)
        .Last(joint => joint.name.EndsWith(":" + bone, StringComparison.Ordinal));
    static T Read<T>(object o, string field) => (T)o.GetType().GetField(field, Private).GetValue(o);
    static void Call(object o, string method) => o.GetType().GetMethod(method, Private).Invoke(o, null);
    static IEnumerator Wait(int frames) { for (int i = 0; i < frames; i++) yield return null; }

    static void CountTravel(Vector3 position, ref Vector3 previous, ref int moves, ref int holds)
    {
        if (Vector3.Distance(previous, position) > .001f) moves++;
        else holds++;
        previous = position;
    }
}
#endif

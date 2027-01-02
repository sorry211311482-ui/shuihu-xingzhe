#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Xingzhe.Arena;
using Xingzhe.Progression;
using Xingzhe.RoadEnvironment;
using Cue = Xingzhe.Progression.ShiHengSpeech.Cue;
using Object = UnityEngine.Object;

// Run against the editor-generated scene in the independent 2.3 project.
public sealed class SongfengPlayTests
{
    const int Fps = 24;
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    JingyanggangDriver driver;
    Highway Road => Read<Highway>(driver, "highway");
    RoadEnvironmentController Weather => driver.Route.GetComponent<RoadEnvironmentController>();
    StreamWriter inputTrace;
    int firstTraceFrame;

    void StartTrace(string name)
    {
        string folder = EvidenceDirectory(name);
        Directory.CreateDirectory(folder);
        inputTrace = File.CreateText(Path.Combine(folder, "inputs.txt"));
        firstTraceFrame = Time.frameCount;
    }

    [TearDown]
    public void CloseTrace()
    {
        inputTrace?.Dispose();
        inputTrace = null;
    }

    void Trace(string input) => inputTrace?.WriteLine($"{Time.frameCount - firstTraceFrame} {input}");
    static int Bit(bool value) => value ? 1 : 0;

    void SetReplayWeather(RoadWeatherPreset preset, bool immediate = false)
    {
        Trace($"weather {(int)preset} {Bit(immediate)}");
        Weather.SelectWeather(preset, immediate);
    }

    AudioSource Voice => Read<AudioSource>(driver.Route, "voice");
    Text Caption => Read<Text>(driver.Route, "speech");

    [UnitySetUp]
    public IEnumerator LoadHighway()
    {
        EditorSceneManager.LoadSceneInPlayMode(
            "Assets/SongfengWeatherDemo.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        yield return null;
        driver = Object.FindAnyObjectByType<JingyanggangDriver>();
        Assert.IsNotNull(driver);
        Assert.IsTrue(driver.TownPreview);
        Assert.IsTrue(Road.Journey.Departed);
        Assert.IsNotNull(Weather);
        // Drive the existing input handler deterministically without polling a live keyboard.
        driver.enabled = false;
    }

    [UnityTest]
    public IEnumerator SameCameraShowsThreeWeatherPresets()
    {
        var path = EvidenceDirectory("weather");
        Directory.CreateDirectory(path);
        var camera = driver.View.GetComponent<Camera>();
        var position = driver.Route.World(.95f, 29.4f) + Vector3.up * 2.55f;
        var rotation = Quaternion.LookRotation(new Vector3(-.19f, -.139f, 1));
        Road.X = -1.35f;
        Road.Z = 32.3f;
        Drive();
        driver.Route.ResetActors();
        Weather.SelectQuality(RoadQuality.Balanced);
        foreach (var preset in new[] { RoadWeatherPreset.Clear, RoadWeatherPreset.Dusk, RoadWeatherPreset.RainNight })
        {
            Weather.SelectWeather(preset, true);
            yield return null;
            yield return null;
            camera.transform.SetPositionAndRotation(position, rotation);
            SaveCamera(camera, Path.Combine(path, preset + ".png"), 1920, 1080);
        }

        File.WriteAllText(Path.Combine(path, "camera.txt"),
            FormattableString.Invariant($"Position {position:F4}; rotation {rotation.eulerAngles:F4}; FOV {camera.fieldOfView}; 1920x1080; Balanced"));
        Assert.AreEqual(0, Road.Journey.Posts);
    }

    [UnityTest]
    public IEnumerator WeatherKeysFootprintsCombatAndEnvironmentTeardown()
    {
        var oldFocus = InputSystem.settings.editorInputBehaviorInPlayMode;
        var oldBackground = InputSystem.settings.backgroundBehavior;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        keyboard.MakeCurrent();
        int oldCaptureRate = Time.captureFramerate;
        Time.captureFramerate = Fps;
        try
        {
            yield return Press(keyboard, Key.F2);
            Assert.AreEqual(RoadWeatherPreset.Dusk, Weather.Weather);
            yield return Press(keyboard, Key.F3);
            Assert.AreEqual(RoadWeatherPreset.RainNight, Weather.Weather);
            yield return Press(keyboard, Key.F4);
            Assert.AreEqual(RoadWeatherPreset.Cycle, Weather.Weather);
            float start = Weather.WorldTime;
            yield return null;
            yield return null;
            Assert.Greater(Weather.WorldTime, start);
            yield return Press(keyboard, Key.F5);
            Assert.AreEqual(RoadQuality.High, Weather.Quality);

            Weather.SelectWeather(RoadWeatherPreset.RainNight, true);
            for (int i = 0; i < 46; i++)
            {
                Drive(Vector3.forward);
                yield return null;
            }
            Assert.AreSame(Weather, driver.Route.CharacterEnvironment);
            Assert.Greater(Weather.ReadWeather().Wind.magnitude, .65f);
            Assert.AreEqual(1f, Weather.ReadWeather().Rain);
            Assert.IsTrue(Weather.TryReadGround(driver.Route.World(4.4f, 12), out var roadside));
            Assert.AreEqual(RoadSurface.Leaves, roadside.Surface);
            Assert.IsTrue(Enumerable.Range(10, 28).Any(z =>
                Weather.TryReadGround(driver.Route.World(1.34f, z), out var rut) && rut.Surface == RoadSurface.Puddle));
            Assert.Greater(Weather.FootprintsCreated, 2);
            var camera = driver.View.GetComponent<Camera>();
            Assert.AreEqual(CameraClearFlags.SolidColor, camera.clearFlags);
            Assert.IsTrue(driver.Route.GetComponent("GuandaoAtmosphereController"));
            Assert.IsTrue(camera.GetComponent<RoadOpaqueEffects>().enabled);

            var foe = Road.Foes[1];
            Road.X = 0;
            Road.Z = Highway.First;
            Road.Energy = 12;
            Assert.IsTrue(Road.Journey.Wear(2));
            foe.X = 0;
            foe.Z = Road.Z + 1.35f;
            foe.Tell = 1;
            Drive(guard: true);
            yield return null;
            Assert.IsTrue(Weather.CombatVisibility);
            Assert.AreEqual(6, Road.Energy);
            Assert.AreEqual("破招", Road.Feedback);
            Assert.AreEqual("破招", Read<Text>(driver.Route, "feedback").text);
            var gold = driver.Route.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "Ink.Break" && r.enabled);
            Assert.Greater(gold.transform.position.y, 1.55f);
            Assert.That(driver.Route.GetComponentsInChildren<Canvas>().Any(c => c.name == "官道"), Is.True);
            camera.transform.position = driver.Route.World(.7f, Highway.First - 4.35f) + Vector3.up * 2.65f;
            camera.transform.rotation = Quaternion.Euler(15f, -2f, 0);
            string path = EvidenceDirectory("weather");
            Directory.CreateDirectory(path);
            SaveCamera(camera, Path.Combine(path, "RainNightBreak.png"), 1920, 1080);

            driver.Route.Leave();
            Assert.AreEqual(CameraClearFlags.SolidColor, camera.clearFlags);
            Assert.IsFalse(camera.GetComponent<RoadOpaqueEffects>().enabled);
            Assert.AreEqual(.026f, RenderSettings.fogDensity);
            Assert.IsFalse(driver.Route.gameObject.activeInHierarchy);
            Assert.IsNull(driver.Route.CharacterEnvironment);
            Call(driver, "BeginHighway");
            yield return null;
            yield return null;
            Assert.IsTrue(camera.GetComponent<RoadOpaqueEffects>().enabled);
            Assert.AreEqual(RoadWeatherPreset.RainNight, Weather.Weather);
        }
        finally
        {
            Time.captureFramerate = oldCaptureRate;
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = oldFocus;
        }
    }

    static IEnumerator Press(Keyboard keyboard, Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
    }

    static void SaveCamera(Camera camera, string output, int width, int height)
    {
        var oldTarget = camera.targetTexture;
        var oldActive = RenderTexture.active;
        float oldAspect = camera.aspect;
        var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt;
            camera.aspect = width / (float)height;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = rt;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            float brightest = 0, darkest = 1;
            for (int y = height / 6; y < height * 5 / 6; y += height / 9)
                for (int x = width / 6; x < width * 5 / 6; x += width / 12)
                {
                    float luma = pixels.GetPixel(x, y).grayscale;
                    darkest = Mathf.Min(darkest, luma);
                    brightest = Mathf.Max(brightest, luma);
                }
            Assert.Greater(brightest - darkest, .13f, "The rendered street must have visible opaque geometry.");
            File.WriteAllBytes(output, pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = oldTarget;
            camera.aspect = oldAspect;
            RenderTexture.active = oldActive;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(pixels);
        }
    }

    [UnityTest]
    public IEnumerator PhaseReplacementAndTheLastAllyInterruptTheVoiceAndSubtitle()
    {
        using var recording = new Recording(EvidenceDirectory("interrupt"));
        var boss = PutBossWaveAtCheckpoint();
        Drive();
        yield return null;
        ExpectSpeech(Cue.Entrance, "打虎的？我这儿也有头虎！");
        recording.Frame(Road, Voice, Caption);

        float x = Road.X;
        Drive(Vector3.left);
        yield return null;
        Assert.Less(Road.X, x);
        recording.Frame(Road, Voice, Caption);
        Drive(attack: true);
        yield return null;
        Assert.Greater(Road.Swing, 0);
        recording.Frame(Road, Voice, Caption);
        for (int i = 0; i < 11; i++)
        {
            Drive();
            yield return null;
            ExpectSpeech(Cue.Entrance, "打虎的？我这儿也有头虎！");
            recording.Frame(Road, Voice, Caption);
        }

        var voiceSource = Voice;
        Assert.IsTrue(voiceSource.isPlaying);
        boss.Hp = boss.Max / 2;
        Drive();
        yield return null;
        ExpectSpeech(Cue.HalfHealth, "好身手！再接我一招！");
        Assert.AreSame(voiceSource, Voice);
        recording.Frame(Road, Voice, Caption);
        for (int i = 0; i < 9; i++)
        {
            Drive();
            yield return null;
            recording.Frame(Road, Voice, Caption);
        }

        boss.Hp = boss.Max / 5;
        Drive();
        yield return null;
        ExpectSpeech(Cue.CallAllies, "弟兄们，拦住他！");
        recording.Frame(Road, Voice, Caption);
        Road.Foes[1].Hp = 0;
        for (int i = 0; i < 11; i++)
        {
            Drive();
            yield return null;
            ExpectSpeech(Cue.CallAllies, "弟兄们，拦住他！");
            recording.Frame(Road, Voice, Caption);
        }

        Road.Foes[2].Hp = 0;
        Drive();
        yield return null;
        ExpectSilence();
        for (int i = 0; i < 12; i++)
        {
            recording.Frame(Road, Voice, Caption);
            Drive();
            yield return null;
            ExpectSilence();
        }
        Assert.Greater(recording.Peak, .03f);
        Debug.Log("SONGFENG phase replacement, live controls, last ally interrupt passed");
    }

    [UnityTest]
    public IEnumerator SoloCueAndCheckpointRetryAndRouteExit()
    {
        using (var recording = new Recording(EvidenceDirectory("solo"), driver.View.GetComponent<Camera>()))
        {
            var boss = PutBossWaveAtCheckpoint();
            Road.Foes[1].Hp = Road.Foes[2].Hp = 0;
            boss.Hp = boss.Max / 5 + 1;
            Drive();
            yield return null;
            ExpectSpeech(Cue.HalfHealth, "好身手！再接我一招！");
            boss.Hp--;
            for (int i = 0; i < 72; i++)
            {
                Drive(i < 9 ? Vector3.right : Vector3.zero,
                    guard: boss.Tell > 0 && boss.Tell <= 10);
                yield return null;
                if (i == 0) ExpectSpeech(Cue.StandAlone, "这条道……老子还守得住！");
                recording.Frame(Road, Voice, Caption, true);
            }
            Assert.AreEqual("", Caption.text);
            Assert.IsFalse(Voice.isPlaying);
            Assert.Greater(recording.Peak, .03f);
        }

        var attacker = PutBossWaveAtCheckpoint();
        Drive();
        yield return null;
        ExpectSpeech(Cue.Entrance, "打虎的？我这儿也有头虎！");
        DealLethalStrike(attacker);
        yield return null;
        Assert.AreEqual(0, Road.Hp);
        ExpectSilence();

        Drive(retry: true);
        yield return null;
        Assert.AreEqual(1, Road.Journey.Posts);
        Assert.AreEqual(37f, Road.Z);
        Assert.AreEqual(Road.Journey.MaxHp, Road.Hp);
        Assert.IsFalse(Road.Active);
        ExpectSilence();
        Assert.IsTrue(driver.Route.gameObject.activeInHierarchy);

        PutBossWaveAtCheckpoint();
        Drive();
        yield return null;
        ExpectSpeech(Cue.Entrance, "打虎的？我这儿也有头虎！");
        driver.Route.Leave();
        Assert.IsFalse(driver.Route.gameObject.activeInHierarchy);
        Assert.IsFalse(Voice.isPlaying);
        Assert.IsNull(Voice.clip);
        Assert.AreEqual("", Caption.text);

        Call(driver, "BeginHighway");
        attacker = PutBossWaveAtCheckpoint();
        Drive();
        yield return null;
        DealLethalStrike(attacker);
        yield return null;
        Drive(use: true);
        yield return null;
        Assert.AreEqual("Kit", Read<object>(driver, "road").ToString());
        Assert.IsFalse(driver.Route.gameObject.activeInHierarchy);
        ExpectSilence();
        Debug.Log("SONGFENG solo, death, checkpoint retry, active route teardown and E exit passed");
    }

    [UnityTest]
    public IEnumerator CallWithLivingAlliesFinishesWithoutRepeating()
    {
        using var recording = new Recording(EvidenceDirectory("call"), driver.View.GetComponent<Camera>());
        var boss = PutBossWaveAtCheckpoint();
        boss.Hp = boss.Max / 5;
        for (int i = 0; i < 64; i++)
        {
            Drive(i < 14 ? Vector3.left : Vector3.zero,
                guard: Road.Foes.Exists(f => f.Tell > 0 && f.Tell <= 10));
            yield return null;
            if (i == 0) ExpectSpeech(Cue.CallAllies, "弟兄们，拦住他！");
            recording.Frame(Road, Voice, Caption, true);
        }
        Assert.That(Road.Foes.Count(f => f.Kind != 2 && f.Hp > 0), Is.EqualTo(2));
        Assert.That(boss.Hp, Is.EqualTo(boss.Max / 5));
        ExpectSilence();
        Assert.Greater(recording.Peak, .03f);
        Debug.Log("SONGFENG complete call mixed with both allies alive");
    }

    [UnityTest]
    public IEnumerator FiveWavesFromWarrantThroughTwoRealDeathsAndRetries()
    {
        StartTrace("road");
        Trace("warrant");
        var journey = SongfengInputReplay.EnterFromWarrant(driver);
        var road = Road;
        Assert.IsTrue(journey.ClaimStaff());
        SetReplayWeather(RoadWeatherPreset.Clear, true);
        using var recording = new Recording(EvidenceDirectory("road"), driver.View.GetComponent<Camera>());
        yield return LoseAndRetry(0, 0, recording);
        var waves = new List<string>();
        var speeches = new HashSet<Cue>();
        Cue previousCue = Cue.None;
        bool equipped = false, cart = false, ledger = false, rope = false, retriedSecond = false;
        int bagFrames = 0, pause = 0, finishFrames = 0;
        for (int frame = 0; frame < 3600; frame++)
        {
            if (!retriedSecond && journey.Posts == 1 && !road.Active && bagFrames == 54 && ledger)
            {
                SetReplayWeather(RoadWeatherPreset.RainNight, true);
                yield return LoseAndRetry(1, 37, recording);
                retriedSecond = true;
                ledger = false;
                pause = 0;
            }
            Assert.Greater(road.Hp, 0, $"Frame {frame}, {road.Z}, {journey.Save()}");
            if (road.Active)
            {
                var wave = $"{journey.Posts}:{road.Wave}";
                if (waves.Count == 0 || waves[waves.Count - 1] != wave)
                {
                    waves.Add(wave);
                    if (wave == "0:1") SetReplayWeather(RoadWeatherPreset.Dusk);
                    Debug.Log($"SONGFENG wave {wave} at frame {frame} HP={road.Hp}");
                }
            }
            if (road.Speech.Current != previousCue)
            {
                previousCue = road.Speech.Current;
                if (previousCue != Cue.None)
                {
                    speeches.Add(previousCue);
                    Debug.Log($"SONGFENG cue {previousCue} frame {frame} boss HP={road.LiveBoss()?.Hp}");
                }
            }
            recording.Frame(road, Voice, Caption,
                road.Active || (journey.Posts == 2 && finishFrames < 20));

            if (journey.Finished)
            {
                if (++finishFrames > 42) break;
            }
            else if (!road.Active && journey.Saber && bagFrames < 54)
            {
                bagFrames++;
                Trace($"bag {Bit(bagFrames == 1 || bagFrames == 54)} {Bit(bagFrames == 16)} {Bit(bagFrames == 30)}");
                driver.Route.Inventory(bagFrames == 1 || bagFrames == 54, 2,
                    bagFrames == 16, bagFrames == 30);
                if (bagFrames == 54)
                {
                    Assert.AreEqual(1, journey.Rank(2));
                    Assert.IsTrue(journey.Staff);
                    Assert.IsFalse(driver.Route.BagOpen);
                }
            }
            else
            {
                bool use = false, more = false, attack = false, guard = false;
                var movement = Vector3.zero;
                if (road.Active && road.Locked == null)
                {
                    Trace("lock");
                    road.ToggleLock();
                }
                if (pause > 0) pause--;
                else if (road.Active)
                {
                    var foe = road.Locked ?? road.Nearest();
                    guard = road.Foes.Exists(f => f.Tell > 0 && f.Tell <= 10);
                    if (road.Distance(foe) > journey.Reach * .77f)
                        movement = new Vector3(foe.X - road.X, 0, foe.Z - road.Z).normalized;
                    var boss = road.LiveBoss();
                    bool aloneWithBoss = boss != null && road.Foes.Count(f => f.Hp > 0) == 1;
                    bool opening = !aloneWithBoss || boss.Recover >= 30 || boss.Stun > 20;
                    attack = (!guard && opening && road.Distance(foe) < journey.Reach &&
                        road.Swing <= 7 && !road.Foes.Exists(f => f.Tell > 0)) ||
                        (road.Counter > 0 && road.Swing == 0);
                    if (aloneWithBoss && road.Energy < 16)
                    {
                        attack = false;
                        guard = boss.Tell > 0 && boss.Tell <= 9 && road.Energy >= 6;
                        if (!guard && road.Distance(boss) < 3.2f)
                            movement = new Vector3(road.X - boss.X, 0, road.Z - boss.Z).normalized;
                    }
                }
                else if (!equipped)
                {
                    more = equipped = true;
                }
                else
                {
                    float z = !cart ? 11 : journey.Posts == 0 ? 19 : journey.Available(0) ? 26 :
                        !ledger ? 37 : journey.Posts == 1 ? 57 : journey.Available(1) ? 65 :
                        !rope ? 72 : 78;
                    float x = !cart ? 3.8f : z == 37 ? -4 : z == 72 ? 3 : 0;
                    var target = new Vector3(x - road.X, 0, z - road.Z);
                    if (target.magnitude > .23f) movement = target.normalized;
                    else
                    {
                        use = true;
                        pause = 18;
                        if (!cart) cart = true;
                        else if (z == 37) ledger = true;
                        else if (z == 72) rope = true;
                    }
                }

                Drive(movement, use: use, more: more, attack: attack, guard: guard);
            }
            yield return null;
        }

        Assert.IsTrue(retriedSecond);
        CollectionAssert.AreEqual(new[] { "0:0", "0:1", "1:0", "1:1", "1:2" }, waves);
        CollectionAssert.IsSubsetOf(new[] { Cue.Entrance, Cue.HalfHealth }, speeches);
        Assert.IsTrue(speeches.Contains(Cue.CallAllies) ^ speeches.Contains(Cue.StandAlone));
        Assert.IsTrue(journey.Finished, $"Route was not cleared. {journey.Save()}, z={road.Z}");
        Assert.IsTrue(journey.Saber);
        Assert.AreEqual(300, journey.Xp);
        Assert.IsFalse(journey.Available(1));
        Assert.IsTrue(YangguJourney.Load(journey.Save()).Finished);
        ExpectSilence();
        Assert.Greater(recording.Peak, .03f);
        Trace($"finish {journey.Save()} {road.Hp}");
        Debug.Log($"SONGFENG five waves and exit passed: {journey.Save()}, HP={road.Hp}");
    }

    IEnumerator LoseAndRetry(int posts, float restart, Recording recording)
    {
        var road = Road;
        for (int i = 0; i < 900 && road.Hp > 0; i++)
        {
            Drive(road.Active ? Vector3.zero : Vector3.forward);
            yield return null;
            recording.Frame(road, Voice, Caption, road.Active && road.Hp < 48, $"danger-{posts}");
        }

        Assert.AreEqual(0, road.Hp, "Standing in the wave should result in a natural defeat.");
        Assert.AreEqual(posts, road.Journey.Posts);
        Trace($"defeat {posts}");
        ExpectSilence();
        for (int frame = 0; frame < 34; frame++)
        {
            recording.Frame(road, Voice, Caption, true, $"defeat-{posts}");
            yield return null;
        }
        var retained = Weather.Weather;
        Drive(retry: true);
        yield return null;
        Assert.AreEqual(restart, road.Z);
        Assert.AreEqual(road.Journey.MaxHp, road.Hp);
        Assert.AreEqual(100, road.Energy);
        Assert.AreEqual(retained, Weather.Weather);
        Assert.AreEqual(0, road.Wave);
        Assert.IsFalse(Weather.CombatVisibility);
        Trace(FormattableString.Invariant($"retry {posts} {restart:R} {(int)retained}"));
        Debug.Log($"SONGFENG natural defeat and Enter retry, posts={posts}, z={road.Z}, weather={retained}");
        for (int frame = 0; frame < 30; frame++)
        {
            recording.Frame(road, Voice, Caption, true, $"retry-{posts}");
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator RecordBothNearestJarImpactsAndTheirOriginalSound()
    {
        StartTrace("jar-reel");
        var camera = driver.View.GetComponent<Camera>();
        using var recording = new Recording(EvidenceDirectory("jar-reel"), camera);
        for (int post = 0; post < 2; post++)
        {
            SetReplayWeather(post == 0 ? RoadWeatherPreset.Clear : RoadWeatherPreset.RainNight, true);
            Trace($"jar {post}");
            var jar = SongfengInputReplay.StageJarTrial(driver, post);
            int before = Road.Hp;
            bool broke = false;
            for (int frame = 0; frame < 72; frame++)
            {
                Drive(attack: frame == 8);
                yield return null;
                if (!broke && !jar.gameObject.activeSelf)
                {
                    Assert.AreEqual(before, Road.Hp);
                    CollectionAssert.AreEqual(new[] { jar }, driver.Route.KnockbackJars.Where(j => !j.gameObject.activeSelf));
                    Trace($"jarHit {before}");
                    broke = true;
                }
                var focus = Vector3.Lerp(driver.Hero.position, jar.position, .60f) + Vector3.up * .94f;
                var shot = focus + new Vector3(post == 0 ? -3.75f : 3.75f, 1.32f, post == 0 ? -3.7f : 3.7f);
                camera.transform.SetPositionAndRotation(shot, Quaternion.LookRotation(focus - shot));
                recording.Frame(Road, Voice, Caption, true, $"jar-{post}");
            }
            Assert.IsTrue(broke, $"No jar collision in post {post}");
        }
        Assert.Greater(recording.Peak, .03f);
    }

    Highway.Foe PutBossWaveAtCheckpoint()
    {
        var road = Road;
        if (road.Journey.Posts == 0) Assert.IsTrue(road.Journey.Secure(0));
        road.Retry();
        road.Foes.Clear();
        road.Z = Highway.Second + 1;
        road.Wave = 2;
        road.Active = true;
        var boss = new Highway.Foe(2, .9f, road.Z + 4.3f);
        road.Foes.Add(boss);
        road.Foes.Add(new Highway.Foe(0, 4.3f, road.Z + 5));
        road.Foes.Add(new Highway.Foe(1, -4.3f, road.Z + 5));
        driver.Route.ResetActors();
        return boss;
    }

    void DealLethalStrike(Highway.Foe foe)
    {
        Road.Hp = 1;
        foe.X = Road.X + .9f;
        foe.Z = Road.Z + .8f;
        foe.Tell = 1;
        Drive();
    }

    void ExpectSpeech(Cue cue, string line)
    {
        Assert.AreEqual(cue, Road.Speech.Current);
        Assert.IsNotNull(Voice.clip);
        Assert.AreEqual(cue.ToString(), Voice.clip.name);
        Assert.IsTrue(Voice.isPlaying, cue.ToString());
        Assert.AreEqual("石横   " + line, Caption.text);
        Assert.AreEqual(1, driver.Route.GetComponents<AudioSource>().Count(s => s.isPlaying && s.clip));
    }

    void ExpectSilence()
    {
        Assert.AreEqual(Cue.None, Road.Speech.Current);
        Assert.IsFalse(Voice.isPlaying);
        Assert.IsNull(Voice.clip);
        Assert.AreEqual("", Caption.text);
    }

    void Drive(Vector3 move = default, bool use = false, bool more = false, bool retry = false,
        bool attack = false, bool guard = false)
    {
        Trace(FormattableString.Invariant($"drive {move.x:R} {move.z:R} {Bit(use)} {Bit(more)} {Bit(retry)} {Bit(attack)} {Bit(guard)}"));
        SongfengInputReplay.Drive(driver, move, use, more, retry, attack, guard);
    }

    static T Read<T>(object target, string field) =>
        (T)target.GetType().GetField(field, Private).GetValue(target);
    static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, Private).SetValue(target, value);
    static void Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, Private).Invoke(target, args);

    static string EvidenceDirectory(string name)
    {
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-highwayEvidence");
        Assert.IsTrue(index >= 0 && index + 1 < args.Length, "Supply -highwayEvidence.");
        return Path.Combine(args[index + 1], name);
    }

    sealed class Recording : IDisposable
    {
        readonly string path;
        readonly Camera camera;
        readonly RenderTexture screen;
        readonly Texture2D pixels;
        readonly RenderTexture oldTarget;
        readonly float oldAspect;
        readonly int oldCaptureRate;
        readonly FileStream output;
        readonly StreamWriter timing;
        int frame, samplesWritten;
        public float Peak { get; private set; }

        public Recording(string path, Camera camera = null)
        {
            this.path = path;
            this.camera = camera;
            Directory.CreateDirectory(path);
            if (camera)
            {
                oldTarget = camera.targetTexture;
                oldAspect = camera.aspect;
                screen = new RenderTexture(1280, 720, 24);
                pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                camera.targetTexture = screen;
                camera.aspect = 16f / 9f;
            }
            oldCaptureRate = Time.captureFramerate;
            Time.captureFramerate = Fps;
            Assert.AreEqual(AudioSpeakerMode.Stereo, AudioSettings.GetConfiguration().speakerMode);
            Assert.IsTrue(AudioRenderer.Start(), "Start native Unity audio capture");
            File.WriteAllText(Path.Combine(path, "format.txt"),
                $"{Fps} {AudioSettings.outputSampleRate} 2");
            output = File.Create(Path.Combine(path, "mix.f32"));
            timing = File.CreateText(Path.Combine(path, "frames.tsv"));
            timing.WriteLine("frame\tsample\tcount\tpeak\tcue\tvoice\tsubtitle\tvideo\tpost\twave\tfinished\thp\tfoes\tactive\tmarker\tenergy\tx\tz\tfeedback");
        }

        public void Frame(Highway road, AudioSource source, Text caption, bool saveVideo = false, string marker = "")
        {
            int frames = AudioRenderer.GetSampleCountForCaptureFrame();
            float peak = 0f;
            if (frames > 0)
            {
                using var native = new NativeArray<float>(2 * frames, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                Assert.IsTrue(AudioRenderer.Render(native), "Record the actual game mix");
                var pcm = native.ToArray();
                foreach (float value in pcm) peak = Mathf.Max(peak, Mathf.Abs(value));
                var bytes = new byte[pcm.Length * sizeof(float)];
                Buffer.BlockCopy(pcm, 0, bytes, 0, bytes.Length);
                output.Write(bytes, 0, bytes.Length);
                Peak = Mathf.Max(Peak, peak);
            }
            timing.WriteLine(FormattableString.Invariant(
                $"{frame}\t{samplesWritten}\t{frames}\t{peak:F6}\t{road.Speech.Current}\t{(source.isPlaying ? source.clip?.name : "")}\t{caption.text}\t{(saveVideo ? 1 : 0)}\t{road.Journey.Posts}\t{road.Wave}\t{(road.Journey.Finished ? 1 : 0)}\t{road.Hp}\t{road.Foes.Count(foe => foe.Hp > 0)}\t{(road.Active ? 1 : 0)}\t{marker}\t{road.Energy}\t{road.X:F3}\t{road.Z:F3}\t{road.Feedback}"));
            samplesWritten += frames;
            if (saveVideo)
            {
                Canvas.ForceUpdateCanvases();
                camera.Render();
                var previous = RenderTexture.active;
                RenderTexture.active = screen;
                pixels.ReadPixels(new Rect(0, 0, screen.width, screen.height), 0, 0);
                pixels.Apply();
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(path, $"{frame:D05}.jpg"), pixels.EncodeToJPG(88));
            }
            frame++;
        }

        public void Dispose()
        {
            AudioRenderer.Stop();
            Time.captureFramerate = oldCaptureRate;
            output.Dispose();
            timing.Dispose();
            if (camera)
            {
                camera.targetTexture = oldTarget;
                camera.aspect = oldAspect;
                Object.Destroy(screen);
                Object.Destroy(pixels);
            }
            Debug.Log($"SONGFENG recorded {path} frames={frame} samples={samplesWritten} peak={Peak.ToString("F4", CultureInfo.InvariantCulture)}");
        }
    }
}
#endif

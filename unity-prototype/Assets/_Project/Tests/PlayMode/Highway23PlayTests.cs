#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Xingzhe.Arena;
using Xingzhe.Editor;
using Xingzhe.Progression;
using Cue = Xingzhe.Progression.ShiHengSpeech.Cue;
using Object = UnityEngine.Object;

[PrebuildSetup(typeof(HighwaySpeechTestScene))]
[PostBuildCleanup(typeof(HighwaySpeechTestScene))]
public sealed class Highway23PlayTests
{
    const int Fps = 24;
    const float Step = 1f / Fps;
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    JingyanggangDriver driver;
    Highway Road => Read<Highway>(driver, "highway");
    AudioSource Voice => Read<AudioSource>(driver.Route, "voice");
    Text Caption => Read<Text>(driver.Route, "speech");

    [UnitySetUp]
    public IEnumerator LoadHighway()
    {
        EditorSceneManager.LoadSceneInPlayMode(
            HighwaySpeechTestScene.Path, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        yield return null;
        driver = Object.FindFirstObjectByType<JingyanggangDriver>();
        Assert.IsNotNull(driver);
        Assert.IsTrue(driver.TownPreview);
        Assert.IsTrue(Road.Journey.Departed);
        // Drive the existing input handler deterministically without polling a live keyboard.
        driver.enabled = false;
    }

    [UnityTest]
    public IEnumerator PhaseReplacementAndTheLastAllyInterruptTheVoiceAndSubtitle()
    {
        using var recording = new MixProbe();
        var boss = PutBossWaveAtCheckpoint();
        Drive();
        yield return null;
        ExpectSpeech(Cue.Entrance, "打虎的？我这儿也有头虎！");
        recording.ReadPeak();

        float x = Road.X;
        Drive(Vector3.left);
        yield return null;
        Assert.Less(Road.X, x);
        recording.ReadPeak();
        Drive(attack: true);
        yield return null;
        Assert.Greater(Road.Swing, 0);
        recording.ReadPeak();
        for (int i = 0; i < 11; i++)
        {
            Drive();
            yield return null;
            ExpectSpeech(Cue.Entrance, "打虎的？我这儿也有头虎！");
            recording.ReadPeak();
        }

        var voiceSource = Voice;
        Assert.IsTrue(voiceSource.isPlaying);
        boss.Hp = boss.Max / 2;
        Drive();
        yield return null;
        ExpectSpeech(Cue.HalfHealth, "好身手！再接我一招！");
        Assert.AreSame(voiceSource, Voice);
        recording.ReadPeak();
        for (int i = 0; i < 9; i++)
        {
            Drive();
            yield return null;
            recording.ReadPeak();
        }

        boss.Hp = boss.Max / 5;
        Drive();
        yield return null;
        ExpectSpeech(Cue.CallAllies, "弟兄们，拦住他！");
        recording.ReadPeak();
        Road.Foes[1].Hp = 0;
        for (int i = 0; i < 11; i++)
        {
            Drive();
            yield return null;
            ExpectSpeech(Cue.CallAllies, "弟兄们，拦住他！");
            recording.ReadPeak();
        }

        Road.Foes[2].Hp = 0;
        Drive();
        yield return null;
        ExpectSilence();
        for (int i = 0; i < 12; i++)
        {
            float peak = recording.ReadPeak();
            if (i >= 2) Assert.Less(peak, .001f, "Mix after the final ally falls");
            Drive();
            yield return null;
            ExpectSilence();
        }
        Assert.Greater(recording.Peak, .03f);
        Debug.Log("HIGHWAY 2.3 phase replacement, live controls, last ally interrupt passed");
    }

    [UnityTest]
    public IEnumerator SoloCueAndCheckpointRetryAndRouteExit()
    {
        using (var recording = new MixProbe())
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
                recording.ReadPeak();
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
        Debug.Log("HIGHWAY 2.3 solo, death, checkpoint retry, active route teardown and E exit passed");
    }

    [UnityTest]
    public IEnumerator CallWithLivingAlliesFinishesWithoutRepeating()
    {
        using var recording = new MixProbe();
        var boss = PutBossWaveAtCheckpoint();
        boss.Hp = boss.Max / 5;
        for (int i = 0; i < 64; i++)
        {
            Drive(i < 14 ? Vector3.left : Vector3.zero,
                guard: Road.Foes.Exists(f => f.Tell > 0 && f.Tell <= 10));
            yield return null;
            if (i == 0) ExpectSpeech(Cue.CallAllies, "弟兄们，拦住他！");
            recording.ReadPeak();
        }
        Assert.That(Road.Foes.Count(f => f.Kind != 2 && f.Hp > 0), Is.EqualTo(2));
        Assert.That(boss.Hp, Is.EqualTo(boss.Max / 5));
        ExpectSilence();
        Assert.Greater(recording.Peak, .03f);
        Debug.Log("HIGHWAY 2.3 complete call mixed with both allies alive");
    }

    [UnityTest]
    public IEnumerator FiveWavesFromWarrantToRoadClear()
    {
        driver.Route.Leave();
        var journey = YangguJourney.Load("1|3643");
        Set(driver, "journey", journey);
        Call(driver, "EnterStreet");
        driver.Hero.position = new Vector3(100, 0, 12);
        Call(driver, "StreetFrame", Vector3.zero, true);
        Assert.AreEqual(Street.Warrant, journey.StreetStep);
        Call(driver, "StreetFrame", Vector3.zero, true);
        Assert.AreEqual("Highway", Read<object>(driver, "road").ToString());

        var road = Road;
        Assert.IsTrue(journey.ClaimStaff());
        using var recording = new MixProbe();
        var waves = new List<string>();
        var speeches = new HashSet<Cue>();
        Cue previousCue = Cue.None;
        bool equipped = false, cart = false, ledger = false, rope = false;
        int bagFrames = 0, pause = 0, finishFrames = 0;
        for (int frame = 0; frame < 3600; frame++)
        {
            Assert.Greater(road.Hp, 0, $"Frame {frame}, {road.Z}, {journey.Save()}");
            if (road.Active)
            {
                var wave = $"{journey.Posts}:{road.Wave}";
                if (waves.Count == 0 || waves[waves.Count - 1] != wave)
                {
                    waves.Add(wave);
                    Debug.Log($"HIGHWAY 2.3 wave {wave} at frame {frame} HP={road.Hp}");
                }
            }
            if (road.Speech.Current != previousCue)
            {
                previousCue = road.Speech.Current;
                if (previousCue != Cue.None)
                {
                    speeches.Add(previousCue);
                    Debug.Log($"HIGHWAY 2.3 cue {previousCue} frame {frame} boss HP={road.LiveBoss()?.Hp}");
                }
            }
            recording.ReadPeak();

            if (journey.Finished)
            {
                if (++finishFrames > 42) break;
            }
            else if (!road.Active && journey.Saber && bagFrames < 54)
            {
                bagFrames++;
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
                if (road.Active && road.Locked == null) road.ToggleLock();
                if (pause > 0) pause--;
                else if (road.Active)
                {
                    var foe = road.Locked ?? road.Nearest();
                    guard = road.Foes.Exists(f => f.Tell > 0 && f.Tell <= 10);
                    if (road.Distance(foe) > journey.Reach * .77f)
                        movement = new Vector3(foe.X - road.X, 0, foe.Z - road.Z).normalized;
                    attack = (!guard && road.Distance(foe) < journey.Reach &&
                        road.Swing <= 7 && !road.Foes.Exists(f => f.Tell > 0)) ||
                        (road.Counter > 0 && road.Swing == 0);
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
        Debug.Log($"HIGHWAY 2.3 five waves and exit passed: {journey.Save()}, HP={road.Hp}");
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
        Set(driver, "attack", attack);
        Call(driver, "DriveHighway", move, use, more, retry, guard, Step);
    }

    static T Read<T>(object target, string field) =>
        (T)target.GetType().GetField(field, Private).GetValue(target);
    static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, Private).SetValue(target, value);
    static void Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, Private).Invoke(target, args);

    sealed class MixProbe : IDisposable
    {
        readonly int previousCaptureRate;
        public float Peak { get; private set; }

        public MixProbe()
        {
            Assert.AreEqual(AudioSpeakerMode.Stereo, AudioSettings.GetConfiguration().speakerMode);
            previousCaptureRate = Time.captureFramerate;
            Time.captureFramerate = Fps;
            if (!AudioRenderer.Start())
            {
                Time.captureFramerate = previousCaptureRate;
                Assert.Fail("Could not sample Unity's game mix.");
            }
        }

        public float ReadPeak()
        {
            int frames = AudioRenderer.GetSampleCountForCaptureFrame();
            if (frames == 0) return 0f;
            using var samples = new NativeArray<float>(2 * frames, Allocator.Temp,
                NativeArrayOptions.UninitializedMemory);
            Assert.IsTrue(AudioRenderer.Render(samples), "Render the native game mix.");
            float peak = 0f;
            foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
            Peak = Mathf.Max(Peak, peak);
            return peak;
        }

        public void Dispose()
        {
            AudioRenderer.Stop();
            Time.captureFramerate = previousCaptureRate;
        }
    }
}

public sealed class HighwaySpeechTestScene : IPrebuildSetup, IPostBuildCleanup
{
    const string SessionKey = "Xingzhe.Tests.HighwaySpeech.ScenePath";

    internal static string Path => SessionState.GetString(SessionKey, "");

    public void Setup()
    {
        var previousScene = SceneManager.GetActiveScene();
        var shadows = QualitySettings.shadows;
        float shadowDistance = QualitySettings.shadowDistance;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        string path = AssetDatabase.GenerateUniqueAssetPath("Assets/HighwaySpeechTest.generated.unity");

        try
        {
            if (SceneManager.GetActiveScene() != scene) SceneManager.SetActiveScene(scene);
            Assert.IsTrue(scene.IsValid() && scene.isLoaded && SceneManager.GetActiveScene() == scene,
                $"Activate the test scene (valid={scene.IsValid()}, loaded={scene.isLoaded}, active={SceneManager.GetActiveScene().path}).");
            // Assemble the real preview in an additive scene so the editor's open scenes stay open.
            var assemble = typeof(JingyanggangSceneBuilder).GetMethod("Assemble",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(assemble, "The highway preview builder is missing.");
            assemble.Invoke(new JingyanggangSceneBuilder(), null);

            var driver = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<JingyanggangDriver>(true)).Single();
            driver.TownPreview = true;
            driver.gameObject.AddComponent<HighwayPreview>();
            Assert.IsTrue(EditorSceneManager.SaveScene(scene, path), "Save the temporary test scene.");
            SessionState.SetString(SessionKey, path);
        }
        finally
        {
            if (previousScene.isLoaded) SceneManager.SetActiveScene(previousScene);
            EditorSceneManager.CloseScene(scene, true);
            QualitySettings.shadows = shadows;
            QualitySettings.shadowDistance = shadowDistance;
        }
    }

    public void Cleanup()
    {
        string path = Path;
        if (!string.IsNullOrEmpty(path))
            AssetDatabase.DeleteAsset(path);
        SessionState.EraseString(SessionKey);
    }
}
#endif

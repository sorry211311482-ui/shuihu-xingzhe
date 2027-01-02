#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Xingzhe.Arena;
using Xingzhe.Editor;
using Xingzhe.Progression;
using Object = UnityEngine.Object;

[PrebuildSetup(typeof(ShiHengPosturePlayTests.PreviewScenes))]
[PostBuildCleanup(typeof(ShiHengPosturePlayTests.PreviewScenes))]
public sealed class ShiHengPosturePlayTests
{
    const string Folder = "Assets/__ShiHengPosturePlay";
    const string DuelScene = Folder + "/Duel.unity";
    const string RoadScene = Folder + "/Road.unity";
    static readonly FieldInfo HighwayField = typeof(JingyanggangDriver)
        .GetField("highway", BindingFlags.Instance | BindingFlags.NonPublic);
    JingyanggangDriver driver;
    Gamepad pad;
    int originalCaptureRate;
    Highway Road => (Highway)HighwayField.GetValue(driver);

    [UnitySetUp]
    public IEnumerator Setup()
    {
        originalCaptureRate = Time.captureFramerate;
        Time.captureFramerate = 60;
        pad = InputSystem.AddDevice<Gamepad>();
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator Teardown()
    {
        if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
        Time.captureFramerate = originalCaptureRate;
        yield return null;
    }

    [UnityTest]
    public IEnumerator LiveDuelShowsTheBreakWindowAndRestartsWithFreshPosture()
    {
        yield return Open(DuelScene);
        var road = Road;
        var boss = road.LiveBoss();
        Assert.That(boss, Is.Not.Null);
        Assert.That(road.Journey.Staff, Is.True);
        Assert.That(road.Foes.Count(f => f.Hp > 0), Is.EqualTo(1));
        Assert.That(PostureFill(), Is.EqualTo(1f));
        var hpBand = Hud<RectTransform>("石横血量填充");
        var postureBand = Hud<RectTransform>("石横架势条");
        Assert.That(postureBand.anchoredPosition.y, Is.LessThan(hpBand.anchoredPosition.y));

        yield return Parry(boss);
        Assert.That(boss.Posture, Is.EqualTo(64f));
        Assert.That(PostureFill(), Is.EqualTo(.64f).Within(.001f));
        yield return Parry(boss);
        Assert.That(boss.Posture, Is.EqualTo(28f));

        yield return WaitFor(() => CanParry(boss), "third telegraph");
        Assert.That(PostureFill(), Is.EqualTo(.28f).Within(.001f));
        Assert.That(BossCaptions(), Does.Contain("格挡！"));
        Capture("01-before-break.png");
        Debug.Log($"SHI HENG before break: hp={boss.Hp} posture={boss.Posture} tell={boss.Tell}");

        yield return Parry(boss);
        Assert.That(boss.Tell, Is.Zero);
        Assert.That(boss.PostureBroken, Is.True);
        Assert.That(PostureFill(), Is.Zero);
        Assert.That(BossCaptions(), Does.Contain("破防 · 追击"));
        Assert.That(road.Feedback, Is.EqualTo("破招 · 趁势反击"));
        Capture("02-posture-broken.png");
        Debug.Log($"SHI HENG break: hp={boss.Hp} posture={boss.Posture} stun={boss.Stun}");

        int hp = boss.Hp;
        int stun = boss.Stun;
        yield return Tap(GamepadButton.West);
        yield return WaitFor(() => boss.Hp < hp, "real counter hit");
        Assert.That(boss.Hp, Is.EqualTo(hp - road.Journey.Damage - 34));
        Assert.That(boss.Stun, Is.LessThan(stun));
        Assert.That(boss.PostureBroken, Is.True);
        yield return WaitFor(() => !boss.PostureBroken, "end of pursuit window");
        yield return null;
        Assert.That(BossCaptions(), Does.Not.Contain("破防 · 追击"));
        Assert.That(PostureFill(), Is.Zero);

        road.Hp = 1;
        yield return WaitFor(() => road.Hp == 0, "unguarded boss strike kills the one-HP fixture");
        yield return null;
        Assert.That(road.LiveBoss(), Is.Null);
        Assert.That(GameObject.Find("石横架势填充"), Is.Null);
        yield return Tap(GamepadButton.Start);
        yield return WaitFor(() => road.LiveBoss() != null, "restart from the duel entry");
        Assert.That(road.LiveBoss(), Is.Not.SameAs(boss));
        Assert.That(road.LiveBoss().Hp, Is.EqualTo(520));
        Assert.That(road.LiveBoss().Posture, Is.EqualTo(100f));
        Assert.That(road.LiveBoss().PostureBroken, Is.False);
        Assert.That(road.Hp, Is.EqualTo(road.Journey.MaxHp));
        Assert.That(road.CounterFrames(), Is.Zero);
        Assert.That(PostureFill(), Is.EqualTo(1f));
        Debug.Log($"SHI HENG death and Start retry: wave={road.Wave} hp={road.Hp} posture={road.LiveBoss().Posture}");
    }

    [UnityTest]
    public IEnumerator LiveControlsCanWhiffAndDisengageLongEnoughForGradualRecovery()
    {
        yield return Open(DuelScene);
        var road = Road;
        var boss = road.LiveBoss();
        int whiffs = road.Contacts;
        int landed = 0;
        road.Contact += (kind, x, z, dx, dz) =>
        {
            if (kind == Highway.Impact.Hit || kind == Highway.Impact.Heavy) landed++;
        };
        for (int frame = 0; frame < 83; frame++)
        {
            InputFrame(Vector2.down, attack: frame == 39);
            yield return null;
        }
        Assert.That(road.Contacts, Is.EqualTo(whiffs + 1));
        Assert.That(landed, Is.Zero);
        Assert.That(boss.Hp, Is.EqualTo(520));
        Assert.That(PostureFill(), Is.EqualTo(1f));

        // Reload the same playable scene so the recovery timing starts mid-yard.
        yield return Open(DuelScene);
        road = Road;
        boss = road.LiveBoss();
        yield return Parry(boss);
        Assert.That(boss.Posture, Is.EqualTo(64f));
        yield return null;
        int outOfRange = 0, longestRetreat = 0;
        for (int frame = 0; frame < 200 && boss.Posture <= 64f; frame++)
        {
            var move = road.Z > 49.4f ? Vector2.down : Vector2.right;
            InputFrame(move, dodge: frame == 0);
            yield return null;
            outOfRange = road.Distance(boss) > 4 ? outOfRange + 1 : 0;
            longestRetreat = Math.Max(longestRetreat, outOfRange);
            if (frame == 99) Assert.That(boss.Posture, Is.EqualTo(64f));
        }
        Assert.That(boss.Posture, Is.GreaterThan(64f).And.LessThan(100f),
            $"No gradual recovery at distance {road.Distance(boss):F2}. Longest retreat was {longestRetreat} frames.");
        float recovered = boss.Posture;
        yield return null;
        Assert.That(PostureFill(), Is.EqualTo(recovered / 100).Within(.001f));
        Debug.Log($"SHI HENG whiff and retreat: before=64, after={boss.Posture:F2}, distance={road.Distance(boss):F2}");
    }

    [UnityTest]
    public IEnumerator FullPreviewClearsAllFiveWavesUnderRealInputs()
    {
        yield return Open(RoadScene);
        var road = Road;
        yield return Tap(GamepadButton.North);
        yield return Tap(GamepadButton.North);
        Assert.That(road.Journey.Staff, Is.True);
        var waves = new List<string>();
        bool attackHeld = false, sawRage = false;
        int parries = 0, breaks = 0;
        bool wasBroken = false;
        road.Contact += (kind, x, z, dx, dz) =>
        {
            if (kind == Highway.Impact.Parry) parries++;
        };

        for (int frame = 0; frame < 6400 && !road.Journey.Finished; frame++)
        {
            Assert.That(road.Hp, Is.Positive, $"Died in {road.Journey.Posts}:{road.Wave} at frame {frame}.");
            Vector2 move = Vector2.zero;
            bool guard = false, wantsAttack = false, use = false;
            var boss = road.LiveBoss();
            if (road.Active)
            {
                string wave = $"{road.Journey.Posts}:{road.Wave}";
                if (waves.Count == 0 || waves[waves.Count - 1] != wave)
                {
                    waves.Add(wave);
                    Debug.Log($"SHI HENG full route wave={wave} frame={frame} hp={road.Hp}");
                }
                var foe = road.Nearest();
                float distance = road.Distance(foe);
                if (distance > road.Journey.Reach * .77f)
                    move = new Vector2(foe.X - road.X, foe.Z - road.Z).normalized;
                bool windingUp = road.Foes.Exists(f => f.Hp > 0 && f.Tell > 0);
                if (boss == null)
                {
                    guard = road.Foes.Exists(f => f.Hp > 0 && CanParry(f));
                    wantsAttack = road.CounterFrames() > 0 ||
                        !windingUp && distance < road.Journey.Reach && road.Swing <= 7;
                }
                else
                {
                    // Let the group commit before attacking. Staff recovery can outlast a furious windup.
                    guard = road.Swing == 0 && road.Foes.Exists(f => f.Hp > 0 && CanParry(f));
                    wantsAttack = !windingUp && road.CounterFrames() > 0 && distance <= road.Journey.Reach + .65f;
                }
            }
            else
            {
                use = road.Journey.Posts == Highway.Count && road.Z >= Highway.Exit - 1.7f;
                if (!use) move = Vector2.up;
            }

            if (boss != null && boss.Furious && !sawRage && BossCaptions().Any(s => s.Contains("狂怒")))
            {
                Assert.That(boss.Hp, Is.LessThanOrEqualTo(260));
                Assert.That(boss.Windup, Is.EqualTo(34));
                sawRage = true;
                Debug.Log($"SHI HENG rage: hp={boss.Hp}, windup={boss.Windup}");
            }
            bool broken = boss?.PostureBroken == true;
            if (broken && !wasBroken)
            {
                breaks++;
                Debug.Log($"SHI HENG full route break: frame={frame} bossHp={boss.Hp} heroHp={road.Hp}");
            }
            wasBroken = broken;
            attackHeld = wantsAttack && !attackHeld;
            InputFrame(move, attackHeld, guard, use);
            yield return null;
        }

        CollectionAssert.AreEqual(new[] { "0:0", "0:1", "1:0", "1:1", "1:2" }, waves);
        Assert.That(sawRage, Is.True);
        Assert.That(parries, Is.Positive);
        Assert.That(breaks, Is.Positive);
        Assert.That(road.Journey.Finished, Is.True);
        Assert.That(road.Journey.Xp, Is.EqualTo(300));
        Assert.That(YangguJourney.Load(road.Journey.Save()).Finished, Is.True);
        Debug.Log($"SHI HENG route finish: parries={parries} breaks={breaks} hp={road.Hp} save={road.Journey.Save()}");
    }

    IEnumerator Open(string path)
    {
        InputFrame(Vector2.zero);
        EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        yield return null;
        driver = Object.FindFirstObjectByType<JingyanggangDriver>();
        Assert.That(driver, Is.Not.Null);
        Assert.That(driver.TownPreview, Is.True);
        Assert.That(Road.Journey.Departed, Is.True);
    }

    static bool CanParry(Highway.Foe foe) => foe.Tell > 0 && foe.Tell <= 8;

    IEnumerator Parry(Highway.Foe boss)
    {
        yield return WaitFor(() => CanParry(boss), "parryable windup");
        int hp = Road.Hp;
        for (int frame = 0; frame < 16 && boss.Tell > 0; frame++)
        {
            InputFrame(Vector2.zero, guard: true);
            yield return null;
        }
        Assert.That(boss.Tell, Is.Zero);
        Assert.That(Road.Hp, Is.EqualTo(hp));
        Assert.That(Road.Counter, Is.Positive);
        InputFrame(Vector2.zero);
        yield return null;
    }

    IEnumerator Tap(GamepadButton button)
    {
        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
        yield return null;
        InputFrame(Vector2.zero);
        yield return null;
    }

    void InputFrame(Vector2 move, bool attack = false, bool guard = false, bool use = false, bool dodge = false)
    {
        var state = new GamepadState { leftStick = move };
        if (attack) state = state.WithButton(GamepadButton.West);
        if (guard) state = state.WithButton(GamepadButton.LeftShoulder);
        if (use) state = state.WithButton(GamepadButton.South);
        if (dodge) state = state.WithButton(GamepadButton.East);
        InputSystem.QueueStateEvent(pad, state);
    }

    IEnumerator WaitFor(Func<bool> ready, string step)
    {
        for (int frames = 0; frames < 420 && !ready(); frames++) yield return null;
        Assert.That(ready(), Is.True,
            $"Timed out waiting for {step}. HP={Road.Hp} energy={Road.Energy} Z={Road.Z:F2}.");
    }

    static T Hud<T>(string name) where T : Component
    {
        var node = GameObject.Find(name);
        Assert.That(node, Is.Not.Null, name);
        return node.GetComponent<T>();
    }

    static float PostureFill() => Hud<RectTransform>("石横架势填充").localScale.x;
    static string[] BossCaptions() => Hud<RectTransform>("头目")
        .GetComponentsInChildren<Text>().Select(text => text.text).ToArray();

    void Capture(string filename)
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-shiHengEvidence");
        if (index < 0) return;
        string path = args[index + 1];
        Directory.CreateDirectory(path);
        var camera = driver.View.GetComponent<Camera>();
        Assert.That(Mathf.Abs(camera.transform.position.x - driver.Hero.position.x), Is.LessThan(8f),
            "The evidence camera should be in the active highway arena.");
        var bossPosition = camera.WorldToViewportPoint(driver.Route.Men[0].position + Vector3.up);
        Assert.That(bossPosition.z, Is.Positive);
        Assert.That(bossPosition.x, Is.InRange(0f, 1f));
        Assert.That(bossPosition.y, Is.InRange(0f, 1f));
        var oldTarget = camera.targetTexture;
        var oldAspect = camera.aspect;
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.aspect = 16f / 9;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(path, filename), image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = oldTarget;
            camera.aspect = oldAspect;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(image);
        }
    }

    public sealed class PreviewScenes : IPrebuildSetup, IPostBuildCleanup
    {
        public void Setup()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets", Path.GetFileName(Folder));
            Save(DuelScene, true);
            Save(RoadScene, false);
        }

        static void Save(string asset, bool duel)
        {
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                JingyanggangSceneBuilder.PopulateHighwayPreview(duel);
                Assert.That(EditorSceneManager.SaveScene(scene, asset), Is.True, asset);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        public void Cleanup()
        {
            AssetDatabase.DeleteAsset(DuelScene);
            AssetDatabase.DeleteAsset(RoadScene);
            if (Directory.Exists(Folder) && !Directory.EnumerateFileSystemEntries(Folder).Any())
                AssetDatabase.DeleteAsset(Folder);
        }
    }
}
#endif

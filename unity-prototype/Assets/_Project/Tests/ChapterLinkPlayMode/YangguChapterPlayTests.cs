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
using Object = UnityEngine.Object;

public sealed class YangguChapterPlayTests
{
    const string RoadScene = "Assets/_Project/Scenes/YangguChapterLink.unity";
    const string FinishedLegacy = "2|28923|2|3|1|18";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static Type PreviewType => Type.GetType("Xingzhe.ZishiCase.CasePreview, Xingzhe.ZishiCase");
    JingyanggangDriver driver;
    string folder;
    string MainFile => Path.Combine(folder, "mainline-v1.json");
    string CaseFile => Path.Combine(folder, "zishi-case-v1.json");
    Highway HighwayRun => Read<Highway>(driver, "highway");
    YangguJourney Journey => Read<YangguJourney>(driver, "journey");

    [SetUp]
    public void CreateFixture()
    {
        folder = Path.Combine(Path.GetTempPath(), "xingzhe-play-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
    }

    [UnityTearDown]
    public IEnumerator CloseFixture()
    {
        if (driver)
        {
            var current = SceneManager.GetActiveScene();
            var roadScene = driver.gameObject.scene;
            var empty = SceneManager.CreateScene("章间测试清理 " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            if (roadScene != current) yield return SceneManager.UnloadSceneAsync(roadScene);
            yield return SceneManager.UnloadSceneAsync(current);
        }
        Directory.Delete(folder, true);
    }

    [UnityTest]
    public IEnumerator AllFiveLiveWavesExitAndPracticeLeavesTheOfficialSaveAlone()
    {
        yield return PlayRoad("2|28923|0|0|0");
        var run = HighwayRun;
        var waves = new List<string>();
        for (int frame = 0; frame < 7000 && !Journey.Finished; frame++)
        {
            Assert.That(run.Hp, Is.Positive, $"Frame {frame} at {run.X:F2},{run.Z:F2}");
            if (run.Active)
            {
                string wave = $"{Journey.Posts}:{run.Wave}";
                if (waves.LastOrDefault() != wave) waves.Add(wave);
                if (run.Locked == null) run.ToggleLock();
                var foe = run.Locked ?? run.Nearest();
                bool guard = run.Foes.Exists(f => f.Tell > 0 && f.Tell <= 10);
                bool attack = (!guard && run.Distance(foe) < Journey.Reach && run.Swing <= 7 &&
                    !run.Foes.Exists(f => f.Tell > 0)) || (run.Counter > 0 && run.Swing == 0);
                var movement = run.Distance(foe) > Journey.Reach * .77f
                    ? new Vector3(foe.X - run.X, 0, foe.Z - run.Z).normalized : Vector3.zero;
                Drive(movement, attack: attack, guard: guard);
            }
            else
            {
                float goal = Journey.Posts == 0 ? Highway.First + 1 : Journey.Posts == 1 ? Highway.Second + 1 : Highway.Exit;
                var movement = new Vector3(-run.X, 0, goal - run.Z);
                if (movement.magnitude > .2f) Drive(movement.normalized);
                else Drive(use: true);
            }
            if (frame % 12 == 0) yield return null;
        }
        CollectionAssert.AreEqual(new[] { "0:0", "0:1", "1:0", "1:1", "1:2" }, waves);
        Assert.That(Journey.Finished, $"Failed to leave the GD06 exit at {run.Z:F2}");
        Assert.That(Journey.Xp, Is.EqualTo(300));
        Assert.That(run.Contacts, Is.Positive, "The waves were fought with the existing attack loop");
        var official = File.ReadAllText(MainFile);
        Drive(retry: true);
        Assert.That(Journey.Posts, Is.Zero);
        Assert.That(Journey.Finished, Is.False);
        Assert.That(Journey.Xp, Is.EqualTo(300));
        for (int i = 0; i < 300 && !HighwayRun.Active; i++) Drive(Vector3.forward);
        Assert.That(HighwayRun.Active);
        Assert.That(File.ReadAllText(MainFile), Is.EqualTo(official));

        yield return PlayRoad();
        Assert.That(Journey.Finished, "Closing during rehearsal leaves the official GD06 checkpoint intact");
        Assert.That(File.ReadAllText(MainFile), Is.EqualTo(official));
        Drive(use: true);
        yield return null;
        if (PreviewType == null)
        {
            Assert.That(Read<object>(driver, "road").ToString(), Is.EqualTo("ChapterLink"));
            StringAssert.Contains("待真实接入", Read<string>(driver, "caseNotice"));
            Assert.That(File.Exists(CaseFile), Is.False);
            yield return PlayRoad();
            Assert.That(Journey.Finished);
            StringAssert.Contains("待真实接入", Read<string>(driver, "caseNotice"));
        }
        else Assert.That(CaseTravel(), Is.EqualTo("TokyoDesk"));
        Debug.Log("Chapter Link · five fought waves, GD06, replay isolation, continue");
    }

    [UnityTest]
    public IEnumerator PreviewCannotWriteAndMigratedRehearsalKeepsTheOfficialEquipment()
    {
        yield return PlayRoad(FinishedLegacy);
        var official = File.ReadAllText(MainFile);
        Assert.That(Journey.Delivered && Journey.Braced && Journey.Staff && Journey.Saber);
        Assert.That(Journey.Rank(2), Is.EqualTo(2));
        Drive(retry: true);
        Assert.That(Journey.Delivered && Journey.Braced && Journey.Staff && Journey.Saber);
        Assert.That(Journey.Rank(2), Is.EqualTo(2));
        Assert.That(Journey.Wear(1));
        HighwayRun.Hp = 0; // Simulate death to exercise the normal practice-exit handler.
        Drive(use: true);
        Assert.That(Journey.Save(), Is.EqualTo(FinishedLegacy));
        driver.TownPreview = true;
        driver.PreviewHighway();
        HighwayRun.Hp = 0;
        Drive(use: true);
        Assert.That(File.ReadAllText(MainFile), Is.EqualTo(official));
        Assert.That(File.Exists(CaseFile), Is.False);
    }

    [UnityTest]
    public IEnumerator RealCaseReturnsResumesEvidenceAndRecordsTheLeadOnce()
    {
        if (PreviewType == null) Assert.Ignore("The real ZishiCase snapshot is not installed in this run");
        yield return PlayRoad(FinishedLegacy);
        Assert.That(Journey.Finished && Journey.Delivered);
        Drive(use: true);
        yield return null;
        Assert.That(CaseTravel(), Is.EqualTo("TokyoDesk"));
        var carry = Object.FindFirstObjectByType<YangguChapterLink>().CopyJourney();
        Assert.That(carry.Save(), Is.EqualTo(FinishedLegacy));
        Assert.That(carry.Xp, Is.EqualTo(300));
        Assert.That(ReadProperty<bool>(CaseSession(), "CakeDelivered"));
        Assert.That(ReadProperty<int>(Preview(), "ReusedStreetParts"), Is.GreaterThan(0));
        Assert.That(ReadProperty<bool>(Preview(), "HasChineseFont"));
        var official = File.ReadAllText(MainFile);

        WalkTo(0, 2.8f); Use();
        Assert.That(CaseTravel(), Is.EqualTo("TokyoExit"));
        yield return PlayRoad();
        Assert.That(CaseTravel(), Is.EqualTo("TokyoExit"));
        WalkTo(4.2f, .8f); Use();
        Assert.That(CaseTravel(), Is.EqualTo("Yanggu"));
        yield return PlayRoad();
        Assert.That(CaseTravel(), Is.EqualTo("Yanggu"));
        Assert.That(ReadProperty<int>(CaseSession(), "EvidenceCount"), Is.Zero);

        WalkTo(0, 9.2f); WalkTo(3.8f, 9.2f);
        Assert.That(HasEvidence("evidence.shoe_yun_location"), Is.False, "The optional line opens only after the death report");
        WalkTo(0, 9.2f); WalkTo(-1.65f, 17.6f); Use(); Use();
        WalkTo(0, 9.2f); WalkTo(3.8f, 9.2f); Use();
        Assert.That(HasEvidence("evidence.shoe_yun_location"));
        WalkTo(0, 9.2f); WalkTo(0, 22.2f); WalkTo(3.75f, 22.2f); Use();
        Assert.That(HasEvidence("evidence.he_saw_funeral"));
        Assert.That(HasEvidence("evidence.funeral_slip"), Is.False);
        var before = CasePosition();
        yield return PlayRoad();
        Assert.That(HasEvidence("evidence.he_saw_funeral"));
        Assert.That(HasEvidence("evidence.funeral_slip"), Is.False);
        Assert.That(Vector2.Distance(before, CasePosition()), Is.LessThan(.06f));
        Assert.That(ReadProperty<string>(Preview(), "ShownSubtitle"), Is.Empty);
        Use();
        Assert.That(HasEvidence("evidence.funeral_slip"));

        WalkTo(0, 22.2f); WalkTo(-1.8f, 12.75f); Use();
        WalkTo(-1.8f, 10.65f); WalkTo(-6, 10.65f); WalkTo(-6, 14); Use();
        WalkTo(-6, 10.65f); WalkTo(0, 10.65f); WalkTo(0, 1.7f); WalkTo(4.4f, 1.7f); Use();
        WalkTo(4.4f, 4.15f); Use();
        Assert.That(HasEvidence("evidence.lion_table_rumor"));
        var first = File.ReadAllText(CaseFile);
        StringAssert.Contains("reward.lion_tower_lead", first);
        Use();
        Assert.That(File.ReadAllText(CaseFile), Is.EqualTo(first));
        yield return PlayRoad();
        Assert.That(HasEvidence("evidence.lion_table_rumor"));
        Use();
        Assert.That(File.ReadAllText(CaseFile), Is.EqualTo(first));
        Assert.That(File.ReadAllText(MainFile), Is.EqualTo(official));
        Debug.Log("Chapter Link · real provider, Tokyo and Yanggu restarts, evidence resume and one lead");
    }

    IEnumerator PlayRoad(string legacy = null)
    {
        if (legacy != null) File.WriteAllText(Path.Combine(folder, "legacy-yanggu.txt"), legacy);
        driver = null;
        void Configure(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != RoadScene) return;
            driver = Object.FindFirstObjectByType<JingyanggangDriver>();
            Set(driver, "mainline", new YangguMainlineSlot(folder));
        }
        SceneManager.sceneLoaded += Configure;
        try
        {
            EditorSceneManager.LoadSceneInPlayMode(RoadScene, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 12 && !driver; i++) yield return null;
            Assert.That(driver, Is.Not.Null);
            yield return null;
            driver.enabled = false;
        }
        finally { SceneManager.sceneLoaded -= Configure; }
    }

    void Drive(Vector3 move = default, bool use = false, bool retry = false, bool attack = false, bool guard = false)
    {
        Set(driver, "attack", attack);
        typeof(JingyanggangDriver).GetMethod("DriveHighway", Private)
            .Invoke(driver, new object[] { move, use, false, retry, guard, 1f / 30f });
    }

    static Component Preview() => (Component)Object.FindFirstObjectByType(PreviewType);
    static object CaseSession() => ReadProperty<object>(Preview(), "Session");
    static string CaseTravel() => ReadProperty<object>(CaseSession(), "Travel").ToString();
    static Vector2 CasePosition() => ReadProperty<Vector2>(Preview(), "Position");
    static bool HasEvidence(string id) => (bool)CaseSession().GetType().GetMethod("HasEvidence").Invoke(CaseSession(), new object[] { id });
    static T ReadProperty<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
    static T Read<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
    static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);

    static void WalkTo(float x, float z)
    {
        var goal = new Vector2(x, z);
        for (int i = 0; i < 200; i++)
        {
            var offset = goal - CasePosition();
            if (offset.sqrMagnitude < .0025f) return;
            CaseInput(Vector2.ClampMagnitude(offset / .295f, 1f), false);
        }
        Assert.Fail($"Can't reach {goal} from {CasePosition()}");
    }

    static void Use() => CaseInput(Vector2.zero, true);

    static void CaseInput(Vector2 move, bool use)
    {
        var preview = Preview();
        var process = preview.GetType().GetMethod("Process");
        var inputType = process.GetParameters()[0].ParameterType;
        var input = Activator.CreateInstance(inputType);
        inputType.GetField("Move").SetValue(input, move);
        inputType.GetField("Run").SetValue(input, true);
        inputType.GetField("Use").SetValue(input, use);
        process.Invoke(preview, new[] { input, (object).05f });
    }
}
#endif

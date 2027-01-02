using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Xingzhe.Arena;
using Xingzhe.Progression;

public class ZishiIndoorCutsceneTests
{
    readonly List<GameObject> spawned = new List<GameObject>();

    [TearDown]
    public void Cleanup()
    {
        for (int i = spawned.Count - 1; i >= 0; i--)
            if (spawned[i]) Object.DestroyImmediate(spawned[i]);
        spawned.Clear();
    }

    GameObject Track(GameObject go)
    {
        spawned.Add(go);
        return go;
    }

    static YangguJourney BuildJourneyAt(Street target, bool offer, bool deliver)
    {
        var j = YangguJourney.Load("1|51");
        j.ClaimStaff();
        j.EquipStaff();
        j.WearBracers();
        while (j.StreetStep < Street.Carry && j.StreetStep < target)
            Assert.True(j.AdvanceStreet(j.StreetStep));
        if (j.StreetStep == Street.Carry)
        {
            if (offer || deliver) Assert.True(j.Offer());
            if (deliver) Assert.True(j.Deliver());
        }
        while (j.StreetStep < target)
            Assert.True(j.AdvanceStreet(j.StreetStep));
        return j;
    }

    JingyanggangDriver BuildIndoorDriverRig(out Camera camera)
    {
        var root = Track(new GameObject("ZishiIndoorRig"));
        var driver = root.AddComponent<JingyanggangDriver>();

        var viewObj = new GameObject("Main Camera");
        viewObj.transform.SetParent(root.transform, false);
        camera = viewObj.AddComponent<Camera>();
        camera.fieldOfView = 51f;
        camera.aspect = 16f / 9f;
        driver.View = viewObj.transform;

        var hero = new GameObject("武松").transform;
        hero.SetParent(root.transform, false);
        driver.Hero = hero;
        driver.Hand = new GameObject("拳").transform;
        driver.Hand.SetParent(hero, false);
        driver.Staff = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
        driver.Staff.name = "哨棒";
        driver.Staff.SetParent(hero, false);
        driver.DaoModel = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        driver.DaoModel.name = "ShortDao";
        driver.DaoModel.SetParent(hero, false);
        driver.BracerModel = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        driver.BracerModel.name = "Bracer";
        driver.BracerModel.SetParent(hero, false);

        driver.Tiger = new GameObject("大虫").transform;
        driver.Tiger.SetParent(root.transform, false);
        driver.Head = new GameObject("伏肩").transform;
        driver.Head.SetParent(driver.Tiger, false);
        driver.Tail = new GameObject("尾").transform;
        driver.Tail.SetParent(driver.Tiger, false);

        var town = new GameObject("阳谷县 · 南街至武家").transform;
        town.SetParent(root.transform, false);
        town.position = new Vector3(100f, 0f, 0f);

        driver.Brother = new GameObject("武大").transform;
        driver.Brother.SetParent(town, false);
        driver.Brother.localPosition = new Vector3(1.55f, 0f, 58f);
        driver.Yoke = new GameObject("炊饼担").transform;
        driver.Yoke.SetParent(driver.Brother, false);

        driver.Table = new GameObject("方桌").transform;
        driver.Table.SetParent(town, false);
        driver.Table.localPosition = new Vector3(28.3f, 0f, 3f);
        TableShotT1.EnsureAnchor(driver.Table);

        driver.NewChopsticks = new GameObject("新削筷子").transform;
        driver.NewChopsticks.SetParent(driver.Table, false);
        var stick = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        stick.SetParent(driver.NewChopsticks, false);
        stick.localPosition = new Vector3(.46f, .82f, .18f);
        driver.NewChopsticks.gameObject.SetActive(false);

        driver.WindowPaper = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        driver.WindowPaper.name = "窗纸";
        driver.WindowPaper.SetParent(town, false);
        driver.WindowPaper.localPosition = new Vector3(26.63f, 1.62f, 3f);

        driver.HomeBrother = new GameObject("武大郎").transform;
        driver.HomeBrother.SetParent(town, false);
        driver.HomeBrother.localPosition = new Vector3(28.35f, 0f, 4.65f);

        driver.SisterInLaw = new GameObject("潘金莲").transform;
        driver.SisterInLaw.SetParent(town, false);
        driver.SisterInLaw.localPosition = new Vector3(32.35f, 0f, 6f);
        var clothes = new GameObject("布衫").transform;
        clothes.SetParent(driver.SisterInLaw, false);
        var mouth = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        mouth.name = "嘴";
        mouth.SetParent(clothes, false);
        mouth.localScale = new Vector3(.076f, .014f, .013f);

        driver.Bowls = new Transform[3];
        for (int i = 0; i < 3; i++)
        {
            var bowl = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
            bowl.name = "Bowl" + i;
            bowl.SetParent(town, false);
            bowl.localPosition = new Vector3(29.55f + i * .45f, 1f, 6.65f);
            driver.Bowls[i] = bowl;
        }

        return driver;
    }

    [TestCase(5.7f, 8.6f, "武松：哥，你这只都磕了。")]
    [TestCase(11.0f, 13.2f, "武大：这边好着呢。")]
    [TestCase(15.6f, 18.7f, "潘金莲：碗有了，叫二叔拿手吃？")]
    [TestCase(25.5f, 28.8f, "武松：你怎知我今日回来？")]
    [TestCase(30.6f, 32.4f, "武大：我哪知道。")]
    [TestCase(34.5f, 39.4f, "潘金莲：这双筷子，他搬了两回家都没舍得使。")]
    public void Chopsticks_SharedSrtCues_MatchExactTimestamps(float begin, float end, string expected)
    {
        foreach (bool delivered in new[] { false, true })
        {
            var journey = BuildJourneyAt(Street.Kitchen, offer: true, deliver: delivered);
            var scene = new Chopsticks();
            Assert.True(scene.Begin(journey));
            scene.Step(journey, begin - .01f, false);
            Assert.AreEqual("", scene.Subtitle);
            scene.Step(journey, .02f, false);
            Assert.AreEqual(expected, scene.Subtitle);
            scene.Step(journey, end - begin, false);
            Assert.AreEqual("", scene.Subtitle);
        }
    }

    [Test]
    public void Chopsticks_DeliveredVsUndeliveredAndPromisedUnfinished_FollowBranchAnd50sDuration()
    {
        // 1. Delivered branch -> 添双筷子_已送饼.srt
        var deliveredJourney = BuildJourneyAt(Street.Kitchen, offer: true, deliver: true);
        var deliveredScene = new Chopsticks();
        Assert.True(deliveredScene.Begin(deliveredJourney));
        Assert.True(deliveredScene.Delivered);
        deliveredScene.Step(deliveredJourney, 40.79f, false);
        Assert.AreEqual("", deliveredScene.Subtitle);
        deliveredScene.Step(deliveredJourney, .02f, false);
        Assert.AreEqual("武大：明儿叫他再给你钉两颗掌钉。", deliveredScene.Subtitle);
        deliveredScene.Step(deliveredJourney, 2.2f, false); // t = 43.01s: still speaking, not chewing
        Assert.True(deliveredScene.WuDaSpeaking);
        Assert.False(deliveredScene.WuDaChewing);
        deliveredScene.Step(deliveredJourney, 1.8f, false); // t = 44.81s: cue ended
        Assert.AreEqual("", deliveredScene.Subtitle);
        Assert.False(deliveredScene.Step(deliveredJourney, 5.18f, false)); // t = 49.99s
        Assert.True(deliveredScene.Playing);
        Assert.AreEqual(Street.Kitchen, deliveredJourney.StreetStep);
        Assert.True(deliveredScene.Step(deliveredJourney, .02f, false)); // t = 50.01s
        Assert.False(deliveredScene.Playing);
        Assert.AreEqual(Street.Dinner, deliveredJourney.StreetStep);
        Assert.AreEqual(200, deliveredJourney.Xp);

        // 2. Offered-but-NOT-delivered (接单未交一律按未送处理) & pure unoffered both take 添双筷子_未送饼.srt
        foreach (bool offeredOnly in new[] { false, true })
        {
            var undeliveredJourney = BuildJourneyAt(Street.Kitchen, offer: offeredOnly, deliver: false);
            Assert.AreEqual(offeredOnly, undeliveredJourney.Offered);
            Assert.False(undeliveredJourney.Delivered);

            var scene = new Chopsticks();
            Assert.True(scene.Begin(undeliveredJourney));
            Assert.False(scene.Delivered);
            scene.Step(undeliveredJourney, 40.81f, false);
            Assert.AreEqual("武大：这只馅足。", scene.Subtitle);
            Assert.True(scene.WuDaSpeaking);
            Assert.False(scene.WuDaChewing);

            // Early voice close at ~42.1s while subtitle lasts to 44.8s and chewing continues to 46s.
            scene.Step(undeliveredJourney, 1.5f, false); // t = 42.31s
            Assert.AreEqual("武大：这只馅足。", scene.Subtitle);
            Assert.False(scene.WuDaSpeaking);
            Assert.True(scene.WuDaChewing);

            scene.Step(undeliveredJourney, 2.5f, false); // t = 44.81s
            Assert.AreEqual("", scene.Subtitle);
            Assert.True(scene.WuDaChewing);

            Assert.True(scene.Step(undeliveredJourney, 5.2f, false)); // t = 50.01s
            Assert.AreEqual(Street.Dinner, undeliveredJourney.StreetStep);
            Assert.False(undeliveredJourney.Delivered);
        }
    }

    [TestCase(2f, false)]
    [TestCase(2f, true)]
    [TestCase(42f, false)]
    [TestCase(42f, true)]
    [TestCase(50f, true)]
    public void Chopsticks_SkipAt2sOr42sAndNaturalEnd_LandThreeBowlsWithoutFloatingPropsAndDebounceInput(
        float stopAtSeconds, bool delivered)
    {
        var driver = BuildIndoorDriverRig(out _);
        var journey = BuildJourneyAt(Street.Kitchen, offer: true, deliver: delivered);
        driver.BindJourneyForTest(journey);

        Assert.AreEqual(Street.Kitchen, driver.CurrentStreetStep);
        Assert.False(driver.HoldingBowls);

        // Walk to stove (z >= 5.3) and take bowls.
        driver.Hero.position = new Vector3(130f, 0f, 5.5f);
        driver.SimulateFrame(Vector3.zero, usePressed: true, skipPressed: false, dt: .016f);
        Assert.True(driver.HoldingBowls);
        foreach (var bowl in driver.Bowls)
            Assert.AreSame(driver.Hero, bowl.parent);

        // Release E, move to square table side, and confirm placing bowls -> starts 50s cutscene instead of instant jump.
        driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: .016f);
        driver.Hero.position = new Vector3(130f, 0f, 3.0f);
        driver.SimulateFrame(Vector3.zero, usePressed: true, skipPressed: false, dt: .016f);
        Assert.True(driver.ChopsticksPlaying);
        Assert.AreEqual(Street.Kitchen, driver.CurrentStreetStep);

        bool useSkip = stopAtSeconds < Chopsticks.Duration;
        if (useSkip)
        {
            driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: stopAtSeconds);
            Assert.True(driver.ChopsticksPlaying);
            driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: true, dt: .016f, useHeld: false, skipHeld: true);
        }
        else
        {
            driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: 25f);
            Assert.True(driver.ChopsticksPlaying);
            driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: 25.05f, useHeld: true, skipHeld: false);
        }

        // Settled Dinner invariants:
        Assert.False(driver.ChopsticksPlaying);
        Assert.AreEqual(Street.Dinner, driver.CurrentStreetStep);
        Assert.AreEqual(delivered, driver.HasDeliveredCake);
        Assert.False(driver.HoldingBowls);
        StringAssert.Contains("回门口带门", driver.CurrentStreetPrompt);

        // Three bowls sit flat on the square table (y = 0.81), outward-chipped bowl rotated 180 deg, zero floating stage props.
        Assert.IsNull(driver.Table.Find("添双筷子舞台"));
        for (int i = 0; i < driver.Bowls.Length; i++)
        {
            var bowl = driver.Bowls[i];
            Assert.True(bowl.gameObject.activeSelf);
            Assert.AreNotSame(driver.Hero, bowl.parent);
            Assert.AreSame(driver.Table, bowl.parent);
            Assert.AreEqual(.81f, bowl.position.y, .001f);
        }
        Assert.AreEqual(0f, Quaternion.Angle(driver.Bowls[0].localRotation, TableShotT1.ChippedBowlLocalRotation), .05f);
        Assert.True(driver.NewChopsticks.gameObject.activeSelf);

        // Key-release debounce: while skip/interact remains held, standing at the doorway (z <= 2) must NOT trigger LeaveDoor.
        Assert.True(driver.AwaitingInputRelease);
        driver.Hero.position = new Vector3(130f, 0f, 1.5f);
        driver.SimulateFrame(Vector3.zero, usePressed: true, skipPressed: false, dt: .016f, useHeld: true, skipHeld: false);
        Assert.False(driver.LeaveDoorPlaying);
        Assert.AreEqual(Street.Dinner, driver.CurrentStreetStep);

        // Once both skip and interact keys are released, the next press triggers LeaveDoor cleanly.
        driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: .016f, useHeld: false, skipHeld: false);
        Assert.False(driver.AwaitingInputRelease);
        driver.SimulateFrame(Vector3.zero, usePressed: true, skipPressed: false, dt: .016f, useHeld: true, skipHeld: false);
        Assert.True(driver.LeaveDoorPlaying);
    }

    [Test]
    public void TableShotT1_RelativeToTableParent_IsDeterministicAndReusableForMourning()
    {
        var driver = BuildIndoorDriverRig(out var camera);
        var journey = BuildJourneyAt(Street.Kitchen, offer: false, deliver: false);
        driver.BindJourneyForTest(journey);

        // Reposition and rotate the square table to prove T1 transforms strictly with its table parent.
        driver.Table.SetPositionAndRotation(new Vector3(12f, .5f, -8f), Quaternion.Euler(0f, 47f, 0f));
        var anchor = TableShotT1.EnsureAnchor(driver.Table);
        Assert.AreSame(driver.Table, anchor.parent);
        Assert.AreEqual(0f, Vector3.Distance(TableShotT1.LocalPosition, anchor.localPosition), 1e-4f);
        Assert.AreEqual(0f, Quaternion.Angle(TableShotT1.LocalRotation, anchor.localRotation), .01f);

        // Trigger Chopsticks and advance into the 46-50s T1 fixed shot.
        driver.Hero.position = new Vector3(130f, 0f, 5.5f);
        driver.SimulateFrame(Vector3.zero, usePressed: true, skipPressed: false, dt: .016f);
        driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: .016f);
        driver.Hero.position = new Vector3(130f, 0f, 3.0f);
        driver.SimulateFrame(Vector3.zero, usePressed: true, skipPressed: false, dt: .016f);
        driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: 47.5f);

        var expectedPose = TableShotT1.ReadPose(driver.Table);
        Assert.AreEqual(0f, Vector3.Distance(expectedPose.WorldPosition, camera.transform.position), 1e-4f);
        Assert.AreEqual(0f, Quaternion.Angle(expectedPose.WorldRotation, camera.transform.rotation), .02f);
        Assert.AreEqual(TableShotT1.FieldOfView, camera.fieldOfView, 1e-4f);
        Assert.AreEqual(Camera.FieldOfViewToFocalLength(TableShotT1.FieldOfView, TableShotT1.SensorHeightMm),
            expectedPose.FocalLengthMm, 1e-3f);

        // Verify three-person composition in T1: Wu Da screen left, Wu Song screen right, Pan Jinlian far end.
        var vpWuDa = camera.WorldToViewportPoint(driver.HomeBrother.position + Vector3.up * .9f);
        var vpWuSong = camera.WorldToViewportPoint(driver.Hero.position + Vector3.up * .9f);
        var vpPan = camera.WorldToViewportPoint(driver.SisterInLaw.position + Vector3.up * .9f);
        Assert.That(vpWuDa.z, Is.GreaterThan(0f));
        Assert.That(vpWuSong.z, Is.GreaterThan(0f));
        Assert.That(vpPan.z, Is.GreaterThan(0f));
        Assert.That(vpWuDa.x, Is.GreaterThan(.05f).And.LessThan(.38f));
        Assert.That(vpWuSong.x, Is.GreaterThan(.62f).And.LessThan(.95f));
        Assert.That(vpPan.x, Is.GreaterThan(.42f).And.LessThan(.58f));
        Assert.That(vpPan.z, Is.GreaterThan(vpWuDa.z));
        Assert.That(vpPan.z, Is.GreaterThan(vpWuSong.z));

        // Finish Chopsticks, then verify mourning reuse: identical T1 camera, Wu Da seat empty, only outward-chipped bowl left.
        driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: 3.0f);
        var mourningCamGo = Track(new GameObject("MourningCam"));
        var mourningCam = mourningCamGo.AddComponent<Camera>();
        var mourningPose = TableShotT1.ApplyMourningLayout(mourningCam, driver.Table, driver.Bowls, driver.HomeBrother);

        Assert.AreEqual(0f, Vector3.Distance(expectedPose.WorldPosition, mourningPose.WorldPosition), 1e-4f);
        Assert.AreEqual(0f, Quaternion.Angle(expectedPose.WorldRotation, mourningCam.transform.rotation), .02f);
        Assert.AreEqual(TableShotT1.FieldOfView, mourningCam.fieldOfView, 1e-4f);
        Assert.False(driver.HomeBrother.gameObject.activeSelf);
        Assert.True(driver.Bowls[0].gameObject.activeSelf);
        Assert.AreEqual(0f, Quaternion.Angle(driver.Bowls[0].localRotation, TableShotT1.ChippedBowlLocalRotation), .05f);
        Assert.False(driver.Bowls[1].gameObject.activeSelf);
        Assert.False(driver.Bowls[2].gameObject.activeSelf);
    }

    [TestCase(1.0f, 4.3f, "差役：武都头！县里等着你领差呢！")]
    [TestCase(5.4f, 8.7f, "武松：哥哥，等我回来再出摊。")]
    [TestCase(10.5f, 12.8f, "武大：那你几时回？")]
    [TestCase(14.4f, 17.8f, "武松：办完就回。莫候我吃饭。")]
    [TestCase(19.5f, 24.6f, "武大：门给你留着。你夜里回来，敲门又怕吵我。")]
    public void LeaveDoor_SrtCues_MatchExactTimestamps(float begin, float end, string expected)
    {
        var journey = BuildJourneyAt(Street.Dinner, offer: false, deliver: false);
        var scene = new LeaveDoor();
        Assert.True(scene.Begin(journey));
        scene.Step(journey, begin - .01f, false);
        Assert.AreEqual("", scene.Subtitle);
        scene.Step(journey, .02f, false);
        Assert.AreEqual(expected, scene.Subtitle);
        scene.Step(journey, end - begin, false);
        Assert.AreEqual("", scene.Subtitle);
    }

    [TestCase(21f, true)]
    [TestCase(21f, false)]
    [TestCase(30f, true)]
    public void LeaveDoor_DoorCrackKeepsWuDaInFrame_AndSkipAt21sOrFull30sEntersMorningToWarrant(
        float stopAtSeconds, bool delivered)
    {
        var driver = BuildIndoorDriverRig(out var camera);
        var journey = BuildJourneyAt(Street.Dinner, offer: true, deliver: delivered);
        driver.BindJourneyForTest(journey);

        // Trigger LeaveDoor at the indoor doorway (z <= 2).
        driver.Hero.position = new Vector3(130f, 0f, 1.5f);
        driver.SimulateFrame(Vector3.zero, usePressed: true, skipPressed: false, dt: .016f);
        Assert.True(driver.LeaveDoorPlaying);
        Assert.AreEqual(0f, driver.ActiveLeaveDoorLook.DawnProgress, 1e-3f);

        // Release E and advance to dawn transition (2.4s), then into the 19-25s door-crack close-up.
        driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: 2.4f);
        Assert.AreEqual(1f, driver.ActiveLeaveDoorLook.DawnProgress, 1e-2f);

        driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: 17.2f); // t = 19.6s
        Assert.AreEqual(LeaveDoorLook.OneFingerCrackMeters, driver.ActiveLeaveDoorLook.CurrentDoorGapMeters, .005f);
        foreach (float sampleTime in new[] { 0f, 1.4f }) // t = 19.6s, 21.0s
        {
            if (sampleTime > 0f)
                driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: sampleTime);
            Assert.True(driver.HomeBrother.gameObject.activeSelf);
            var eyeVp = camera.WorldToViewportPoint(driver.ActiveLeaveDoorLook.WuDaEyeWorldPosition);
            Assert.That(eyeVp.z, Is.GreaterThan(0f));
            Assert.That(eyeVp.x, Is.GreaterThan(.25f).And.LessThan(.75f));
            Assert.That(eyeVp.y, Is.GreaterThan(.25f).And.LessThan(.75f));
        }

        if (stopAtSeconds < LeaveDoor.Duration)
        {
            // Skip right at t = 21s in the door-crack shot.
            driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: true, dt: .016f, useHeld: false, skipHeld: true);
        }
        else
        {
            // Verify Wu Da stays in frame right up to the 25s cut-out (t = 24.9s), and inner hand holds until ~29s.
            driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: 3.9f); // t = 24.9s
            Assert.True(driver.HomeBrother.gameObject.activeSelf);
            var vpBeforeCut = camera.WorldToViewportPoint(driver.ActiveLeaveDoorLook.WuDaEyeWorldPosition);
            Assert.That(vpBeforeCut.z, Is.GreaterThan(0f));
            Assert.That(vpBeforeCut.x, Is.GreaterThan(.25f).And.LessThan(.75f));

            driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: 3.6f); // t = 28.5s
            Assert.That(driver.ActiveLeaveDoorLook.InnerHandHoldWeight, Is.GreaterThan(.9f));

            driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: 1.6f, useHeld: true, skipHeld: false); // t = 30.1s
        }

        // Settled Morning invariants:
        Assert.False(driver.LeaveDoorPlaying);
        Assert.AreEqual(Street.Morning, driver.CurrentStreetStep);
        Assert.AreEqual(0f, Vector3.Distance(new Vector3(100f, 0f, 72f), driver.Hero.position), 1e-3f);
        Assert.AreEqual(0f, Vector3.Distance(-Vector3.forward, driver.Hero.forward), 1e-3f);
        Assert.True(driver.Staff.gameObject.activeSelf);
        Assert.True(driver.BracerModel.gameObject.activeSelf);

        // Key-release debounce holds until released.
        Assert.True(driver.AwaitingInputRelease);
        driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: .016f, useHeld: false, skipHeld: false);
        Assert.False(driver.AwaitingInputRelease);

        // Walking back toward County Yamen: no repeated bailiff prompt, cobbler nail branch preserved if Delivered.
        foreach (float z in new[] { 70f, 63.5f, 45f, 20f })
        {
            driver.Hero.position = new Vector3(100f, 0f, z);
            StringAssert.DoesNotContain("差役", driver.CurrentStreetPrompt);
        }
        driver.Hero.position = new Vector3(100f, 0f, 63.5f);
        if (delivered)
            StringAssert.Contains("两枚掌钉", driver.CurrentStreetPrompt);
        else
            StringAssert.DoesNotContain("两枚掌钉", driver.CurrentStreetPrompt);

        // Arrive at Yamen desk (z <= 13), claim Warrant, and verify departure to Highway is unlocked.
        driver.Hero.position = new Vector3(100f, 0f, 12.5f);
        StringAssert.Contains("领取赴东京差牒", driver.CurrentStreetPrompt);
        driver.SimulateFrame(Vector3.zero, usePressed: true, skipPressed: false, dt: .016f);
        Assert.AreEqual(Street.Warrant, driver.CurrentStreetStep);
        Assert.AreEqual(200, journey.Xp);
        Assert.True(journey.Depart());
        Assert.True(journey.Departed);
    }

    [Test]
    public void SaveLoad_MidCutsceneAbortAndSavedCheckpoints_NeverReplayCompletedCutscenesOrMintXp()
    {
        var driver = BuildIndoorDriverRig(out _);

        // 1. Mid-Chopsticks exit (neither finished nor skipped): reload restores Kitchen before taking bowls, hands empty.
        var kitchenJourney = BuildJourneyAt(Street.Kitchen, offer: true, deliver: true);
        string kitchenSave = kitchenJourney.Save();
        driver.BindJourneyForTest(kitchenJourney);
        driver.Hero.position = new Vector3(130f, 0f, 5.5f);
        driver.SimulateFrame(Vector3.zero, usePressed: true, skipPressed: false, dt: .016f);
        Assert.True(driver.HoldingBowls);
        driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: .016f);
        driver.Hero.position = new Vector3(130f, 0f, 3.0f);
        driver.SimulateFrame(Vector3.zero, usePressed: true, skipPressed: false, dt: .016f);
        driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: 18f);
        Assert.True(driver.ChopsticksPlaying);

        var reloadedKitchen = YangguJourney.Load(kitchenSave);
        Assert.AreEqual(Street.Kitchen, reloadedKitchen.StreetStep);
        driver.BindJourneyForTest(reloadedKitchen);
        Assert.False(driver.ChopsticksPlaying);
        Assert.False(driver.HoldingBowls);
        for (int i = 0; i < driver.Bowls.Length; i++)
        {
            Assert.AreNotSame(driver.Hero, driver.Bowls[i].parent);
            Assert.AreEqual(6.65f, driver.Bowls[i].position.z, 1e-3f);
        }

        // 2. Saved checkpoints at Carry, Dinner, and Morning never replay prior cutscenes and grant 0 extra XP.
        foreach (var stage in new[] { Street.Carry, Street.Dinner, Street.Morning })
        {
            var checkpoint = BuildJourneyAt(stage, offer: true, deliver: true);
            var loaded = YangguJourney.Load(checkpoint.Save());
            Assert.AreEqual(stage, loaded.StreetStep);
            Assert.AreEqual(200, loaded.Xp);

            Assert.False(new Reunion().Begin(loaded));
            Assert.False(new Chopsticks().Begin(loaded));
            if (stage != Street.Dinner)
                Assert.False(new LeaveDoor().Begin(loaded));

            driver.BindJourneyForTest(loaded);
            driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: .1f);
            Assert.False(driver.ChopsticksPlaying);
            Assert.False(driver.LeaveDoorPlaying);
            Assert.AreEqual(stage, driver.CurrentStreetStep);
        }

        // 3. Preview entry points (Preview Zishi Street & Preview Yanggu Town) initialize cleanly.
        var startMethod = typeof(JingyanggangDriver).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(startMethod);

        var streetPreviewDriver = BuildIndoorDriverRig(out _);
        streetPreviewDriver.TownPreview = true;
        streetPreviewDriver.StreetPreview = true;
        startMethod.Invoke(streetPreviewDriver, null);
        Assert.AreEqual(Street.Entry, streetPreviewDriver.CurrentStreetStep);
        Assert.False(streetPreviewDriver.IndoorCutscenePlaying);

        var townPreviewDriver = BuildIndoorDriverRig(out _);
        townPreviewDriver.TownPreview = true;
        townPreviewDriver.StreetPreview = false;
        startMethod.Invoke(townPreviewDriver, null);
        Assert.False(townPreviewDriver.IndoorCutscenePlaying);
    }

#if UNITY_EDITOR
    [Test]
    public void SceneBuilder_RealFbxRigsAndBuildHouse_StepThroughAllShotsCleanly()
    {
        var root = Track(new GameObject("RealAssetIndoorScene"));
        var driver = root.AddComponent<JingyanggangDriver>();
        var camObj = new GameObject("Main Camera");
        camObj.transform.SetParent(root.transform, false);
        var cam = camObj.AddComponent<Camera>();
        cam.fieldOfView = 51f;
        driver.View = camObj.transform;

        driver.Hero = new GameObject("武松").transform;
        driver.Hero.SetParent(root.transform, false);
        var wuSongPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Yanggu/WuSong.fbx");
        Assert.NotNull(wuSongPrefab);
        Object.Instantiate(wuSongPrefab, driver.Hero, false);
        var stride = driver.Hero.gameObject.AddComponent<WuSongStride>();
        typeof(WuSongStride).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(stride, null);

        driver.Hand = new GameObject("拳").transform;
        driver.Hand.SetParent(driver.Hero, false);
        driver.Staff = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
        Object.DestroyImmediate(driver.Staff.GetComponent<Collider>());
        driver.Staff.SetParent(driver.Hero, false);
        driver.Tiger = new GameObject("大虫").transform;
        driver.Tiger.SetParent(root.transform, false);
        driver.Head = new GameObject("伏肩").transform;
        driver.Head.SetParent(driver.Tiger, false);
        driver.Tail = new GameObject("尾").transform;
        driver.Tail.SetParent(driver.Tiger, false);

        var town = new GameObject("阳谷县 · 南街至武家").transform;
        town.SetParent(root.transform, false);
        town.position = new Vector3(100f, 0f, 0f);

        var builderType = typeof(Xingzhe.Editor.JingyanggangSceneBuilder);
        var builder = System.Activator.CreateInstance(builderType);
        builderType.GetField("town", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(builder, town);
        builderType.GetMethod("BuildHouse", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(builder, new object[] { driver });

        Assert.NotNull(driver.Table);
        Assert.NotNull(driver.Table.Find(TableShotT1.AnchorName));
        Assert.NotNull(driver.HomeBrother);
        Assert.NotNull(driver.SisterInLaw);
        Assert.NotNull(driver.NewChopsticks);
        Assert.NotNull(driver.WindowPaper);
        Assert.AreEqual(3, driver.Bowls.Length);

        var bakerPose = driver.HomeBrother.GetComponent<BakerPose>();
        if (bakerPose)
            typeof(BakerPose).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(bakerPose, null);

        var journey = BuildJourneyAt(Street.Kitchen, offer: false, deliver: false);
        driver.BindJourneyForTest(journey);

        // Pick up bowls and sample every shot window of 50s Chopsticks on real WuSong.fbx & WuDa.fbx rigs.
        driver.Hero.position = new Vector3(130f, 0f, 5.5f);
        driver.SimulateFrame(Vector3.zero, usePressed: true, skipPressed: false, dt: .016f);
        driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: .016f);
        driver.Hero.position = new Vector3(130f, 0f, 3.0f);
        driver.SimulateFrame(Vector3.zero, usePressed: true, skipPressed: false, dt: .016f);
        Assert.True(driver.ChopsticksPlaying);

        for (int i = 0; i < 20; i++)
            driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: 2.5f);
        driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: .1f);

        Assert.False(driver.ChopsticksPlaying);
        Assert.AreEqual(Street.Dinner, driver.CurrentStreetStep);
        Assert.True(stride.enabled);

        // Trigger and sample every shot window of 30s LeaveDoor on real FBX rigs.
        driver.Hero.position = new Vector3(130f, 0f, 1.5f);
        driver.SimulateFrame(Vector3.zero, usePressed: true, skipPressed: false, dt: .016f);
        Assert.True(driver.LeaveDoorPlaying);

        for (int i = 0; i < 15; i++)
            driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: 2.0f);
        driver.SimulateFrame(Vector3.zero, usePressed: false, skipPressed: false, dt: .1f);

        Assert.False(driver.LeaveDoorPlaying);
        Assert.AreEqual(Street.Morning, driver.CurrentStreetStep);
        Assert.True(stride.enabled);
    }
#endif
}

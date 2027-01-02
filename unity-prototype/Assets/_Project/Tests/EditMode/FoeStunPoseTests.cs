#if UNITY_EDITOR
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Xingzhe.Arena;
using Xingzhe.Progression;

public sealed class FoeStunPoseTests
{
    GameObject actor;
    RoadPose pose;
    Transform hips, spine, rightHand, leftFoot, rightFoot;

    [SetUp]
    public void SetUp()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Guandao/Raider.fbx");
        Assert.IsNotNull(model);
        actor = Object.Instantiate(model);
        actor.transform.SetPositionAndRotation(new Vector3(2, 0, 55), Quaternion.Euler(0, 125, 0));
        pose = new RoadPose(actor.transform);

        var bones = actor.GetComponentsInChildren<Transform>();
        Transform Bone(string name) => System.Array.Find(bones,
            bone => bone.name == name || bone.name.EndsWith(":" + name, System.StringComparison.Ordinal));
        hips = Bone("Hips");
        spine = Bone("Spine");
        rightHand = Bone("RightHand");
        leftFoot = Bone("LeftFoot");
        rightFoot = Bone("RightFoot");
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(actor);

    Vector3 Local(Transform bone) => actor.transform.InverseTransformPoint(bone.position);
    float HipDepth => Local(hips).z;

    // Normal, combo finisher, riposte and parry as first seen by the view.
    [TestCase(9)]
    [TestCase(25)]
    [TestCase(43)]
    [TestCase(52)]
    public void CountdownRecoversFromRecoilWithPlantedFeet(int duration)
    {
        var foe = new Highway.Foe(1, 2, 55);
        var origin = actor.transform.position;
        pose.SampleFoe(foe, false, 0);
        float ready = HipDepth;
        var readySpine = spine.localRotation;
        var readyHand = Local(rightHand);
        var leftAnchor = Local(leftFoot);
        var rightAnchor = Local(rightFoot);

        // Walking and attack poses must yield for the entire stun, including its last tick.
        foe.Tell = 3;
        foe.Strike = 12;
        foe.Stun = duration;
        pose.SampleFoe(foe, true, 0);
        float impact = HipDepth;
        Assert.That(ready - impact, Is.GreaterThan(.10f));
        Assert.That(Vector3.Distance(Local(rightHand), readyHand), Is.GreaterThan(.12f));

        float last = impact;
        for (int remaining = duration; remaining >= 1; remaining--)
        {
            foe.Stun = remaining;
            pose.SampleFoe(foe, true, 0);
            Assert.That(HipDepth, Is.GreaterThanOrEqualTo(last - .0001f), $"stun={remaining}");
            Assert.That(Vector3.Distance(Local(leftFoot), leftAnchor), Is.LessThan(.01f), $"left, stun={remaining}");
            Assert.That(Vector3.Distance(Local(rightFoot), rightAnchor), Is.LessThan(.01f), $"right, stun={remaining}");
            if (remaining == duration / 2)
            {
                Assert.That(HipDepth, Is.GreaterThan(impact + .025f));
                Assert.That(HipDepth, Is.LessThan(ready - .025f));
            }
            last = HipDepth;
        }

        Assert.That(HipDepth, Is.EqualTo(ready).Within(.001f));
        Assert.That(Quaternion.Angle(spine.localRotation, readySpine), Is.LessThan(.1f));
        Assert.That(Vector3.Distance(Local(rightHand), readyHand), Is.LessThan(.001f));
        Assert.AreEqual(origin, actor.transform.position);
        Assert.AreEqual(3, foe.Tell);
        Assert.AreEqual(12, foe.Strike);
    }

    [Test]
    public void HitstopKeepsThePoseUntilTheCombatCountdownAdvances()
    {
        var road = StartRoad();
        var foe = road.Foes[1];
        foe.X = 0;
        foe.Z = road.Z + 1.1f;
        for (int i = 0; i < 60 && foe.Stun == 0; i++)
            road.Tick(0, 0, i == 0, false, false);

        Assert.AreEqual(2, road.Freeze);
        Assert.AreEqual(9, foe.Stun);
        const float clock = .35f;
        pose.SampleFoe(foe, false, clock);
        var hitHips = Local(hips);
        var hitHand = Local(rightHand);
        var hitSpine = spine.localRotation;

        for (int i = 1; i <= 3; i++)
        {
            if (i <= 2) road.Tick(0, 0, false, false, false);
            Assert.AreEqual(9, foe.Stun);
            pose.SampleFoe(foe, false, clock + i / 60f);
            Assert.That(Vector3.Distance(Local(hips), hitHips), Is.LessThan(.0001f));
            Assert.That(Vector3.Distance(Local(rightHand), hitHand), Is.LessThan(.0001f));
            Assert.That(Quaternion.Angle(spine.localRotation, hitSpine), Is.LessThan(.1f));
        }

        Assert.AreEqual(0, road.Freeze);
        road.Tick(0, 0, false, false, false);
        Assert.AreEqual(8, foe.Stun);
        pose.SampleFoe(foe, false, clock + 4 / 60f);
        Assert.That(HipDepth, Is.GreaterThan(hitHips.z + .002f));
    }

    [TestCase(9, true)]
    [TestCase(20, true)]
    [TestCase(44, false)]
    public void SubsequentImpactRestartsRecoilEvenIfTheCountdownDoesNotRise(int newStun, bool lostHp)
    {
        var foe = new Highway.Foe(1, 2, 55) { Stun = 52 };
        pose.SampleFoe(foe, false, 0);
        float impact = HipDepth;

        foe.Stun = 20;
        pose.SampleFoe(foe, false, 0);
        Assert.That(HipDepth, Is.GreaterThan(impact + .05f));
        if (lostHp) foe.Hp--;
        foe.Stun = newStun;
        pose.SampleFoe(foe, false, 0);
        Assert.That(HipDepth, Is.EqualTo(impact).Within(.001f));
    }

    [Test]
    public void RetryAndACompletedStunStartFreshOnTheSameActor()
    {
        var road = StartRoad();
        var first = road.Foes[1];
        first.Stun = 52;
        pose.SampleFoe(first, false, 0);
        float impact = HipDepth;
        first.Stun = 20;
        pose.SampleFoe(first, false, 0);

        road.Retry();
        var replacement = road.Foes[1];
        Assert.AreNotSame(first, replacement);
        replacement.Stun = 19;
        pose.SampleFoe(replacement, false, 0);
        Assert.That(HipDepth, Is.EqualTo(impact).Within(.001f));

        replacement.Stun = 1;
        pose.SampleFoe(replacement, false, 0);
        replacement.Stun = 0;
        pose.SampleFoe(replacement, false, 0);
        Assert.That(HipDepth, Is.GreaterThan(impact + .10f));

        replacement.Stun = 1;
        pose.SampleFoe(replacement, false, 0);
        Assert.That(HipDepth, Is.EqualTo(impact).Within(.001f));
    }

    static Highway StartRoad()
    {
        var journey = YangguJourney.Load("1|4155");
        Assert.IsTrue(journey.Depart());
        return new Highway(journey) { Z = Highway.First };
    }
}
#endif

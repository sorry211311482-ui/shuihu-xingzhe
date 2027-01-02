using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Xingzhe.Arena;
using Xingzhe.Progression;
using Object = UnityEngine.Object;

namespace Xingzhe.Tests.EditMode
{
    public sealed class WuSongVitalPoseTests
    {
        const float Step = 1f / 60;
        GameObject actor, weapon;
        Transform chest, head, leftShoulder, rightShoulder, leftHand, rightHand;
        WuSongVitalPose pose;
        Highway road;

        [SetUp]
        public void SetUp()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Yanggu/WuSong.fbx");
            Assert.That(model, Is.Not.Null);
            actor = Object.Instantiate(model);
            actor.transform.SetPositionAndRotation(new Vector3(4, 1, -2), Quaternion.Euler(0, 127, 0));
            weapon = new GameObject("Staff");
            new ArmsPose(actor.transform).Play(4, 0, weapon.transform);

            Transform Bone(string name) => actor.GetComponentsInChildren<Transform>()
                .Single(bone => bone.name.EndsWith(":" + name, StringComparison.Ordinal));
            chest = Bone("Spine2");
            head = Bone("Head");
            leftShoulder = Bone("LeftShoulder");
            rightShoulder = Bone("RightShoulder");
            leftHand = Bone("LeftHand");
            rightHand = Bone("RightHand");
            pose = new WuSongVitalPose(actor.transform);
            var journey = YangguJourney.Load("1|4155");
            journey.ClaimStaff();
            Assert.That(journey.Depart(), Is.True);
            road = new Highway(journey);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(weapon);
            Object.DestroyImmediate(actor);
        }

        void Sample(int frames, bool moving = false)
        {
            for (int frame = 0; frame < frames; frame++)
                pose.Sample(road, moving, Step);
        }

        static Pose WorldPose(Transform joint) => new Pose(joint.position, joint.rotation);

        static void AssertSamePose(Pose expected, Transform joint)
        {
            Assert.That(Vector3.Distance(expected.position, joint.position), Is.LessThan(.0003f), joint.name);
            Assert.That(Quaternion.Angle(expected.rotation, joint.rotation), Is.LessThan(.1f), joint.name);
        }

        [Test]
        public void HealthyStanceAndHealthJustAboveQuarterUseTheAuthoredPose()
        {
            var normalChest = WorldPose(chest);
            var normalHead = WorldPose(head);
            var normalShoulder = WorldPose(leftShoulder);
            Sample(90);
            road.Hp = road.Journey.MaxHp / 4 + 1;
            Sample(90);
            AssertSamePose(normalChest, chest);
            AssertSamePose(normalHead, head);
            AssertSamePose(normalShoulder, leftShoulder);
        }

        [TestCase(0, 8)]
        [TestCase(1, 12)]
        [TestCase(2, 15)]
        public void ExhaustionStartsBelowTheFirstMoveCostOfTheEquippedWeapon(int slot, int cost)
        {
            Assert.That(road.Journey.Wear(slot), Is.True);
            var normal = leftShoulder.localRotation;
            road.Energy = cost;
            Sample(40);
            Assert.That(Quaternion.Angle(normal, leftShoulder.localRotation), Is.LessThan(.1f));

            road.Energy--;
            Sample(40);
            Assert.That(Quaternion.Angle(normal, leftShoulder.localRotation), Is.GreaterThan(5f));
        }

        [Test]
        public void CombinedFatigueMovesTorsoWithoutChangingRootFeetOrEitherGrip()
        {
            var root = WorldPose(actor.transform);
            var foot = actor.GetComponentsInChildren<Transform>()
                .Single(bone => bone.name.EndsWith(":RightFoot", StringComparison.Ordinal));
            var planted = WorldPose(foot);
            var leftGrip = WorldPose(leftHand);
            var rightGrip = WorldPose(rightHand);
            var tool = WorldPose(weapon.transform);
            var neutralChest = WorldPose(chest);
            road.Hp = road.Journey.MaxHp / 4;
            road.Energy = 0;
            float excursion = 0;
            for (int frame = 0; frame < 300; frame++)
            {
                Sample(1);
                excursion = Mathf.Max(excursion, Quaternion.Angle(neutralChest.rotation, chest.rotation));
                AssertSamePose(root, actor.transform);
                AssertSamePose(planted, foot);
                AssertSamePose(leftGrip, leftHand);
                AssertSamePose(rightGrip, rightHand);
                AssertSamePose(tool, weapon.transform);
            }
            Assert.That(excursion, Is.GreaterThan(9f));
            road.Retry();
            pose.Reset();
            AssertSamePose(neutralChest, chest);
            AssertSamePose(leftGrip, leftHand);
            AssertSamePose(rightGrip, rightHand);
        }

        [Test]
        public void ShouldersSettleGraduallyAndWalkingAttenuatesTheOverlay()
        {
            var normal = rightShoulder.localRotation;
            road.Energy = 0;
            Sample(40);
            float idle = Quaternion.Angle(normal, rightShoulder.localRotation);
            Assert.That(idle, Is.GreaterThan(5f));

            Sample(30, moving: true);
            float walk = Quaternion.Angle(normal, rightShoulder.localRotation);
            Assert.That(walk, Is.InRange(1f, idle * .62f));

            road.Energy = 100;
            Sample(1, moving: true);
            float fading = Quaternion.Angle(normal, rightShoulder.localRotation);
            Assert.That(fading, Is.InRange(1f, walk - .05f));
            Sample(45);
            Assert.That(Quaternion.Angle(normal, rightShoulder.localRotation), Is.LessThan(.1f));
        }

        [TestCase(FighterState.Attack)]
        [TestCase(FighterState.Riposte)]
        [TestCase(FighterState.Parry)]
        [TestCase(FighterState.Guard)]
        [TestCase(FighterState.Dodge)]
        [TestCase(FighterState.Hurt)]
        [TestCase(FighterState.Down)]
        public void ActionHasPriorityEvenWhileTheVisualClockIsHeld(FighterState action)
        {
            var neutralChest = WorldPose(chest);
            var neutralHead = WorldPose(head);
            var neutralShoulder = WorldPose(leftShoulder);
            road.Hp = road.Journey.MaxHp / 4;
            road.Energy = 0;
            Sample(35);
            Assert.That(Quaternion.Angle(neutralChest.rotation, chest.rotation), Is.GreaterThan(5f));
            switch (action)
            {
                case FighterState.Attack: road.Swing = 3; break;
                case FighterState.Riposte: road.Swing = 3; road.Riposte = true; break;
                case FighterState.Parry: road.Blocking = true; road.Parry = 3; break;
                case FighterState.Guard: road.Blocking = true; break;
                case FighterState.Dodge: road.Evade = 3; break;
                case FighterState.Hurt: road.Hurt = 3; break;
                case FighterState.Down: road.Hp = 0; break;
            }
            Assert.That(road.State(), Is.EqualTo(action));
            pose.Sample(road, moving: false, seconds: 0);
            AssertSamePose(neutralChest, chest);
            AssertSamePose(neutralHead, head);
            AssertSamePose(neutralShoulder, leftShoulder);
        }
    }
}

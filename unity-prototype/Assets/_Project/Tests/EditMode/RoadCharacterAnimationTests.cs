using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Xingzhe.Arena;
using Object = UnityEngine.Object;

namespace Xingzhe.Tests.EditMode
{
    public sealed class RoadCharacterAnimationTests
    {
        const float Step = 1f / 60f;
        readonly List<GameObject> objects = new List<GameObject>();

        sealed class Rig
        {
            readonly List<(Transform bone, Vector3 position, Quaternion rotation)> bind =
                new List<(Transform, Vector3, Quaternion)>();
            public readonly Transform Actor, Spine, Head, LeftWrist, RightWrist, LeftThigh, LeftAnkle;
            public readonly RoadCharacterAnimation Animation;

            public Rig(GameObject actor)
            {
                Actor = actor.transform;
                var hips = Joint(Actor, "Hips", new Vector3(0, .92f, 0));
                Spine = Joint(hips, "Spine", new Vector3(0, .16f, 0));
                Head = Joint(Spine, "Head", new Vector3(0, .49f, 0));
                LeftWrist = Arm("Left", -1);
                RightWrist = Arm("Right", 1);
                (LeftThigh, LeftAnkle) = Leg("Left", -1);
                Leg("Right", 1);
                Animation = actor.AddComponent<RoadCharacterAnimation>();
                InvokeAwake(Animation);
            }

            Transform Arm(string side, float sign)
            {
                var shoulder = Joint(Spine, side + "Arm", new Vector3(sign * .18f, .31f, 0));
                var elbow = Joint(shoulder, side + "ForeArm", new Vector3(sign * .15f, -.19f, .042f));
                return Joint(elbow, side + "Hand", new Vector3(-sign * .052f, -.22f, .044f));
            }

            (Transform, Transform) Leg(string side, float sign)
            {
                var hip = Joint(Actor.Find("Hips"), side + "UpLeg", new Vector3(sign * .125f, 0, 0));
                var knee = Joint(hip, side + "Leg", new Vector3(0, -.425f, .115f));
                var ankle = Joint(knee, side + "Foot", new Vector3(0, -.385f, -.115f));
                Joint(ankle, side + "ToeBase", new Vector3(0, -.046f, .145f));
                return (hip, ankle);
            }

            Transform Joint(Transform parent, string name, Vector3 position)
            {
                var joint = new GameObject(name).transform;
                joint.SetParent(parent, false);
                joint.localPosition = position;
                bind.Add((joint, position, joint.localRotation));
                return joint;
            }

            public void AuthorFrame()
            {
                foreach (var joint in bind)
                    joint.bone.SetLocalPositionAndRotation(joint.position, joint.rotation);
            }

            public void Settle(RoadWeather weather, RoadPoseFreedom freedom)
            {
                for (int i = 0; i < 60; i++)
                {
                    AuthorFrame();
                    Animation.Sample(weather, null, freedom, Step);
                }
            }
        }

        static void InvokeAwake(RoadCharacterAnimation animation) =>
            typeof(RoadCharacterAnimation).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(animation, null);

        GameObject CreateActor()
        {
            var actor = new GameObject("Road animation test");
            objects.Add(actor);
            return actor;
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var instance in objects) Object.DestroyImmediate(instance);
            objects.Clear();
        }

        [Test]
        public void HeadwindAndSideWindBraceInActorSpace()
        {
            var rig = new Rig(CreateActor());
            rig.Actor.rotation = Quaternion.Euler(0, 37, 0);
            rig.Settle(new RoadWeather(-rig.Actor.forward, 1, 0), RoadPoseFreedom.Relaxed);
            Assert.That(Vector3.Dot(rig.Spine.up, rig.Actor.forward), Is.GreaterThan(.22f));

            rig.Settle(new RoadWeather(rig.Actor.right, 1, 0), RoadPoseFreedom.Relaxed);
            Assert.That(Vector3.Dot(rig.Spine.up, rig.Actor.right), Is.LessThan(-.22f));
            rig.Settle(new RoadWeather(-rig.Actor.right, 1, 0), RoadPoseFreedom.Relaxed);
            Assert.That(Vector3.Dot(rig.Spine.up, rig.Actor.right), Is.GreaterThan(.22f));
        }

        [Test]
        public void ShelterUsesFreeHandAndYieldsImmediatelyToAuthoredAction()
        {
            var rig = new Rig(CreateActor());
            var rain = new RoadWeather(-Vector3.forward, 1, 1);
            var left = rig.LeftWrist.position;
            var right = rig.RightWrist.position;

            rig.Settle(default, RoadPoseFreedom.Relaxed);
            Assert.That(rig.LeftWrist.position, Is.EqualTo(left));
            Assert.That(rig.Spine.localRotation, Is.EqualTo(Quaternion.identity));

            rig.Settle(rain, RoadPoseFreedom.OneHanded);
            Assert.That(rig.LeftWrist.position.y, Is.GreaterThan(left.y + .30f));
            Assert.That(rig.RightWrist.position, Is.EqualTo(right));

            rig.Settle(rain, RoadPoseFreedom.TwoHanded);
            Assert.That(rig.LeftWrist.position, Is.EqualTo(left));
            Assert.That(rig.RightWrist.position, Is.EqualTo(right));

            rig.AuthorFrame();
            rig.Head.localRotation = Quaternion.Euler(-13, 6, 3);
            var action = rig.Head.localRotation;
            rig.Animation.Sample(rain, null, RoadPoseFreedom.ActionLocked, Step);
            Assert.That(rig.LeftWrist.position, Is.EqualTo(left));
            Assert.That(rig.Head.localRotation, Is.EqualTo(action));
        }

        [Test]
        public void SlopeFitsTheSoleWhilePreservingRootAndGrip()
        {
            var rig = new Rig(CreateActor());
            var root = rig.Actor.position;
            var grip = rig.RightWrist.position;
            float baseHeight = rig.LeftAnkle.position.y;
            var normal = new Vector3(-.31f, 1, 0).normalized;
            var ground = new RoadCharacterEnvironmentAdapter(ground: p =>
                new RoadGround(new Vector3(p.x, .10f + p.x * .31f, p.z), normal, RoadSurface.Mud));
            rig.Animation.Sample(default, ground, RoadPoseFreedom.CombatReady, Step);

            Assert.That(Vector3.Dot(rig.LeftAnkle.up, normal), Is.GreaterThan(.997f));
            Assert.That(rig.LeftAnkle.position.y, Is.GreaterThan(baseHeight + .025f));
            Assert.That(rig.Actor.position, Is.EqualTo(root));
            Assert.That(rig.RightWrist.position, Is.EqualTo(grip));

            rig.AuthorFrame();
            rig.Animation.Sample(default, ground, RoadPoseFreedom.ActionLocked, Step);
            Assert.That(rig.LeftAnkle.position.y, Is.EqualTo(baseHeight));
            Assert.That(rig.LeftAnkle.localRotation, Is.EqualTo(Quaternion.identity));
        }

        [TestCase(1)]
        [TestCase(2)]
        public void ActualLandingEmitsOncePerSwingFromTheSurfaceAtTheSole(int renderFramesPerTick)
        {
            var rig = new Rig(CreateActor());
            var material = RoadSurface.Mud;
            const float raisedGround = .13f;
            var ground = new RoadCharacterEnvironmentAdapter(ground: p =>
                new RoadGround(new Vector3(p.x, raisedGround, p.z), Vector3.up, material));
            var steps = new List<RoadFootfall>();
            rig.Animation.Footfall += steps.Add;

            void Frame(float lift, bool move = true, RoadPoseFreedom freedom = RoadPoseFreedom.CombatReady)
            {
                if (move) rig.Actor.position += Vector3.forward * .035f;
                for (int i = 0; i < renderFramesPerTick; i++)
                {
                    rig.AuthorFrame();
                    rig.LeftThigh.localPosition += Vector3.up * lift;
                    rig.Animation.Sample(default, ground, freedom, Step / renderFramesPerTick);
                }
            }

            Frame(0);
            Frame(.18f);
            Frame(.16f);
            material = RoadSurface.Puddle;
            Frame(0);
            for (int i = 0; i < 12; i++) Frame(0, false);
            Assert.That(steps.Select(s => s.Ground.Surface), Is.EqualTo(new[] { RoadSurface.Puddle }));
            Assert.That(steps[0].IsLeft);
            Assert.That(steps[0].Ground.Point.x, Is.LessThan(0));
            Assert.That(steps[0].Ground.Point.y, Is.EqualTo(raisedGround));

            Frame(.18f, false);
            Frame(.16f, false);
            Frame(0, false);
            Assert.That(steps.Count, Is.EqualTo(1));

            Frame(.18f);
            Frame(.16f);
            rig.Animation.ResetMotion();
            Frame(0);
            Frame(.18f);
            Frame(.16f);
            Frame(0, freedom: RoadPoseFreedom.ActionLocked);
            Frame(0);
            Assert.That(steps.Count, Is.EqualTo(1));

            Frame(.18f);
            Frame(.16f);
            material = RoadSurface.Leaves;
            Frame(0);
            Assert.That(steps.Select(s => s.Ground.Surface), Is.EqualTo(new[] { RoadSurface.Puddle, RoadSurface.Leaves }));
        }

        [Test]
        public void ImportedBootBindPoseIsIndependentOfTheGaitAtEntry()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Yanggu/WuSong.fbx");
            var ground = new RoadCharacterEnvironmentAdapter(ground: p =>
                new RoadGround(new Vector3(p.x, .09f, p.z), new Vector3(-.21f, 1, 0), RoadSurface.Mud));

            Transform PlaceFoot(float initialBend)
            {
                var actor = CreateActor();
                Object.Instantiate(prefab, actor.transform, false);
                var bones = actor.GetComponentsInChildren<Transform>();
                var thigh = bones.Last(t => t.name.EndsWith(":LeftUpLeg"));
                var rest = thigh.rotation;
                thigh.rotation = Quaternion.AngleAxis(initialBend, Vector3.right) * rest;
                var animation = actor.AddComponent<RoadCharacterAnimation>();
                InvokeAwake(animation);
                thigh.rotation = rest;
                animation.Sample(default, ground, RoadPoseFreedom.Relaxed, Step);
                return bones.Last(t => t.name.EndsWith(":LeftFoot"));
            }

            var still = PlaceFoot(0);
            var midStride = PlaceFoot(-44);
            Assert.That(Vector3.Distance(still.position, midStride.position), Is.LessThan(.002f));
            Assert.That(Quaternion.Angle(still.rotation, midStride.rotation), Is.LessThan(.15f));
        }

        [TestCase("Yanggu/WuSong", "Band tails")]
        [TestCase("Guandao/Raider", "Sash end")]
        public void ImportedLooseEndsBendWithoutReplacingTheSharedMesh(string model, string piece)
        {
            var actor = CreateActor();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/" + model + ".fbx");
            Assert.That(prefab, Is.Not.Null);
            actor.transform.localScale = new Vector3(1.15f, 1.075f, 1.15f);
            Object.Instantiate(prefab, actor.transform, false);
            var source = actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == piece);
            var original = source.sharedMesh;
            string anchorName = piece == "Band tails" ? ":Head" : ":Hips";
            var anchor = actor.GetComponentsInChildren<Transform>().Last(bone => bone.name.EndsWith(anchorName));
            var animation = actor.AddComponent<RoadCharacterAnimation>();
            InvokeAwake(animation);
            var pose = actor.GetComponentsInChildren<Transform>()
                .Select(bone => (bone, rotation: bone.localRotation)).ToArray();

            float Offset(float rain)
            {
                var weather = new RoadWeather(Vector3.back + Vector3.right * .6f, 1, rain);
                for (int i = 0; i < 85; i++)
                {
                    foreach (var joint in pose) joint.bone.localRotation = joint.rotation;
                    animation.Sample(weather, null, RoadPoseFreedom.Relaxed, Step);
                }
                var display = source.transform.Find("Wind-driven " + piece);
                var neutral = new Mesh();
                try
                {
                    source.BakeMesh(neutral, useScale: true);
                    var bent = display.GetComponent<MeshFilter>().sharedMesh.vertices;
                    Assert.That(bent.Max(vertex => Vector3.Distance(display.TransformPoint(vertex), anchor.position)),
                        Is.LessThan(.75f), "The loose end stays within the character's world-space bounds.");
                    var offsets = bent.Zip(neutral.vertices, (a, b) => source.transform.TransformVector(a - b).magnitude).ToArray();
                    Assert.That(offsets.Min(), Is.LessThan(.001f), "The sewn edge still follows the current body pose.");
                    return offsets.Max();
                }
                finally { Object.DestroyImmediate(neutral); }
            }

            float dry = Offset(0);
            float wet = Offset(1);
            Assert.That(dry, Is.GreaterThan(.035f));
            Assert.That(wet, Is.LessThan(dry * .66f));
            Assert.That(source.sharedMesh, Is.SameAs(original));
            animation.ResetMotion();
            Assert.That(source.forceRenderingOff, Is.False);
            Assert.That(source.transform.Find("Wind-driven " + piece).GetComponent<MeshRenderer>().enabled, Is.False);
        }
    }
}

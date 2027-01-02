#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Xingzhe.Arena;
using Xingzhe.Editor;
using Xingzhe.Progression;

namespace Xingzhe.Tests.PlayMode
{
    public sealed class HighwayVitalsPlayTests
    {
        const float Step = 1f / 60;
        const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        Scene highwayScene, previousScene;
        float captureDeltaTime, shadowDistance;
        ShadowQuality shadows;
        JingyanggangDriver driver;
        Highway road;
        HighwayRenderProbe probe;
        Quaternion chestPose, shoulderPose;
        Pose leftGripPose, rightGripPose;

        [UnitySetUp]
        public IEnumerator LoadHighwayPreview()
        {
            previousScene = SceneManager.GetActiveScene();
            highwayScene = SceneManager.CreateScene(nameof(HighwayVitalsPlayTests));
            SceneManager.SetActiveScene(highwayScene);

            captureDeltaTime = Time.captureDeltaTime;
            Time.captureDeltaTime = Step;
            shadowDistance = QualitySettings.shadowDistance;
            shadows = QualitySettings.shadows;

            // The editor menu cannot open a scene during Play. Assemble the same preview
            // in memory and let its regular Start callbacks enter the highway.
            var builder = new JingyanggangSceneBuilder();
            typeof(JingyanggangSceneBuilder).GetMethod("Assemble", PrivateInstance).Invoke(builder, null);
            driver = highwayScene.GetRootGameObjects()
                .Select(root => root.GetComponent<JingyanggangDriver>()).Single(item => item);
            driver.TownPreview = true;
            driver.gameObject.AddComponent<HighwayPreview>();
            yield return null;
            yield return null;
            road = (Highway)typeof(JingyanggangDriver).GetField("highway", PrivateInstance).GetValue(driver);
            Assert.That(road, Is.Not.Null);
            // Keep the renderer and gait running and drive simulation frames explicitly.
            driver.enabled = false;
            Assert.That(road.Journey.Wear(2), Is.True);
            var chest = Bone("Spine2");
            var shoulder = Bone("LeftShoulder");
            var leftHand = Bone("LeftHand");
            var rightHand = Bone("RightHand");
            probe = driver.Route.gameObject.AddComponent<HighwayRenderProbe>();
            // Sample after the gait and highway have composed the rendered pose.
            probe.Measure = () =>
            {
                chestPose = chest.localRotation;
                shoulderPose = shoulder.localRotation;
                leftGripPose = new Pose(leftHand.position, leftHand.rotation);
                rightGripPose = new Pose(rightHand.position, rightHand.rotation);
            };
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator UnloadHighwayPreview()
        {
            if (probe) probe.enabled = false;
            Time.captureDeltaTime = captureDeltaTime;
            QualitySettings.shadowDistance = shadowDistance;
            QualitySettings.shadows = shadows;
            SceneManager.SetActiveScene(previousScene);
            yield return SceneManager.UnloadSceneAsync(highwayScene);
        }

        Transform Bone(string name) => driver.Hero.GetComponentsInChildren<Transform>()
            .Single(bone => bone.name.EndsWith(":" + name, System.StringComparison.Ordinal));

        void Drive(Vector3 move = default, bool hit = false, bool dodge = false, bool guard = false,
            bool retry = false)
        {
            var type = typeof(JingyanggangDriver);
            type.GetField("attack", PrivateInstance).SetValue(driver, hit);
            type.GetField("dodge", PrivateInstance).SetValue(driver, dodge);
            type.GetMethod("DriveHighway", PrivateInstance)
                .Invoke(driver, new object[] { move, false, false, retry, guard, Step });
        }

        [UnityTest]
        public IEnumerator LowHealthAnimatesWuSongsChestInTheHighwayView()
        {
            var healthy = chestPose;
            road.Hp = road.Journey.MaxHp / 4 + 1;
            yield return null;
            Assert.That(Quaternion.Angle(healthy, chestPose), Is.LessThan(.1f));
            road.Hp--;
            float peak = 0;
            for (int frame = 0; frame < 60; frame++)
            {
                yield return null;
                peak = Mathf.Max(peak, Quaternion.Angle(healthy, chestPose));
            }
            Assert.That(peak, Is.GreaterThan(2f), "Low health should visibly move the chest in the actual view.");
            Assert.That(driver.Hero.position, Is.EqualTo(driver.Route.World(road.X, road.Z)));
        }

        [UnityTest]
        public IEnumerator ExhaustionRecedesDuringNaturalRegenWhileLowHealthKeepsBreathing()
        {
            var normal = shoulderPose;
            var rightGrip = rightGripPose;
            var leftGrip = leftGripPose;
            int cost = road.Journey.Technique(1).Cost;
            road.Energy = cost;
            for (int frame = 0; frame < 20; frame++) yield return null;
            Assert.That(Quaternion.Angle(normal, shoulderPose), Is.LessThan(.1f));

            road.Energy = 0;
            for (int frame = 0; frame < 30; frame++) yield return null;
            var tiredChest = chestPose;
            Assert.That(Quaternion.Angle(normal, shoulderPose), Is.GreaterThan(5f));
            road.Hp = road.Journey.MaxHp / 4;
            float breath = 0;
            for (int frame = 0; frame < 60; frame++)
            {
                yield return null;
                breath = Mathf.Max(breath, Quaternion.Angle(tiredChest, chestPose));
                Assert.That(Vector3.Distance(rightGripPose.position, rightGrip.position), Is.LessThan(.0003f));
                Assert.That(Vector3.Distance(leftGripPose.position, leftGrip.position), Is.LessThan(.0003f));
                Assert.That(Quaternion.Angle(rightGripPose.rotation, rightGrip.rotation), Is.LessThan(.1f));
                Assert.That(Quaternion.Angle(leftGripPose.rotation, leftGrip.rotation), Is.LessThan(.1f));
            }
            Assert.That(breath, Is.GreaterThan(2f));
            Assert.That(Quaternion.Angle(normal, shoulderPose), Is.GreaterThan(5f));

            for (int frame = 0; frame < cost; frame++)
            {
                Drive();
                yield return null;
            }
            Assert.That(road.Energy, Is.EqualTo(cost));
            Assert.That(Quaternion.Angle(normal, shoulderPose), Is.GreaterThan(5f), "Recovery should begin without a snap.");
            for (int frame = 0; frame < 45; frame++)
            {
                Drive();
                yield return null;
            }
            Assert.That(Quaternion.Angle(normal, shoulderPose), Is.LessThan(4f));
            var recoveredChest = chestPose;
            float remainingBreath = 0;
            for (int frame = 0; frame < 60; frame++)
            {
                Drive();
                yield return null;
                remainingBreath = Mathf.Max(remainingBreath, Quaternion.Angle(recoveredChest, chestPose));
            }
            Assert.That(remainingBreath, Is.GreaterThan(2f));

            road.Hp = road.Journey.MaxHp;
            for (int frame = 0; frame < 45; frame++) yield return null;
            Assert.That(Quaternion.Angle(normal, shoulderPose), Is.LessThan(.1f));
        }

        [UnityTest]
        public IEnumerator WalkingSoftensDroopWhileTheHighwayStillOwnsRootMovement()
        {
            var normal = chestPose;
            road.Energy = 0;
            for (int frame = 0; frame < 20; frame++) yield return null;
            float standing = Quaternion.Angle(normal, chestPose);
            Assert.That(standing, Is.GreaterThan(5f));
            float walking = 0;
            for (int frame = 0; frame < 30; frame++)
            {
                Drive(move: Vector3.forward * .6f);
                road.Energy = 0;
                yield return null;
                if (frame >= 16)
                    walking = Mathf.Max(walking, Quaternion.Angle(normal, chestPose));
                Assert.That(driver.Hero.position, Is.EqualTo(driver.Route.World(road.X, road.Z)));
            }
            Assert.That(road.Z, Is.GreaterThan(1f));
            Assert.That(walking, Is.InRange(1f, standing * .62f));
        }

        [UnityTest]
        public IEnumerator AttackGuardDodgeAndHitTakePriorityOnTheirFirstRenderedFrame()
        {
            var normalChest = chestPose;
            var normalShoulder = shoulderPose;
            var actions = new[] { FighterState.Attack, FighterState.Parry, FighterState.Guard,
                FighterState.Dodge, FighterState.Hurt };

            foreach (var action in actions)
            {
                road.Retry();
                driver.Route.ResetActors(restoreJars: true);
                road.Hp = road.Journey.MaxHp / 4;
                road.Energy = 0;
                for (int frame = 0; frame < 25; frame++) yield return null;
                Assert.That(Quaternion.Angle(normalChest, chestPose), Is.GreaterThan(5f), action.ToString());
                switch (action)
                {
                    case FighterState.Attack:
                        road.Energy = road.Journey.Technique(1).Cost;
                        Drive(hit: true);
                        break;
                    case FighterState.Parry:
                        road.Energy = 8;
                        Drive(guard: true);
                        break;
                    case FighterState.Guard:
                        road.Energy = 1;
                        Drive(guard: true);
                        break;
                    case FighterState.Dodge:
                        road.Energy = 23;
                        Drive(dodge: true);
                        break;
                    case FighterState.Hurt:
                        road.Active = true;
                        road.Foes[0].X = road.X;
                        road.Foes[0].Z = road.Z + 1.3f;
                        road.Foes[0].Tell = 1;
                        Drive();
                        break;
                }
                Assert.That(road.State(), Is.EqualTo(action));
                yield return null;
                Assert.That(Quaternion.Angle(normalChest, chestPose), Is.LessThan(.1f), action.ToString());
                Assert.That(Quaternion.Angle(normalShoulder, shoulderPose), Is.LessThan(.1f), action.ToString());
            }
        }

        [UnityTest]
        public IEnumerator FallingAndRetryingRepeatedlyLeavesNoFatigueOnTheSameActor()
        {
            var normal = chestPose;
            var origin = driver.Hero.position;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                road.Hp = 1;
                road.Energy = 0;
                for (int frame = 0; frame < 25; frame++) yield return null;
                Assert.That(Quaternion.Angle(normal, chestPose), Is.GreaterThan(5f));

                road.Hp = 0;
                yield return null;
                Assert.That(Quaternion.Angle(normal, chestPose), Is.LessThan(.1f));

                Drive(retry: true);
                yield return null;
                Assert.That(road.Hp, Is.EqualTo(road.Journey.MaxHp));
                Assert.That(road.Energy, Is.EqualTo(100));
                Assert.That(driver.Hero.position, Is.EqualTo(origin));
                Assert.That(Quaternion.Angle(normal, chestPose), Is.LessThan(.1f));
            }
        }
    }

    [DefaultExecutionOrder(1000)]
    public sealed class HighwayRenderProbe : MonoBehaviour
    {
        internal System.Action Measure;
        void LateUpdate() => Measure?.Invoke();
    }
}
#endif

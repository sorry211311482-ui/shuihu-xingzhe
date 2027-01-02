#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Xingzhe.Arena
{
    public enum RoadPoseFreedom { ActionLocked, CombatReady, Relaxed, OneHanded, TwoHanded }

    public readonly struct RoadFootfall
    {
        public readonly RoadGround Ground;
        public readonly Vector3 Wind;
        public readonly bool IsLeft;

        public RoadFootfall(RoadGround ground, Vector3 wind, bool isLeft)
        {
            Ground = ground;
            Wind = wind;
            IsLeft = isLeft;
        }
    }

    // Sample once after the gait and authored poses have written this frame's bones.
    [DisallowMultipleComponent]
    public sealed class RoadCharacterAnimation : MonoBehaviour
    {
        const float ContactGap = .038f;
        const float SwingGap = .076f;

        sealed class Foot
        {
            public Transform Thigh, Shin, Ankle;
            public Vector3 SoleOffset, SoleUp;
            public float AirTime, AirTravel, PreviousGap;
            public bool Armed;

            public void Reset()
            {
                AirTime = AirTravel = PreviousGap = 0;
                Armed = false;
            }
        }

        readonly Foot[] feet = new Foot[2];
        Transform spine, head, arm, forearm, wrist;
        RoadSecondaryMotion looseCloth;
        Vector3 previousPosition, filteredVelocity, wind, clothOffset, clothVelocity;
        float shelter, wetness, clock, gaitHold, gaitSeconds, gaitSpeed;
        bool resetFrame;

        public event Action<RoadFootfall> Footfall;

        void Awake()
        {
            var bones = new Dictionary<string, Transform>();
            foreach (var bone in GetComponentsInChildren<Transform>(true))
                bones[bone.name.Substring(bone.name.LastIndexOf(':') + 1)] = bone;

            Transform Find(string name) => bones.TryGetValue(name, out var bone) ? bone : null;
            spine = Find("Spine");
            head = Find("Head");
            arm = Find("LeftArm");
            forearm = Find("LeftForeArm");
            wrist = Find("LeftHand");
            var skin = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < feet.Length; i++)
            {
                string side = i == 0 ? "Left" : "Right";
                var thigh = Find(side + "UpLeg");
                var shin = Find(side + "Leg");
                var ankle = Find(side + "Foot");
                if (!thigh || !shin || !ankle || shin.parent != thigh || ankle.parent != shin)
                    continue;

                var toe = Find(side + "ToeBase");
                var sole = toe ? Vector3.Lerp(ankle.position, toe.position, .48f) : ankle.position;
                sole.y = transform.position.y;
                feet[i] = new Foot
                {
                    Thigh = thigh, Shin = shin, Ankle = ankle,
                    SoleOffset = ankle.InverseTransformPoint(sole),
                    SoleUp = ankle.InverseTransformDirection(Vector3.up)
                };
                FitBindSole(feet[i], toe, skin);
            }
            looseCloth = new RoadSecondaryMotion(transform);
            ResetMotion();
        }

        void FitBindSole(Foot foot, Transform toe, SkinnedMeshRenderer[] skin)
        {
            // Entering the road can happen mid-stride. Use the static boot mesh's bind
            // pose so a suspended foot cannot be mistaken for a long boot at attachment.
            foreach (var renderer in skin)
            {
                if (!renderer.name.StartsWith("Stacked sole", StringComparison.Ordinal) || !renderer.sharedMesh)
                    continue;
                int index = Array.IndexOf(renderer.bones, foot.Ankle);
                if (index < 0) continue;
                var poses = renderer.sharedMesh.bindposes;
                if (index >= poses.Length) continue;
                var meshToAnkle = poses[index];
                var ankleToMesh = meshToAnkle.inverse;
                Vector3 offset = toe ? foot.Ankle.InverseTransformPoint(toe.position) * .48f : Vector3.zero;
                Vector3 center = renderer.transform.TransformPoint(ankleToMesh.MultiplyPoint3x4(offset));
                center.y = transform.position.y;
                foot.SoleOffset = meshToAnkle.MultiplyPoint3x4(renderer.transform.InverseTransformPoint(center));
                foot.SoleUp = meshToAnkle.MultiplyVector(renderer.transform.InverseTransformVector(Vector3.up)).normalized;
                return;
            }
        }

        void OnDisable() => ResetMotion();
        void OnDestroy() => looseCloth?.Dispose();

        public void ResetMotion()
        {
            resetFrame = true;
            previousPosition = transform.position;
            filteredVelocity = wind = clothOffset = clothVelocity = Vector3.zero;
            shelter = wetness = clock = gaitHold = gaitSeconds = gaitSpeed = 0;
            foreach (var foot in feet)
                foot?.Reset();
            looseCloth?.Restore();
        }

        public bool ContinueGait(bool moved, float frameSeconds)
        {
            // Hold the walking pose through renders between movement ticks.
            gaitHold = moved ? .025f : Mathf.Max(0, gaitHold - frameSeconds);
            return gaitHold > 0;
        }

        internal void BindGait(bool onRoad)
        {
            if (TryGetComponent<WuSongStride>(out var stride)) stride.RoadAnimation = onRoad ? this : null;
        }

        internal float SampleGaitSpeed(float speed, float frameSeconds)
        {
            gaitSeconds += frameSeconds;
            if (speed > .001f && frameSeconds > 0)
            {
                gaitSpeed = speed * frameSeconds / Mathf.Min(gaitSeconds, Mathf.Max(.025f, frameSeconds));
                gaitSeconds = 0;
            }
            else if (gaitSeconds > .025f)
                gaitSpeed = 0;
            return gaitSpeed;
        }

        public void Sample(RoadWeather weather, IRoadCharacterEnvironment environment, RoadPoseFreedom freedom, float seconds)
        {
            if (!isActiveAndEnabled) return;
            float dt = Mathf.Clamp(seconds, 0, .1f);
            Vector3 displacement = transform.position - previousPosition;
            if (displacement.sqrMagnitude > 1.25f * 1.25f)
                ResetMotion();

            if (resetFrame)
            {
                previousPosition = transform.position;
                displacement = Vector3.zero;
                resetFrame = false;
                dt = 0;
            }
            displacement.y = 0;
            if (dt > 0)
            {
                previousPosition = transform.position;
                StepMotion(weather, freedom, displacement / dt, dt);
            }
            if (freedom == RoadPoseFreedom.ActionLocked || environment == null)
            {
                foreach (var foot in feet) foot?.Reset();
            }
            else
            {
                for (int i = 0; i < feet.Length; i++)
                    if (feet[i] != null)
                        PlaceFoot(feet[i], i == 0, environment, weather.Wind, displacement, dt);
            }
            if (freedom == RoadPoseFreedom.ActionLocked) gaitHold = 0;

            if (freedom != RoadPoseFreedom.ActionLocked && freedom != RoadPoseFreedom.CombatReady)
                Brace(freedom);
            looseCloth.Apply(clothOffset);
        }

        void StepMotion(RoadWeather weather, RoadPoseFreedom freedom, Vector3 velocity, float dt)
        {
            clock += dt;
            velocity = Vector3.ClampMagnitude(velocity, 8);
            bool allowsBrace = freedom != RoadPoseFreedom.ActionLocked && freedom != RoadPoseFreedom.CombatReady;
            wind = Vector3.Lerp(wind, allowsBrace ? weather.Wind : Vector3.zero, 1 - Mathf.Exp(-7 * dt));
            float cover = allowsBrace ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.66f, .90f, weather.Rain)) : 0;
            shelter = allowsBrace ? Mathf.MoveTowards(shelter, cover, dt * (cover > shelter ? 3.5f : 4.5f)) : 0;

            float moisture = Mathf.Max(weather.Rain, weather.Wetness);
            wetness = Mathf.MoveTowards(wetness, moisture, dt * (moisture > wetness ? 1.45f : .29f));
            filteredVelocity = Vector3.Lerp(filteredVelocity, velocity, 1 - Mathf.Exp(-6 * dt));
            Vector3 followThrough = filteredVelocity - velocity;
            float flutter = Mathf.Sin(clock * Mathf.Lerp(24, 10, wetness));
            Vector3 alongWind = weather.Wind;
            Vector3 acrossWind = Vector3.Cross(Vector3.up, alongWind);
            Vector3 target = alongWind * (.12f + .026f * flutter) + acrossWind * (.024f * flutter)
                - velocity * .012f + followThrough * .035f;
            target.y = .035f * alongWind.magnitude * (1 - wetness) - .022f * wetness;
            target *= Mathf.Lerp(1, .36f, wetness);
            clothOffset = Vector3.SmoothDamp(clothOffset, target, ref clothVelocity,
                Mathf.Lerp(.095f, .18f, wetness), 2.2f, dt);
        }

        void Brace(RoadPoseFreedom freedom)
        {
            var localWind = transform.InverseTransformDirection(wind);
            float headwind = Mathf.Max(0, -localWind.z);
            if (freedom == RoadPoseFreedom.Relaxed)
                Rotate(spine, headwind * 15 + shelter * 7, -localWind.x * 5, localWind.x * 15);
            Rotate(head, headwind * 6 + shelter * 17, localWind.x * 14, localWind.x * 5);

            if (shelter <= .001f || freedom == RoadPoseFreedom.TwoHanded || !head || !arm || !forearm || !wrist)
                return;

            // Raise the free forearm across the brow. The wrist on the weapon side stays authored.
            Vector3 goal = head.position + transform.TransformVector(new Vector3(.085f, .11f, .24f));
            Vector3 elbow = -transform.right + transform.forward * .68f + Vector3.up * .17f;
            Solve(arm, forearm, wrist, Vector3.Lerp(wrist.position, goal, shelter), elbow, -transform.right);
        }

        void Rotate(Transform bone, float pitch, float yaw, float roll)
        {
            if (bone && Mathf.Abs(pitch) + Mathf.Abs(yaw) + Mathf.Abs(roll) > .001f)
                bone.rotation = transform.rotation * Quaternion.Euler(pitch, yaw, roll)
                    * Quaternion.Inverse(transform.rotation) * bone.rotation;
        }

        void PlaceFoot(Foot foot, bool isLeft, IRoadCharacterEnvironment environment, Vector3 airflow,
            Vector3 displacement, float dt)
        {
            var ankle = foot.Ankle;
            Vector3 sole = ankle.TransformPoint(foot.SoleOffset);
            if (!environment.TryReadGround(sole, out var ground) || !SupportsFoot(ground))
            {
                foot.Reset();
                return;
            }

            float authoredGap = sole.y - transform.position.y;
            float support = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.035f, .135f, authoredGap));
            // Carry the authored swing clearance over the sampled plane, including uphill.
            float clearance = Mathf.Max(0, authoredGap - .025f) * (1 - support);
            float correction = ground.Point.y + clearance - sole.y;
            var before = ankle.rotation;
            var slope = Quaternion.FromToRotation(ankle.TransformDirection(foot.SoleUp), ground.Normal);
            var rotation = Quaternion.Slerp(Quaternion.identity, slope, support);
            Vector3 goal = sole + Vector3.up * Mathf.Clamp(correction, -.30f, .30f)
                - rotation * (sole - ankle.position);
            Vector3 outside = transform.right * (isLeft ? -.13f : .13f);
            Solve(foot.Thigh, foot.Shin, ankle, goal, foot.Shin.position - foot.Thigh.position, transform.forward + outside);
            ankle.rotation = rotation * before;

            if (dt <= 0) return;
            sole = ankle.TransformPoint(foot.SoleOffset);
            float gap = Vector3.Dot(sole - ground.Point, ground.Normal);
            if (gap > SwingGap && authoredGap > .060f)
            {
                foot.AirTime += dt;
                // A rendered frame can land between two 60 Hz movement ticks.
                foot.AirTravel += displacement.magnitude;
                foot.Armed |= foot.AirTime >= .025f && foot.AirTravel > .012f;
            }
            else if (gap <= ContactGap)
            {
                bool landing = foot.Armed && foot.PreviousGap > ContactGap;
                foot.Reset();
                if (landing && environment.TryReadGround(sole, out var contact) && SupportsFoot(contact) &&
                    Mathf.Abs(Vector3.Dot(sole - contact.Point, contact.Normal)) <= ContactGap + .012f)
                    Footfall?.Invoke(new RoadFootfall(contact, airflow, isLeft));
            }
            else if (!foot.Armed)
                foot.AirTime = foot.AirTravel = 0;
            foot.PreviousGap = gap;
        }

        bool SupportsFoot(RoadGround ground) =>
            ground.Normal.y >= .65f && Mathf.Abs(ground.Point.y - transform.position.y) <= .36f;

        static void Solve(Transform first, Transform second, Transform end, Vector3 goal, Vector3 bend, Vector3 fallback)
        {
            Vector3 offset = goal - first.position;
            float a = Vector3.Distance(first.position, second.position);
            float b = Vector3.Distance(second.position, end.position);
            if (offset.sqrMagnitude < .000001f || a < .002f || b < .002f) return;

            Vector3 axis = offset.normalized;
            Vector3 pole = Vector3.ProjectOnPlane(bend, axis);
            if (pole.sqrMagnitude < .000001f) pole = Vector3.ProjectOnPlane(fallback, axis);
            if (pole.sqrMagnitude < .000001f) return;

            float reach = Mathf.Clamp(offset.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
            float along = (reach * reach + a * a - b * b) / (2 * reach);
            Vector3 knee = axis * along + pole.normalized * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
            first.rotation = Quaternion.FromToRotation(second.position - first.position, knee) * first.rotation;
            second.rotation = Quaternion.FromToRotation(end.position - second.position,
                first.position + axis * reach - second.position) * second.rotation;
        }
    }
}
#endif

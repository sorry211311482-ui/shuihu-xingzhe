#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using UnityEngine;
using Xingzhe.Progression;

namespace Xingzhe.Arena
{
    // A removable overlay on the authored upper-body pose. Combat and gait own the base pose.
    public sealed class WuSongVitalPose
    {
        readonly Transform actor, chest, head;
        readonly Arm left, right;
        readonly bool bound;
        Quaternion chestPose, headPose;
        float breath, fatigue, cycle, movementGain = 1;
        bool applied;

        public WuSongVitalPose(Transform actor)
        {
            this.actor = actor;
            var bones = new Dictionary<string, Transform>();
            foreach (var bone in actor.GetComponentsInChildren<Transform>(true))
                bones[bone.name.Substring(bone.name.LastIndexOf(':') + 1)] = bone;

            Transform Find(string name) => bones.TryGetValue(name, out var bone) ? bone : null;
            chest = Find("Spine2");
            head = Find("Head");
            left = new Arm(Find("LeftShoulder"), Find("LeftArm"), Find("LeftForeArm"), Find("LeftHand"));
            right = new Arm(Find("RightShoulder"), Find("RightArm"), Find("RightForeArm"), Find("RightHand"));
            bound = chest && head && left.Bound && right.Bound;
        }

        public void RestorePose()
        {
            if (!applied) return;
            applied = false;
            if (chest) chest.localRotation = chestPose;
            if (head) head.localRotation = headPose;
            left.Restore();
            right.Restore();
        }

        public void Reset()
        {
            RestorePose();
            breath = fatigue = cycle = 0;
            movementGain = 1;
        }

        public void Sample(Highway road, bool moving, float seconds)
        {
            if (!bound) return;
            if (road.State() != FighterState.Idle || road.Journey.Finished)
            {
                Reset();
                return;
            }

            RestorePose();
            float dt = Mathf.Clamp(seconds, 0, .1f);
            // Match the red low-health cue in StateInk and the equipped move cost used by RoadStatus.
            bool lowHealth = road.Hp * 4 <= road.Journey.MaxHp;
            bool exhausted = road.Energy < road.Journey.Technique(1).Cost;
            breath = Mathf.MoveTowards(breath, lowHealth ? 1 : 0, dt * (lowHealth ? 4.5f : 2.6f));
            fatigue = Mathf.MoveTowards(fatigue, exhausted ? 1 : 0, dt * (exhausted ? 7.5f : 2f));
            movementGain = Mathf.MoveTowards(movementGain, moving ? .38f : 1, dt * 4);
            cycle = breath > 0 ? Mathf.Repeat(cycle + dt * 1.12f, 1) : 0;
            if (breath == 0 && fatigue == 0) return;

            float inhale = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .31f, cycle))
                * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.31f, 1, cycle)));
            float breathing = breath * movementGain;
            float tired = fatigue * movementGain;
            float pitch = 13 * tired + breathing * (2 - 7 * inhale);
            float droop = 12 * tired + breathing * (1.4f - 4 * inhale);

            chestPose = chest.localRotation;
            headPose = head.localRotation;
            left.Capture();
            right.Capture();
            applied = true;

            ShapeShoulders(1);
            float reach = 1;
            if (!GripsReachable())
            {
                // Back off the shoulder motion when the authored pose already extends the arms.
                float min = 0, max = 1;
                for (int step = 0; step < 6; step++)
                {
                    float mid = (min + max) * .5f;
                    ShapeShoulders(mid);
                    if (GripsReachable()) min = mid;
                    else max = mid;
                }
                reach = min;
                ShapeShoulders(reach);
            }
            if (reach > 0)
            {
                left.HoldGrip(actor.forward - actor.right);
                right.HoldGrip(actor.forward + actor.right);
            }
            head.rotation = Quaternion.AngleAxis(9 * tired + breathing * (2.5f - 4.2f * inhale), actor.right)
                * head.rotation;

            bool GripsReachable() => left.CanHoldGrip() && right.CanHoldGrip();

            void ShapeShoulders(float amount)
            {
                chest.localRotation = chestPose;
                chest.rotation = Quaternion.AngleAxis(pitch * amount, actor.right) * chest.rotation;
                left.Roll(droop * amount, actor.forward);
                right.Roll(-droop * amount, actor.forward);
            }
        }

        sealed class Arm
        {
            readonly Transform shoulder, upper, elbow, hand;
            Quaternion shoulderPose, upperPose, elbowPose, handPose, gripRotation;
            Vector3 grip, oldElbow;
            float upperLength, foreLength;

            public Arm(Transform shoulder, Transform upper, Transform elbow, Transform hand)
            {
                this.shoulder = shoulder;
                this.upper = upper;
                this.elbow = elbow;
                this.hand = hand;
            }

            public bool Bound => shoulder && upper && elbow && hand;

            public void Capture()
            {
                shoulderPose = shoulder.localRotation;
                upperPose = upper.localRotation;
                elbowPose = elbow.localRotation;
                handPose = hand.localRotation;
                grip = hand.position;
                gripRotation = hand.rotation;
                oldElbow = elbow.position;
                upperLength = Vector3.Distance(upper.position, oldElbow);
                foreLength = Vector3.Distance(oldElbow, grip);
            }

            public void Restore()
            {
                if (shoulder) shoulder.localRotation = shoulderPose;
                if (upper) upper.localRotation = upperPose;
                if (elbow) elbow.localRotation = elbowPose;
                if (hand) hand.localRotation = handPose;
            }

            public void Roll(float angle, Vector3 axis)
            {
                shoulder.localRotation = shoulderPose;
                shoulder.rotation = Quaternion.AngleAxis(angle, axis) * shoulder.rotation;
            }

            public bool CanHoldGrip()
            {
                float distance = Vector3.Distance(upper.position, grip);
                return distance > Mathf.Max(.001f, Mathf.Abs(upperLength - foreLength))
                    && distance <= upperLength + foreLength;
            }

            public void HoldGrip(Vector3 fallbackBend)
            {
                var offset = grip - upper.position;
                float distance = offset.magnitude;
                var axis = offset / distance;
                var bend = Vector3.ProjectOnPlane(oldElbow - upper.position, axis);
                if (bend.sqrMagnitude < .000001f)
                    bend = Vector3.ProjectOnPlane(fallbackBend, axis);
                float reachAlong = (distance * distance + upperLength * upperLength - foreLength * foreLength)
                    / (2 * distance);
                float reachOut = Mathf.Sqrt(Mathf.Max(0, upperLength * upperLength - reachAlong * reachAlong));
                var bendTo = axis * reachAlong + bend.normalized * reachOut;
                upper.rotation = Quaternion.FromToRotation(elbow.position - upper.position, bendTo) * upper.rotation;
                elbow.rotation = Quaternion.FromToRotation(hand.position - elbow.position, grip - elbow.position)
                    * elbow.rotation;
                hand.rotation = gripRotation;
            }
        }
    }
}
#endif

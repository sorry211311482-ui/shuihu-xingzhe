#if UNITY_5_3_OR_NEWER
using UnityEngine;
using Xingzhe.Progression;

namespace Xingzhe.Arena
{
    public sealed partial class HighwayView
    {
        // The scene owns this source. With no source, the existing road gait and calm posture apply.
        public IRoadCharacterEnvironment CharacterEnvironment { get; set; }

        RoadCharacterAnimation heroAnimation;
        WuSongVitalPose heroVitals;
        RoadCharacterAnimation[] opponentAnimation;
        RoadFootfallEffects footfalls;
        RoadWeather roadWeather;
        float animationSeconds;

        // Remove the previous overlay before WuSongStride and the action poses sample this frame.
        void Update() => heroVitals?.RestorePose();

        void BindCharacterAnimation()
        {
            footfalls = new RoadFootfallEffects(transform);
            heroAnimation = Attach(d.Hero);
            heroVitals = new WuSongVitalPose(d.Hero);
            opponentAnimation = System.Array.ConvertAll(Men, Attach);
        }

        RoadCharacterAnimation Attach(Transform actor)
        {
            var animation = actor.GetComponent<RoadCharacterAnimation>();
            if (!animation) animation = actor.gameObject.AddComponent<RoadCharacterAnimation>();
            animation.Footfall += footfalls.Emit;
            return animation;
        }

        void ResetCharacterAnimation(bool onRoad)
        {
            heroVitals?.Reset();
            if (heroAnimation) Reset(heroAnimation);
            if (opponentAnimation != null)
                foreach (var animation in opponentAnimation)
                    if (animation) Reset(animation);
            footfalls?.Clear();

            void Reset(RoadCharacterAnimation animation)
            {
                animation.ResetMotion();
                animation.BindGait(onRoad);
            }
        }

        void ReleaseCharacterAnimation()
        {
            if (footfalls == null) return;
            if (heroAnimation) heroAnimation.Footfall -= footfalls.Emit;
            foreach (var animation in opponentAnimation)
                if (animation) animation.Footfall -= footfalls.Emit;
            footfalls.Dispose();
        }

        void SampleHeroEnvironment(RoadMove move, bool gait)
        {
            roadWeather = CharacterEnvironment?.ReadWeather() ?? default;
            animationSeconds = BagOpen || h.Freeze > 0 ? 0 : Time.deltaTime;
            var freedom = RoadPoseFreedom.ActionLocked;
            if (move == RoadMove.Ready && !h.Journey.Finished)
                freedom = h.Active ? RoadPoseFreedom.CombatReady : h.Journey.Staff ? RoadPoseFreedom.TwoHanded
                    : h.Journey.Blade ? RoadPoseFreedom.OneHanded : RoadPoseFreedom.Relaxed;
            heroVitals.Sample(h, gait, animationSeconds);
            heroAnimation.Sample(roadWeather, CharacterEnvironment, freedom, animationSeconds);
        }

        void SampleFoeEnvironment(int slot, Highway.Foe foe)
        {
            var freedom = foe.Stun > 0 || foe.Tell > 0 || foe.Strike > 0 || foe.Recover > 0
                ? RoadPoseFreedom.ActionLocked
                : h.Active ? RoadPoseFreedom.CombatReady : RoadPoseFreedom.OneHanded;
            opponentAnimation[slot].Sample(roadWeather, CharacterEnvironment, freedom, animationSeconds);
        }
    }
}
#endif

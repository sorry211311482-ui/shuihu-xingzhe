using System;

namespace Xingzhe.Presentation
{
    /// <summary>Camera-local displacement in metres and a vertical FOV offset in degrees.</summary>
    public sealed class CameraImpulse
    {
        public const float MaxShake = 0.085f;
        public const float MaxFov = 4f;
        public const float Duration = 0.22f;
        private float _strength;
        private int _lastFreeze;
        private double _time;

        public float Shake => MaxShake * _strength;
        public float Fov => MaxFov * _strength;
        public float X => Shake * (float)Math.Cos(122 * _time);
        public float Y => Shake * (float)Math.Sin(122 * _time);

        public void OnCue(CombatCueEvent cue)
        {
            switch (cue.Type)
            {
                case CombatCueType.HeavyHit: Peak(0.65f); break;
                case CombatCueType.VatBroken: Peak(0.55f); break;
                case CombatCueType.FirstKick: Peak(0.45f); break;
                case CombatCueType.SecondKick:
                case CombatCueType.FinalExecution: Peak(1f); break;
                case CombatCueType.PillarStun:
                case CombatCueType.Execution: Peak(0.8f); break;
                default: Peak(FreezeStrength(cue.HitstopFrames)); break;
            }
        }

        // A frozen clock sampled across multiple rendered frames causes a single impulse.
        public void ObserveHitstop(int frames)
        {
            if (frames > _lastFreeze)
                Peak(FreezeStrength(frames));
            _lastFreeze = Math.Max(0, frames);
        }

        private static float FreezeStrength(int frames) => Math.Min(1f, frames * 0.075f);

        private void Peak(float strength)
        {
            if (strength <= 0f)
                return;
            _strength = Math.Max(_strength, Math.Min(1f, strength));
        }

        public void Tick(float seconds)
        {
            if (!(seconds > 0f) || float.IsInfinity(seconds))
                return;
            _time += seconds;
            _strength = Math.Max(0f, _strength - seconds / Duration);
            if (_strength == 0f)
                _time = 0;
        }

        public void Reset()
        {
            _strength = 0;
            _time = 0;
            _lastFreeze = 0;
        }
    }
}

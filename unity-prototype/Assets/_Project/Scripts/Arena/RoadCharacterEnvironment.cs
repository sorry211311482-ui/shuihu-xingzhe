#if UNITY_5_3_OR_NEWER
using System;
using UnityEngine;

namespace Xingzhe.Arena
{
    public enum RoadSurface { Unspecified, Firm, Mud, Puddle, Leaves }

    public readonly struct RoadWeather
    {
        // Horizontal world-space direction of travel, scaled by the supplied 0–1 wind strength.
        public readonly Vector3 Wind;
        public readonly float Rain, Wetness;

        public RoadWeather(Vector3 windDirection, float windStrength, float rain, float wetness = 0)
        {
            windDirection.y = 0;
            Wind = windDirection.normalized * Mathf.Clamp01(windStrength);
            Rain = Mathf.Clamp01(rain);
            Wetness = Mathf.Clamp01(wetness);
        }
    }

    public readonly struct RoadGround
    {
        public readonly Vector3 Point, Normal;
        public readonly RoadSurface Surface;

        public RoadGround(Vector3 point, Vector3 normal, RoadSurface surface)
        {
            Point = point;
            Normal = normal.normalized;
            Surface = surface;
        }
    }

    public interface IRoadCharacterEnvironment
    {
        RoadWeather ReadWeather();
        // Query vertically at worldSole.x/z. Supply the walkable surface under this foot.
        bool TryReadGround(Vector3 worldSole, out RoadGround ground);
    }

    public sealed class RoadCharacterEnvironmentAdapter : IRoadCharacterEnvironment
    {
        readonly Func<RoadWeather> weather;
        readonly Func<Vector3, RoadGround?> ground;

        public RoadCharacterEnvironmentAdapter(Func<RoadWeather> weather = null, Func<Vector3, RoadGround?> ground = null)
        {
            this.weather = weather;
            this.ground = ground;
        }

        public RoadWeather ReadWeather() => weather?.Invoke() ?? default;

        public bool TryReadGround(Vector3 worldSole, out RoadGround sample)
        {
            var result = ground?.Invoke(worldSole);
            sample = result.GetValueOrDefault();
            return result.HasValue;
        }
    }
}
#endif

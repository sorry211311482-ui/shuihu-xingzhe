using UnityEngine;

namespace Xingzhe.RoadEnvironment
{
    public enum RoadWeatherPreset { Cycle, Clear, Dusk, RainNight }
    public enum RoadQuality { Performance, Balanced, High }

    public readonly struct RoadClimate
    {
        public const float CycleSeconds = 600f;
        public const float StartTime = .44f;
        public readonly float Rain;
        public readonly float Daylight;
        public readonly float Twilight;
        public readonly Vector3 Sun;
        public readonly Vector2 Wind;

        RoadClimate(float rain, float daylight, float twilight, Vector3 sun, Vector2 wind)
        {
            Rain = rain;
            Daylight = daylight;
            Twilight = twilight;
            Sun = sun;
            Wind = wind;
        }

        public static float PresetTime(RoadWeatherPreset weather) => weather switch
        {
            RoadWeatherPreset.Clear => StartTime,
            RoadWeatherPreset.Dusk => .742f,
            RoadWeatherPreset.RainNight => .93f,
            _ => StartTime
        };

        public static RoadClimate Sample(float phase, RoadWeatherPreset weather)
        {
            phase = Mathf.Repeat(phase, 1f);
            float elevation = Mathf.Sin((phase - .25f) * 2f * Mathf.PI) * .82f;
            float angle = -.13f + .52f * Mathf.Sin((phase - .5f) * 2f * Mathf.PI);
            float horizontal = Mathf.Sqrt(1f - elevation * elevation);
            var sun = new Vector3(Mathf.Sin(angle) * horizontal, elevation, Mathf.Cos(angle) * horizontal);
            float daylight = Smooth(-.13f, .27f, elevation);
            float twilight = 1f - Smooth(.013f, .37f, Mathf.Abs(elevation));
            float front = Mathf.Repeat(phase - .78f, 1f);
            float rain = Smooth(0, .12f, front) * (1f - Smooth(.31f, .47f, front));
            if (weather != RoadWeatherPreset.Cycle)
                rain = weather == RoadWeatherPreset.RainNight ? 1f : 0f;

            float heading = .57f + .42f * Mathf.Sin(phase * 2f * Mathf.PI) + rain * .8f;
            var wind = new Vector2(Mathf.Cos(heading), Mathf.Sin(heading)) * (.65f + rain * 1.05f);
            return new RoadClimate(rain, daylight, twilight, sun, wind);
        }

        public static RoadClimate Blend(RoadClimate from, RoadClimate to, float t) =>
            new RoadClimate(Mathf.Lerp(from.Rain, to.Rain, t), Mathf.Lerp(from.Daylight, to.Daylight, t),
                Mathf.Lerp(from.Twilight, to.Twilight, t), Vector3.Slerp(from.Sun, to.Sun, t),
                Vector2.Lerp(from.Wind, to.Wind, t));

        public static float WetnessAfter(float wetness, float rain, float seconds) =>
            Mathf.MoveTowards(wetness, rain, seconds * (rain > wetness ? .31f : .022f));

        static float Smooth(float min, float max, float value)
        {
            float t = Mathf.InverseLerp(min, max, value);
            return t * t * (3f - 2f * t);
        }
    }
}

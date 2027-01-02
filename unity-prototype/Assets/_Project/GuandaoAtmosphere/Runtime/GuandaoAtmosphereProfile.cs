using System;
using UnityEngine;

namespace Xingzhe.GuandaoAtmosphere
{
    public enum GuandaoAtmosphereQuality { Off, Low, High, Balanced }

    [CreateAssetMenu(menuName = "Xingzhe/Guandao Atmosphere Profile")]
    public sealed class GuandaoAtmosphereProfile : ScriptableObject
    {
        [Serializable]
        public struct LightKey
        {
            public float pitch;
            public float yaw;
            public Color sunlight;
            public float intensity;
            public Color ambientSky;
            public Color ambientHorizon;
            public Color ambientGround;
            public Color haze;
            public Color zenith;
            public Color horizon;
            public float fogScale;
        }

        public Shader atmosphereShader;
        public LightKey night;
        public LightKey dawn;
        public LightKey day;
        public LightKey dusk;

        [Header("Route-local warm lights")]
        public Vector3 innLamp = new Vector3(-5.5f, 2.4f, 36.6f);
        public Vector3 yardLamp = new Vector3(5.3f, 2.7f, 56.8f);
        [Min(1f)] public float lampRange = 10f;

        public readonly struct Weather
        {
            public readonly LightKey Light;
            public readonly float Rain, Darkness, FogNear, FogCap, Beam, RainGain, Lamp;

            public Weather(LightKey light, float rain, float darkness, bool combat)
            {
                Light = light;
                Rain = rain;
                Darkness = darkness;
                FogNear = combat ? 8.5f : 2.1f;
                FogCap = combat ? .22f : .56f;
                Beam = (1f - rain) * (1f - darkness) * (combat ? .16f : 1f);
                RainGain = combat ? .48f : 1f;
                Lamp = Mathf.Clamp01(darkness * .82f + rain * .42f);
            }
        }

        public Weather Evaluate(float hour, float rain, bool combat)
        {
            hour = float.IsFinite(hour) ? Mathf.Repeat(hour, 24f) : 13f;
            rain = float.IsFinite(rain) ? Mathf.Clamp01(rain) : 0f;
            float darkness = 1f - Smooth(4.5f, 7.5f, hour) + Smooth(17.4f, 21f, hour);
            LightKey light;
            if (hour < 6f)
                light = Blend(night, dawn, Smooth(4.5f, 6f, hour));
            else if (hour < 12f)
                light = Blend(dawn, day, Smooth(6f, 11f, hour));
            else if (hour < 18f)
                light = Blend(day, dusk, Smooth(14f, 18f, hour));
            else
                light = Blend(dusk, night, Smooth(18f, 22f, hour));

            light.sunlight = Color.Lerp(light.sunlight, new Color(.68f, .77f, .95f), rain * .76f);
            light.intensity *= Mathf.Lerp(1f, .62f, rain);
            light.ambientSky = Color.Lerp(light.ambientSky, new Color(.32f, .41f, .55f), rain * .42f);
            light.ambientHorizon = Color.Lerp(light.ambientHorizon, new Color(.24f, .30f, .39f), rain * .55f);
            light.ambientGround = Color.Lerp(light.ambientGround, new Color(.20f, .24f, .30f), rain * .4f);
            light.zenith = Color.Lerp(light.zenith, new Color(.10f, .14f, .22f), rain * .52f);
            light.horizon = Color.Lerp(light.horizon, new Color(.31f, .38f, .49f), rain * .54f);
            light.haze = Color.Lerp(light.haze, new Color(.29f, .35f, .44f), rain * .65f);
            light.fogScale *= 1f + .28f * rain;

            if (combat)
            {
                light.intensity = Mathf.Max(light.intensity, .55f);
                light.ambientSky = Floor(light.ambientSky, new Color(.46f, .49f, .57f));
                light.ambientHorizon = Floor(light.ambientHorizon, new Color(.38f, .39f, .45f));
                light.ambientGround = Floor(light.ambientGround, new Color(.29f, .29f, .32f));
                light.fogScale = Mathf.Min(light.fogScale, .47f);
            }

            return new Weather(light, rain, darkness, combat);
        }

        static float Smooth(float start, float end, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

        static Color Floor(Color value, Color minimum) =>
            new Color(Mathf.Max(value.r, minimum.r), Mathf.Max(value.g, minimum.g), Mathf.Max(value.b, minimum.b));

        static LightKey Blend(LightKey from, LightKey to, float t) => new LightKey
        {
            pitch = Mathf.LerpAngle(from.pitch, to.pitch, t),
            yaw = Mathf.LerpAngle(from.yaw, to.yaw, t),
            sunlight = Color.Lerp(from.sunlight, to.sunlight, t),
            intensity = Mathf.Lerp(from.intensity, to.intensity, t),
            ambientSky = Color.Lerp(from.ambientSky, to.ambientSky, t),
            ambientHorizon = Color.Lerp(from.ambientHorizon, to.ambientHorizon, t),
            ambientGround = Color.Lerp(from.ambientGround, to.ambientGround, t),
            haze = Color.Lerp(from.haze, to.haze, t),
            zenith = Color.Lerp(from.zenith, to.zenith, t),
            horizon = Color.Lerp(from.horizon, to.horizon, t),
            fogScale = Mathf.Lerp(from.fogScale, to.fogScale, t)
        };
    }
}

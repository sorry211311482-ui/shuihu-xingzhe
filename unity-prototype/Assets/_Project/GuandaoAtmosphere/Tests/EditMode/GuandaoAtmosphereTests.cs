using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Xingzhe.GuandaoAtmosphere
{
    public sealed class GuandaoAtmosphereTests
    {
        const string ProfilePath = "Assets/_Project/GuandaoAtmosphere/Config/SongfengPost.asset";
        GuandaoAtmosphereProfile profile;

        [SetUp]
        public void ReadProfile()
        {
            profile = AssetDatabase.LoadAssetAtPath<GuandaoAtmosphereProfile>(ProfilePath);
            Assert.That(profile, Is.Not.Null);
        }

        [Test]
        public void AllQualityPassesAreImported()
        {
            var shader = profile.atmosphereShader;
            Assert.That(shader, Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
            using var material = new TemporaryMaterial(shader);
            Assert.That(material.Value.FindPass("High"), Is.EqualTo(0));
            Assert.That(material.Value.FindPass("Low"), Is.EqualTo(1));
            Assert.That(material.Value.FindPass("Balanced"), Is.EqualTo(2));
        }

        [TestCase(-1f, 23f)]
        [TestCase(24f, 0f)]
        [TestCase(43f, 19f)]
        public void WeatherWrapsAtMidnight(float hour, float canonical)
        {
            var current = profile.Evaluate(hour, .6f, false);
            var expected = profile.Evaluate(canonical, .6f, false);
            Assert.That(current.Light.zenith, Is.EqualTo(expected.Light.zenith));
            Assert.That(current.Light.intensity, Is.EqualTo(expected.Light.intensity));
            Assert.That(current.Darkness, Is.EqualTo(expected.Darkness));
        }

        [TestCase(0f)]
        [TestCase(6f)]
        [TestCase(12f)]
        [TestCase(18f)]
        public void LightBlendsContinuouslyAcrossKeyHours(float boundary)
        {
            var before = profile.Evaluate(boundary - .01f, .35f, false);
            var after = profile.Evaluate(boundary + .01f, .35f, false);
            Assert.That(Mathf.Abs(before.Light.intensity - after.Light.intensity), Is.LessThan(.01f));
            Assert.That(Mathf.Abs(before.Light.horizon.r - after.Light.horizon.r), Is.LessThan(.01f));
        }

        [Test]
        public void RainNightRespondsAcrossLightingCloudMistAndLamps()
        {
            var day = profile.Evaluate(13f, 0f, false);
            var dusk = profile.Evaluate(17.75f, 0f, false);
            var clearNight = profile.Evaluate(22.5f, 0f, false);
            var rainNight = profile.Evaluate(22.5f, 1f, false);
            Assert.That(dusk.Light.pitch, Is.LessThan(day.Light.pitch));
            Assert.That(dusk.Light.sunlight.b, Is.LessThan(day.Light.sunlight.b));
            Assert.That(rainNight.Darkness, Is.GreaterThan(dusk.Darkness));
            Assert.That(rainNight.Light.intensity, Is.LessThan(clearNight.Light.intensity));
            Assert.That(rainNight.Light.fogScale, Is.GreaterThan(clearNight.Light.fogScale));
            Assert.That(rainNight.Lamp, Is.GreaterThan(clearNight.Lamp));
            Assert.That(rainNight.Beam, Is.Zero);
        }

        [Test]
        public void CombatProtectsNearFieldAndKeepsADirectionalAndAmbientFloor()
        {
            var rain = profile.Evaluate(22.5f, 1f, false);
            var fight = profile.Evaluate(22.5f, 1f, true);
            var sunny = profile.Evaluate(16f, 0f, false);
            var sunnyFight = profile.Evaluate(16f, 0f, true);
            Assert.That(fight.FogNear, Is.GreaterThan(rain.FogNear));
            Assert.That(fight.FogCap, Is.LessThan(rain.FogCap));
            Assert.That(fight.RainGain, Is.LessThan(rain.RainGain));
            Assert.That(sunnyFight.Beam, Is.LessThan(sunny.Beam));
            Assert.That(fight.Light.intensity, Is.GreaterThan(rain.Light.intensity));
            Assert.That(fight.Light.ambientSky.r, Is.GreaterThan(rain.Light.ambientSky.r));
        }

        [Test]
        public void NonFiniteAndOutOfRangeSourceValuesHaveSafeFallbacks()
        {
            Assert.That(profile.Evaluate(float.NaN, float.PositiveInfinity, false).Light.intensity,
                Is.EqualTo(profile.Evaluate(13f, 0f, false).Light.intensity));
            Assert.That(profile.Evaluate(8f, -3f, false).Rain, Is.Zero);
            Assert.That(profile.Evaluate(8f, 2f, false).Rain, Is.EqualTo(1f));
        }

        sealed class TemporaryMaterial : System.IDisposable
        {
            public readonly Material Value;
            public TemporaryMaterial(Shader shader) => Value = new Material(shader);
            public void Dispose() => Object.DestroyImmediate(Value);
        }
    }
}

using NUnit.Framework;
using UnityEngine;
using Xingzhe.RoadEnvironment;

public sealed class RoadClimateTests
{
    [Test]
    public void WeatherAndSunAreContinuousAcrossMidnight()
    {
        var before = RoadClimate.Sample(.99999f, RoadWeatherPreset.Cycle);
        var after = RoadClimate.Sample(.00001f, RoadWeatherPreset.Cycle);
        Assert.That(Vector3.Distance(before.Sun, after.Sun), Is.LessThan(.002f));
        Assert.That(Vector2.Distance(before.Wind, after.Wind), Is.LessThan(.002f));
        Assert.That(before.Rain, Is.EqualTo(after.Rain).Within(.002f));
        Assert.That(before.Daylight, Is.EqualTo(after.Daylight).Within(.002f));
    }

    [Test]
    public void WetnessBuildsInRainAndPersistsDuringClearWeather()
    {
        float wet = RoadClimate.WetnessAfter(0, 1, 2);
        Assert.That(wet, Is.EqualTo(.62f).Within(.001f));
        Assert.That(RoadClimate.WetnessAfter(wet, 0, 2), Is.EqualTo(.576f).Within(.001f));
    }

    [Test]
    public void RainNightIsDarkAndWindierWithIntermediateWeatherDuringBlend()
    {
        var clear = RoadClimate.Sample(RoadClimate.PresetTime(RoadWeatherPreset.Clear), RoadWeatherPreset.Clear);
        var dusk = RoadClimate.Sample(RoadClimate.PresetTime(RoadWeatherPreset.Dusk), RoadWeatherPreset.Dusk);
        var rain = RoadClimate.Sample(RoadClimate.PresetTime(RoadWeatherPreset.RainNight), RoadWeatherPreset.RainNight);
        var half = RoadClimate.Blend(clear, rain, .5f);
        Assert.That(clear.Daylight, Is.GreaterThan(dusk.Daylight));
        Assert.That(dusk.Twilight, Is.GreaterThan(.75f));
        Assert.That(rain.Rain, Is.EqualTo(1f));
        Assert.That(rain.Wind.magnitude, Is.GreaterThan(clear.Wind.magnitude));
        Assert.That(half.Rain, Is.EqualTo(.5f));
        Assert.That(half.Sun.magnitude, Is.EqualTo(1f).Within(.001f));
    }
}

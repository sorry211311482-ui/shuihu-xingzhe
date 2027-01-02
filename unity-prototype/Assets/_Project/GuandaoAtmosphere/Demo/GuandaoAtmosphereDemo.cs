using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using Xingzhe.Arena;
using Xingzhe.Progression;

namespace Xingzhe.GuandaoAtmosphere.Demo
{
    [DefaultExecutionOrder(150)]
    public sealed class GuandaoAtmosphereDemo : MonoBehaviour
    {
        public JingyanggangDriver driver;
        public Light sun;
        public GuandaoAtmosphereController atmosphere;

        // Only the standalone preview needs this read of a private baseline field.
        // The optional integration binds directly inside HighwayView.Begin.
        FieldInfo roadGame;
        RoadWeather presetWeather;
        IRoadCharacterEnvironment previewSource;

        public Highway Game => roadGame?.GetValue(driver.Route) as Highway;
        public Camera View => driver.View.GetComponent<Camera>();
        public IRoadCharacterEnvironment WeatherSource => driver.Route.CharacterEnvironment ?? previewSource;

        void Start()
        {
            roadGame = typeof(HighwayView).GetField("h", BindingFlags.NonPublic | BindingFlags.Instance);
            if (Game == null)
                throw new InvalidOperationException("Generate this scene with the existing Preview Highway command.");

            // Start this preview on the inn checkpoint through the existing route methods.
            Game.Journey.Secure(0);
            Game.Retry();
            driver.Route.ResetActors();
            // Supply preview weather to the scene layer without taking ownership of the character input.
            previewSource = new RoadCharacterEnvironmentAdapter(() => presetWeather);
            atmosphere.Bind(View, () => Game is { Active: true, Hp: > 0 }, ReadWeather);
            SetPreset(1);

            string output = GuandaoAtmosphereCapture.OutputArgument();
            if (!string.IsNullOrEmpty(output))
            {
                enabled = false;
                var capture = gameObject.AddComponent<GuandaoAtmosphereCapture>();
                capture.StartCapture(this, output);
            }
        }

        public void SetPreset(int preset)
        {
            presetWeather = preset == 2
                ? new RoadWeather(new Vector3(-.8f, 0f, .6f), .68f, .92f, 1f)
                : default;
            atmosphere.SetTimeOfDay(preset == 0 ? 13f : preset == 2 ? 22.5f : 17.75f);
        }

        (float Rain, float Wetness, Vector3 Wind)? ReadWeather()
        {
            var source = WeatherSource;
            if (source == null) return null;
            RoadWeather weather = source.ReadWeather();
            return (weather.Rain, weather.Wetness, weather.Wind);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f1Key.wasPressedThisFrame) SetPreset(0);
            if (keyboard.f2Key.wasPressedThisFrame) SetPreset(1);
            if (keyboard.f3Key.wasPressedThisFrame) SetPreset(2);
            if (keyboard.f4Key.wasPressedThisFrame)
                atmosphere.Quality = atmosphere.Quality == GuandaoAtmosphereQuality.High ? GuandaoAtmosphereQuality.Low :
                    atmosphere.Quality == GuandaoAtmosphereQuality.Low ? GuandaoAtmosphereQuality.Off :
                    GuandaoAtmosphereQuality.High;
        }
    }
}

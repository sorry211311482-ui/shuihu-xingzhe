using System;
using UnityEngine;
using UnityEngine.Rendering;
using Xingzhe.GuandaoAtmosphere;
using Xingzhe.Arena;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Xingzhe.RoadEnvironment
{
    [DefaultExecutionOrder(1100)]
    [DisallowMultipleComponent]
    public sealed class RoadEnvironmentController : MonoBehaviour, IRoadCharacterEnvironment
    {
        const float BlendSeconds = 2.6f;
        static readonly string[] WeatherNames = { "自动昼夜", "晴天", "黄昏", "雨夜" };
        static readonly string[] QualityNames = { "性能", "均衡", "高画质" };
        static readonly int ClockId = Shader.PropertyToID("_RoadClock");
        static readonly int WindId = Shader.PropertyToID("_RoadWind");
        static readonly int HeroId = Shader.PropertyToID("_RoadHero");
        static readonly int WetnessId = Shader.PropertyToID("_RoadWetness");
        static readonly int RainId = Shader.PropertyToID("_RoadRain");
        static readonly int CombatId = Shader.PropertyToID("_RoadCombat");
        static readonly int QualityId = Shader.PropertyToID("_RoadQuality");

        [SerializeField] HighwayView road;
        [SerializeField] Camera lens;
        [SerializeField] Light sun;
        [SerializeField] GuandaoAtmosphereProfile profile;
        GuandaoAtmosphereController atmosphere;
        RoadLanternSurface lantern;
        float originalShadowDistance;
        RoadPost post;
        RoadLandscape landscape;
        RoadCharacterAnimation heroAnimation;
        RoadWeatherPreset weather = RoadWeatherPreset.Cycle;
        RoadQuality quality = RoadQuality.Balanced;
        RoadClimate climate;
        RoadClimate changeFrom;
        float phase = RoadClimate.StartTime;
        float visualHour = RoadClimate.StartTime * 24f;
        float previousHour;
        float progress = 1f;
        float wetness;
        float clock;
        float calm;
        float hintUntil;
        bool enabledEffects;
        GUIStyle hintStyle;

        public RoadWeatherPreset Weather => weather;
        public RoadQuality Quality => quality;
        public RoadClimate Climate => climate;
        public float WorldTime => phase;
        public float Wetness => wetness;
        public float VisualHour => visualHour;
        public bool CombatVisibility { get; private set; }
        public int FootprintsCreated => landscape?.FootprintsCreated ?? 0;

        public void Configure(HighwayView view, Camera camera, Light directionalLight, GuandaoAtmosphereProfile settings)
        {
            road = view;
            lens = camera;
            sun = directionalLight;
            profile = settings;
        }

        void Awake()
        {
            climate = RoadClimate.Sample(phase, weather);
            hintUntil = 6f;
        }

        void Update()
        {
            if (!road || !lens || !road.EnvironmentHero) return;
            if (!enabledEffects)
            {
                try { StartEffects(); }
                catch (InvalidOperationException error)
                {
                    Debug.LogError(error.Message, this);
                    enabled = false;
                    return;
                }
            }

            ReadControls();
            float delta = Time.unscaledDeltaTime;
            clock += delta;
            if (weather == RoadWeatherPreset.Cycle)
                phase = Mathf.Repeat(phase + delta / RoadClimate.CycleSeconds, 1f);
            progress = Mathf.Min(1f, progress + delta / BlendSeconds);
            var target = RoadClimate.Sample(phase, weather);
            float blend = Mathf.SmoothStep(0, 1, progress);
            climate = progress < 1f ? RoadClimate.Blend(changeFrom, target, blend) : target;
            float hour = phase * 24f;
            visualHour = progress < 1f
                ? Mathf.Repeat(previousHour + Mathf.DeltaAngle(previousHour * 15f, hour * 15f) / 15f * blend, 24f)
                : hour;
            wetness = RoadClimate.WetnessAfter(wetness, climate.Rain, delta);
        }

        void LateUpdate()
        {
            if (!enabledEffects || !road.EnvironmentHero) return;
            var hero = road.EnvironmentHero;
            CombatVisibility = road.EnvironmentInCombat;
            calm = CombatVisibility ? 0f : Mathf.MoveTowards(calm, 1f, Time.unscaledDeltaTime * 1.5f);

            Shader.SetGlobalFloat(ClockId, clock);
            Shader.SetGlobalVector(WindId, new Vector4(climate.Wind.x, climate.Wind.y, 0, 0));
            Shader.SetGlobalVector(HeroId, hero.position);
            Shader.SetGlobalFloat(WetnessId, wetness);
            Shader.SetGlobalFloat(RainId, climate.Rain);
            Shader.SetGlobalFloat(CombatId, CombatVisibility ? 1 : 0);
            Shader.SetGlobalFloat(QualityId, (int)quality);

            atmosphere.Quality = quality switch
            {
                RoadQuality.Performance => GuandaoAtmosphereQuality.Low,
                RoadQuality.High => GuandaoAtmosphereQuality.High,
                _ => GuandaoAtmosphereQuality.Balanced
            };
            atmosphere.SetTimeOfDay(visualHour);
            QualitySettings.shadowDistance = quality == RoadQuality.Performance ? 42f : quality == RoadQuality.High ? 80f : 61f;
            landscape.UpdateScene(climate, quality);
            post.UpdateScene(quality, calm, climate.Rain);
        }

        public void SelectWeather(RoadWeatherPreset value, bool immediate = false)
        {
            if (weather == value && !immediate) return;
            changeFrom = climate;
            previousHour = visualHour;
            weather = value;
            if (value != RoadWeatherPreset.Cycle) phase = RoadClimate.PresetTime(value);
            progress = immediate ? 1f : 0f;
            if (immediate)
            {
                climate = RoadClimate.Sample(phase, weather);
                wetness = climate.Rain;
                visualHour = phase * 24f;
            }
        }

        public void SelectQuality(RoadQuality value) => quality = value;

        void StartEffects()
        {
            if (GraphicsSettings.currentRenderPipeline)
                throw new InvalidOperationException("Songfeng Post requires the Built-in Render Pipeline active in Highway 2.3.");
            if (!transform.Find("官道 · 松风驿/辙") || !transform.Find("官道 · 松风驿/Post"))
                throw new InvalidOperationException("Songfeng Post needs its source road and station from Highway 2.3.");
            if (!sun || !profile || !profile.atmosphereShader || !profile.atmosphereShader.isSupported)
                throw new InvalidOperationException("Songfeng Post requires the Guandao atmosphere profile and route light.");

            foreach (string name in new[] { "Mud", "Wind", "Rain", "Wildlife", "GroundMarks", "Lens", "Lantern" })
                RequireShader(name);
            landscape ??= new RoadLandscape(transform);
            lantern ??= new RoadLanternSurface(transform);
            post ??= new RoadPost(lens, sun);
            if (!atmosphere)
            {
                atmosphere = gameObject.AddComponent<GuandaoAtmosphereController>();
                atmosphere.Configure(profile, sun);
                atmosphere.UseWorldSurfaceEffects(lantern.SetGlow);
                atmosphere.Bind(lens, () => road.EnvironmentInCombat, ReadAtmosphereWeather);
            }
            atmosphere.enabled = true;
            originalShadowDistance = QualitySettings.shadowDistance;
            landscape.Enter();
            lantern.Enter();
            post.Enter();
            road.CharacterEnvironment = this;
            heroAnimation = road.EnvironmentHero.GetComponent<RoadCharacterAnimation>();
            if (heroAnimation) heroAnimation.Footfall += StampSole;
            enabledEffects = true;
        }

        void OnDisable()
        {
            if (!enabledEffects) return;
            if (heroAnimation) heroAnimation.Footfall -= StampSole;
            if (road && ReferenceEquals(road.CharacterEnvironment, this)) road.CharacterEnvironment = null;
            post.Exit();
            if (atmosphere) atmosphere.enabled = false;
            lantern.Exit();
            landscape.Exit();
            QualitySettings.shadowDistance = originalShadowDistance;
            enabledEffects = false;
        }

        void OnDestroy()
        {
            post?.Dispose();
            landscape?.Dispose();
            lantern?.Dispose();
        }

        (float Rain, float Wetness, Vector3 Wind)? ReadAtmosphereWeather()
        {
            var current = ReadWeather();
            return (current.Rain, current.Wetness, current.Wind);
        }

        public Xingzhe.Arena.RoadWeather ReadWeather() =>
            new Xingzhe.Arena.RoadWeather(new Vector3(climate.Wind.x, 0, climate.Wind.y),
                climate.Wind.magnitude / 1.7f, climate.Rain, wetness);

        public bool TryReadGround(Vector3 worldSole, out RoadGround ground)
        {
            ground = default;
            return landscape != null && landscape.TryReadGround(worldSole, wetness, out ground);
        }

        void StampSole(RoadFootfall step)
        {
            if (road.EnvironmentCanLeaveTracks) landscape.Stamp(step, road.EnvironmentHero.forward, wetness, clock);
        }

        void ReadControls()
        {
#if ENABLE_INPUT_SYSTEM
            var key = Keyboard.current;
            if (key == null) return;
            ApplyControls(key.f1Key.wasPressedThisFrame, key.f2Key.wasPressedThisFrame,
                key.f3Key.wasPressedThisFrame, key.f4Key.wasPressedThisFrame, key.f5Key.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
            ApplyControls(Input.GetKeyDown(KeyCode.F1), Input.GetKeyDown(KeyCode.F2),
                Input.GetKeyDown(KeyCode.F3), Input.GetKeyDown(KeyCode.F4), Input.GetKeyDown(KeyCode.F5));
#endif
        }

        void ApplyControls(bool clear, bool dusk, bool rain, bool cycle, bool nextQuality)
        {
            if (clear) SelectWeather(RoadWeatherPreset.Clear);
            if (dusk) SelectWeather(RoadWeatherPreset.Dusk);
            if (rain) SelectWeather(RoadWeatherPreset.RainNight);
            if (cycle) SelectWeather(RoadWeatherPreset.Cycle);
            if (nextQuality) SelectQuality((RoadQuality)(((int)quality + 1) % 3));
            if (clear || dusk || rain || cycle || nextQuality) hintUntil = clock + 4f;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !enabledEffects || CombatVisibility ||
                clock >= hintUntil || !road.EnvironmentFont) return;
            hintStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleRight,
                fontSize = 13,
                normal = { textColor = new Color(1f, .91f, .76f) },
                padding = new RectOffset(10, 10, 0, 0)
            };
            hintStyle.font = road.EnvironmentFont;
            var rectangle = new Rect(Screen.width - 510, Screen.height - 130, 494, 44);
            GUI.Box(rectangle, GUIContent.none);
            GUI.Label(rectangle,
                $"{WeatherNames[(int)weather]}  {Mathf.FloorToInt(visualHour):00}:{Mathf.FloorToInt(visualHour * 60f) % 60:00}  ·  {QualityNames[(int)quality]}\nF1 晴  F2 黄昏  F3 雨夜  F4 自动  F5 画质", hintStyle);
        }

        static Shader RequireShader(string resource)
        {
            var shader = Resources.Load<Shader>("RoadEnvironment/" + resource);
            if (!shader || !shader.isSupported)
                throw new InvalidOperationException("Missing or unsupported road shader " + resource);
            return shader;
        }

        internal static Material NewMaterial(string resource) =>
            new Material(RequireShader(resource)) { name = "Songfeng/" + resource };
    }
}

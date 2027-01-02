using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Xingzhe.GuandaoAtmosphere
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    [DisallowMultipleComponent]
    public sealed class GuandaoAtmosphereController : MonoBehaviour
    {
        [SerializeField] GuandaoAtmosphereProfile profile;
        [SerializeField] Light sun;
        [SerializeField] GuandaoAtmosphereQuality quality = GuandaoAtmosphereQuality.High;
        [SerializeField, Range(0, 24)] float hour = 17.75f;
        [SerializeField, Range(0, 1)] float rain;

        static readonly int CameraPosition = Shader.PropertyToID("_GuandaoCamera");
        static readonly int CameraForward = Shader.PropertyToID("_GuandaoForward");
        static readonly int CameraRight = Shader.PropertyToID("_GuandaoRight");
        static readonly int CameraUp = Shader.PropertyToID("_GuandaoUp");
        static readonly int Frustum = Shader.PropertyToID("_GuandaoFrustum");
        static readonly int SunDirection = Shader.PropertyToID("_GuandaoSunDirection");
        static readonly int SunTint = Shader.PropertyToID("_GuandaoSunTint");
        static readonly int FogTint = Shader.PropertyToID("_GuandaoFogTint");
        static readonly int Zenith = Shader.PropertyToID("_GuandaoZenith");
        static readonly int Horizon = Shader.PropertyToID("_GuandaoHorizon");
        static readonly int Air = Shader.PropertyToID("_GuandaoAir");
        static readonly int Conditions = Shader.PropertyToID("_GuandaoConditions");
        static readonly int Origin = Shader.PropertyToID("_GuandaoOrigin");
        static readonly int RouteRight = Shader.PropertyToID("_GuandaoRouteRight");
        static readonly int RouteForward = Shader.PropertyToID("_GuandaoRouteForward");
        static readonly int Wind = Shader.PropertyToID("_GuandaoWind");
        static readonly int VisualTime = Shader.PropertyToID("_GuandaoTime");

        Camera target;
        Func<bool> combatActive;
        Func<(float Rain, float Wetness, Vector3 Wind)?> readWeather;
        Material material;
        Action<float> updateLanternGlow;
        bool useWorldSurface;
        CommandBuffer commands;
        Light innLight, yardLight;
        SceneLighting previous;
        int pass = -1;
        bool rendering;

        public GuandaoAtmosphereQuality Quality
        {
            get => quality;
            set
            {
                if (quality == value) return;
                EndRender();
                quality = value;
            }
        }

        public void Configure(GuandaoAtmosphereProfile settings, Light directionalLight)
        {
            Release();
            profile = settings;
            sun = directionalLight;
        }

        // The route owns the camera and encounter state. The caller can bind again on retry.
        public void Bind(Camera view, Func<bool> isCombatActive,
            Func<(float Rain, float Wetness, Vector3 Wind)?> sampleWeather = null)
        {
            EndRender();
            target = view;
            combatActive = isCombatActive;
            readWeather = sampleWeather;
        }

        // Local hour is supplied by the scene owner. Weather comes from the bound source.
        public void SetTimeOfDay(float localHour) => hour = localHour;

        // Integrated scenery draws its own weathered mud and geometry rain.
        public void UseWorldSurfaceEffects(Action<float> lanternGlow)
        {
            useWorldSurface = true;
            updateLanternGlow = lanternGlow;
        }

        void OnEnable()
        {
            Camera.onPreCull += BeforeCamera;
            Camera.onPostRender += AfterCamera;
        }

        void OnDisable()
        {
            Camera.onPreCull -= BeforeCamera;
            Camera.onPostRender -= AfterCamera;
            Release();
        }

        void BeforeCamera(Camera camera)
        {
            if (camera != target) return;
            EndRender();
            if (quality == GuandaoAtmosphereQuality.Off || !profile || !sun ||
                sun.type != LightType.Directional || camera.orthographic ||
                GraphicsSettings.currentRenderPipeline != null || !PrepareResources())
                return;

            var sampled = readWeather?.Invoke();
            var weather = profile.Evaluate(hour, sampled?.Rain ?? rain, combatActive?.Invoke() == true);
            float sourceWetness = sampled?.Wetness ?? weather.Rain;
            float wetness = float.IsFinite(sourceWetness) ? Mathf.Clamp01(sourceWetness) : weather.Rain;
            Vector3 airFlow = sampled?.Wind ?? Vector3.zero;
            if (!float.IsFinite(airFlow.x) || !float.IsFinite(airFlow.z)) airFlow = Vector3.zero;
            airFlow.y = 0;
            airFlow = Vector3.ClampMagnitude(airFlow, 1);
            var light = weather.Light;
            previous = new SceneLighting(camera, sun);
            rendering = true;
            camera.depthTextureMode |= DepthTextureMode.Depth;
            // MSAA coverage can expose a sliver of the clear color along sky silhouettes.
            camera.backgroundColor = Color.Lerp(light.horizon, light.zenith, .43f);

            sun.transform.rotation = Quaternion.Euler(light.pitch, light.yaw, 0f);
            sun.color = light.sunlight;
            sun.intensity = light.intensity;
            sun.shadowStrength = previous.ShadowStrength * Mathf.Lerp(1f, .53f, weather.Rain);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = light.ambientSky;
            RenderSettings.ambientEquatorColor = light.ambientHorizon;
            RenderSettings.ambientGroundColor = light.ambientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = light.haze;
            // Preserve HighwayView's route-position fade as the input to the weather multiplier.
            RenderSettings.fogDensity = previous.FogDensity * light.fogScale;

            innLight.intensity = weather.Lamp * 1.45f;
            yardLight.intensity = weather.Lamp * 1.03f;
            innLight.enabled = weather.Lamp > .025f;
            yardLight.enabled = innLight.enabled;
            SetMaterial(camera, weather, Mathf.Max(weather.Rain, wetness), airFlow);

            updateLanternGlow?.Invoke(weather.Lamp);
            int nextPass = quality switch
            {
                GuandaoAtmosphereQuality.High => 0,
                GuandaoAtmosphereQuality.Balanced => 2,
                _ => 1
            };
            if (pass != nextPass)
            {
                commands.Clear();
                commands.SetRenderTarget(BuiltinRenderTextureType.CameraTarget,
                    RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
                commands.DrawProcedural(Matrix4x4.identity, material, nextPass, MeshTopology.Triangles, 3);
                pass = nextPass;
            }
            camera.AddCommandBuffer(CameraEvent.BeforeForwardAlpha, commands);
        }

        void SetMaterial(Camera camera, GuandaoAtmosphereProfile.Weather weather, float wetness, Vector3 airFlow)
        {
            var view = camera.transform;
            var projection = camera.projectionMatrix;
            material.SetVector(CameraPosition, view.position);
            material.SetVector(CameraForward, view.forward);
            material.SetVector(CameraRight, view.right / projection.m00);
            material.SetVector(CameraUp, view.up / projection.m11);
            material.SetVector(Frustum, new Vector4(projection.m02, projection.m12, 0, 0));
            material.SetVector(SunDirection, -sun.transform.forward);
            material.SetColor(SunTint, weather.Light.sunlight);
            material.SetColor(FogTint, weather.Light.haze);
            material.SetColor(Zenith, weather.Light.zenith);
            material.SetColor(Horizon, weather.Light.horizon);
            material.SetVector(Air, new Vector4(weather.FogNear, weather.FogCap, weather.Beam, weather.RainGain));
            material.SetVector(Conditions, new Vector4(weather.Rain, weather.Darkness, weather.Lamp, wetness));
            material.SetVector(Wind, new Vector4(airFlow.x, airFlow.z, Vector3.Dot(airFlow, view.right),
                useWorldSurface ? 1 : 0));
            material.SetVector(Origin, transform.position);
            material.SetVector(RouteRight, transform.right);
            material.SetVector(RouteForward, transform.forward);
            material.SetFloat(VisualTime, Time.unscaledTime % 2048f);
        }

        bool PrepareResources()
        {
            if (material) return true;
            var shader = profile.atmosphereShader;
            if (!shader || !shader.isSupported || shader.passCount < 3) return false;

            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            commands = new CommandBuffer { name = "Guandao Atmosphere" };
            innLight = AddLamp(profile.innLamp);
            yardLight = AddLamp(profile.yardLamp);
            return true;
        }

        Light AddLamp(Vector3 anchor)
        {
            var lamp = new GameObject("Guandao warm fill") { hideFlags = HideFlags.HideAndDontSave };
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = anchor;
            var source = lamp.AddComponent<Light>();
            source.enabled = false;
            source.type = LightType.Point;
            source.shadows = LightShadows.None;
            source.color = new Color(1f, .69f, .39f);
            source.range = profile.lampRange;
            return source;
        }

        void AfterCamera(Camera camera)
        {
            if (camera == target) EndRender();
        }

        void EndRender()
        {
            if (!rendering) return;
            rendering = false;
            if (target && commands != null)
                target.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha, commands);
            previous.Restore(target, sun);
            if (innLight) innLight.enabled = false;
            if (yardLight) yardLight.enabled = false;
        }

        void Release()
        {
            EndRender();
            commands?.Release();
            commands = null;
            pass = -1;
            DestroyOwned(material);
            if (innLight) DestroyOwned(innLight.gameObject);
            if (yardLight) DestroyOwned(yardLight.gameObject);
            material = null;
            innLight = yardLight = null;
        }

        static void DestroyOwned(UnityEngine.Object resource)
        {
            if (!resource) return;
            if (Application.isPlaying) Destroy(resource);
            else DestroyImmediate(resource);
        }

        readonly struct SceneLighting
        {
            readonly bool fog;
            readonly FogMode fogMode;
            readonly Color fogColor, sky, horizon, ground;
            readonly AmbientMode ambient;
            readonly DepthTextureMode depth;
            readonly Color clearColor;
            readonly Color sunColor;
            readonly float sunIntensity;
            readonly Quaternion sunRotation;
            public readonly float FogDensity, ShadowStrength;

            public SceneLighting(Camera camera, Light sun)
            {
                fog = RenderSettings.fog;
                fogMode = RenderSettings.fogMode;
                fogColor = RenderSettings.fogColor;
                FogDensity = RenderSettings.fogDensity;
                ambient = RenderSettings.ambientMode;
                sky = RenderSettings.ambientSkyColor;
                horizon = RenderSettings.ambientEquatorColor;
                ground = RenderSettings.ambientGroundColor;
                depth = camera.depthTextureMode;
                clearColor = camera.backgroundColor;
                sunColor = sun.color;
                sunRotation = sun.transform.rotation;
                sunIntensity = sun.intensity;
                ShadowStrength = sun.shadowStrength;
            }

            public void Restore(Camera camera, Light sun)
            {
                if (camera)
                {
                    camera.depthTextureMode = depth;
                    camera.backgroundColor = clearColor;
                }
                if (sun)
                {
                    sun.color = sunColor;
                    sun.intensity = sunIntensity;
                    sun.transform.rotation = sunRotation;
                    sun.shadowStrength = ShadowStrength;
                }
                RenderSettings.fog = fog;
                RenderSettings.fogMode = fogMode;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogDensity = FogDensity;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = horizon;
                RenderSettings.ambientGroundColor = ground;
                RenderSettings.ambientMode = ambient;
            }
        }
    }
}

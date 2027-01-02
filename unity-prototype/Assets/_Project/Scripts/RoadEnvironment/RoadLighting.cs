using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Xingzhe.RoadEnvironment
{
    sealed class RoadLighting : IDisposable
    {
        static readonly Color ClearHorizon = new Color(.69f, .79f, .81f);
        static readonly Color ClearZenith = new Color(.24f, .50f, .67f);
        static readonly Color DuskHorizon = new Color(.88f, .52f, .29f);
        static readonly Color DuskZenith = new Color(.28f, .39f, .58f);
        static readonly Color NightHorizon = new Color(.25f, .34f, .42f);
        static readonly Color NightZenith = new Color(.085f, .15f, .25f);
        static readonly Color LanternColor = new Color(1f, .58f, .29f);

        readonly Light sun;
        readonly Light fill;
        readonly Light[] lamps;
        readonly Camera lens;
        readonly Material sky;
        readonly MeshRenderer lanterns;
        readonly Material[] originalLanternMaterials, glowingLanternMaterials;
        readonly Material lanternMaterial;
        Color previousSunColor, previousSky, previousHorizon, previousGround, previousFogColor, previousBackground;
        float previousIntensity, previousShadow, previousFogDensity, previousShadowDistance;
        float previousAmbientIntensity, appliedFogDensity;
        Quaternion previousRotation;
        bool previousFog, previousHDR;
        FogMode previousFogMode;
        AmbientMode previousAmbient;
        Light previousRenderSun;
        Material previousSkybox;
        CameraClearFlags previousClear;

        public Color Horizon { get; private set; }
        public Color Sunlight { get; private set; }
        public Vector3 LampA => lamps[0].transform.position;
        public Vector3 LampB => lamps[1].transform.position;
        public float LampIntensity => lamps[0].intensity;

        public RoadLighting(Transform root, Camera camera)
        {
            lens = camera;
            sky = RoadEnvironmentController.NewMaterial("Sky");
            sun = RenderSettings.sun;
            if (!sun)
                foreach (var light in Object.FindObjectsByType<Light>())
                    if (light.type == LightType.Directional && light.gameObject.scene == root.gameObject.scene &&
                        (!sun || light.intensity > sun.intensity)) sun = light;
            if (!sun) throw new InvalidOperationException("The road lighting needs the scene directional light.");
            fill = CreateLight(root, "天光补光", LightType.Directional, new Color(.58f, .72f, .95f), Vector3.zero);
            fill.transform.rotation = Quaternion.Euler(33, 29, 0);
            var post = root.Find("官道 · 松风驿/Post");
            if (!post) throw new InvalidOperationException("Could not bind the existing post lanterns.");
            foreach (var renderer in post.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.name.StartsWith("Frame", StringComparison.Ordinal)) continue;
                var slots = renderer.sharedMaterials;
                int silk = Array.FindIndex(slots, mat => mat && mat.name.Contains("GD_A33722"));
                if (silk < 0) continue;
                lanterns = renderer;
                originalLanternMaterials = slots;
                glowingLanternMaterials = (Material[])slots.Clone();
                lanternMaterial = new Material(slots[silk]) { name = "松风驿 · 原有灯笼红绢" };
                lanternMaterial.EnableKeyword("_EMISSION");
                glowingLanternMaterials[silk] = lanternMaterial;
                break;
            }
            lamps = new[] { CreateLamp(post, new Vector3(-3.20f, 2.36f, 2.17f)),
                CreateLamp(post, new Vector3(3.20f, 2.36f, 2.17f)) };
        }

        static Light CreateLight(Transform parent, string name, LightType type, Color color, Vector3 at)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = at;
            light.type = type;
            light.color = color;
            light.shadows = LightShadows.None;
            return light;
        }

        Light CreateLamp(Transform root, Vector3 at)
        {
            var lamp = CreateLight(root, "松风驿灯", LightType.Point, LanternColor, at);
            lamp.range = 9f;
            lamp.renderMode = LightRenderMode.ForcePixel;
            return lamp;
        }

        public void Enter()
        {
            previousFog = RenderSettings.fog;
            previousFogMode = RenderSettings.fogMode;
            previousFogDensity = RenderSettings.fogDensity;
            previousFogColor = RenderSettings.fogColor;
            previousAmbient = RenderSettings.ambientMode;
            previousAmbientIntensity = RenderSettings.ambientIntensity;
            previousSky = RenderSettings.ambientSkyColor;
            previousHorizon = RenderSettings.ambientEquatorColor;
            previousGround = RenderSettings.ambientGroundColor;
            previousSkybox = RenderSettings.skybox;
            previousRenderSun = RenderSettings.sun;
            previousRotation = sun.transform.rotation;
            previousSunColor = sun.color;
            previousIntensity = sun.intensity;
            previousShadow = sun.shadowStrength;
            previousShadowDistance = QualitySettings.shadowDistance;
            previousClear = lens.clearFlags;
            previousBackground = lens.backgroundColor;
            previousHDR = lens.allowHDR;

            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientIntensity = 1;
            lens.clearFlags = CameraClearFlags.Skybox;
            lens.allowHDR = true;
            fill.enabled = true;
            foreach (var lamp in lamps) lamp.enabled = true;
            if (lanterns) lanterns.sharedMaterials = glowingLanternMaterials;
            appliedFogDensity = previousFogDensity;
        }

        public void Apply(RoadClimate state, float wetness, RoadQuality quality, bool fighting)
        {
            float rain = state.Rain;
            float day = state.Daylight;
            float amber = state.Twilight * (1 - rain) * .93f;
            Horizon = Color.Lerp(Color.Lerp(NightHorizon, ClearHorizon, day), DuskHorizon, amber);
            Color zenith = Color.Lerp(Color.Lerp(NightZenith, ClearZenith, day), DuskZenith, amber);
            Horizon = Color.Lerp(Horizon, new Color(.29f, .36f, .44f), rain * .44f);
            zenith = Color.Lerp(zenith, new Color(.10f, .155f, .24f), rain * .40f);
            Sunlight = Color.Lerp(Color.Lerp(new Color(.47f, .64f, .98f), new Color(1f, .933f, .78f), day),
                new Color(1f, .60f, .34f), amber);
            Vector3 lightDirection = state.Sun;
            if (lightDirection.y < .14f)
                lightDirection = new Vector3(lightDirection.x, .14f, lightDirection.z).normalized;
            sun.transform.rotation = Quaternion.LookRotation(-lightDirection, Vector3.up);
            sun.color = Sunlight;
            sun.intensity = Mathf.Lerp(.24f, 1.03f, day) * (1f - rain * .34f);
            sun.shadowStrength = Mathf.Lerp(.44f, .82f, day) * (1f - rain * .27f);
            fill.intensity = Mathf.Lerp(fighting ? .49f : .36f, .14f, day) + rain * .06f;
            foreach (var lamp in lamps) lamp.intensity = (1f - day * .92f) * 2.2f;
            if (lanternMaterial) lanternMaterial.SetColor("_EmissionColor",
                new Color(1f, .27f, .075f) * (LampIntensity * .56f + .02f));

            // Trilight gives all existing lit materials the same sky, horizon and earth irradiance.
            // The earth tint models one diffuse bounce without a scene bake.
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(.29f, .38f, .50f),
                new Color(.67f, .73f, .78f), day) + new Color(.09f, .023f, 0) * amber;
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(.27f, .32f, .40f),
                new Color(.55f, .50f, .44f), day);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(.18f, .22f, .30f),
                new Color(.37f, .32f, .27f), day) * Mathf.Lerp(1f, .76f, wetness);
            RenderSettings.fogColor = Horizon;
            appliedFogDensity = (fighting ? .0034f : .0061f) + rain * (fighting ? .0016f : .0045f);
            RenderSettings.fogDensity = appliedFogDensity;
            QualitySettings.shadowDistance = quality == RoadQuality.Performance ? 42f :
                quality == RoadQuality.Balanced ? 61f : 80f;

            sky.SetColor("_Horizon", Horizon);
            sky.SetColor("_Zenith", zenith);
            sky.SetColor("_SunTint", Sunlight);
            sky.SetVector("_SunDir", state.Sun);
            sky.SetVector("_SkyWeather", new Vector4(day, amber, rain, (int)quality));
        }

        public void Exit()
        {
            RenderSettings.fog = previousFog;
            RenderSettings.fogMode = previousFogMode;
            if (Mathf.Approximately(RenderSettings.fogDensity, appliedFogDensity))
                RenderSettings.fogDensity = previousFogDensity;
            RenderSettings.fogColor = previousFogColor;
            RenderSettings.ambientMode = previousAmbient;
            RenderSettings.ambientIntensity = previousAmbientIntensity;
            RenderSettings.ambientSkyColor = previousSky;
            RenderSettings.ambientEquatorColor = previousHorizon;
            RenderSettings.ambientGroundColor = previousGround;
            RenderSettings.skybox = previousSkybox;
            RenderSettings.sun = previousRenderSun;
            if (sun)
            {
                sun.transform.rotation = previousRotation;
                sun.color = previousSunColor;
                sun.intensity = previousIntensity;
                sun.shadowStrength = previousShadow;
            }
            QualitySettings.shadowDistance = previousShadowDistance;
            if (lens)
            {
                lens.clearFlags = previousClear;
                lens.backgroundColor = previousBackground;
                lens.allowHDR = previousHDR;
            }
            if (fill) fill.enabled = false;
            if (lanterns) lanterns.sharedMaterials = originalLanternMaterials;
            foreach (var lamp in lamps)
                if (lamp) lamp.enabled = false;
        }

        public void Dispose()
        {
            Object.Destroy(sky);
            if (lanternMaterial) Object.Destroy(lanternMaterial);
        }
    }
}

#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Xingzhe.Progression;

namespace Xingzhe.Arena
{
    public enum YangguZone
    {
        CountyYamenSouthStreet = 0,
        ZishiMarketStreet = 1,
        ZishiMorningStreet = 2,
        WuHouseIndoorHall = 3
    }

    [Serializable]
    public struct YangguMoodSample
    {
        public YangguZone DominantZone;
        public float IndoorFactor;
        public float MorningFactor;

        // Directional Main Light
        public Color MainLightColor;
        public float MainLightIntensity;
        public Vector3 MainLightEuler;
        public float ShadowStrength;

        // Trilight Ambient (Northern-Song eaves cyan-gray bounce vs warm indoor timber bounce)
        public Color AmbientSky;
        public Color AmbientEquator;
        public Color AmbientGround;

        // Distance Fog
        public Color FogColor;
        public float FogDensity;

        // Local Light & Wind Multipliers
        public float StreetLanternMultiplier;
        public float IndoorWindowLightMultiplier;
        public float IndoorHearthLightMultiplier;
        public float BreezeStrength;

        // URP Volume Post-Processing
        public bool UseAcesTonemapping;
        public float PostExposure;
        public float Contrast;
        public float Saturation;
        public Color ColorFilter;
        public float ColorTemperature;
        public float ColorTint;
        public Color SplitShadowTint;
        public Color SplitHighlightTint;
        public float SplitBalance;
        public float BloomThreshold;
        public float BloomIntensity;
        public Color BloomTint;
        public float VignetteIntensity;
        public Color VignetteColor;
    }

    public static class YangguAtmosphereEvaluator
    {
        // 1. County Yamen & South Street (z = 0..38, x ~ 100): Open warm Northern-Song civic daylight
        private static readonly YangguMoodSample PresetYamenSouthStreet = new YangguMoodSample
        {
            DominantZone = YangguZone.CountyYamenSouthStreet,
            IndoorFactor = 0f,
            MorningFactor = 0f,
            MainLightColor = new Color(1.00f, 0.90f, 0.75f),
            MainLightIntensity = 1.24f,
            MainLightEuler = new Vector3(41f, -138f, 0f),
            ShadowStrength = 0.82f,
            AmbientSky = new Color(0.66f, 0.73f, 0.83f),
            AmbientEquator = new Color(0.56f, 0.52f, 0.48f),
            AmbientGround = new Color(0.39f, 0.33f, 0.29f),
            FogColor = new Color(0.86f, 0.81f, 0.72f),
            FogDensity = 0.013f,
            StreetLanternMultiplier = 0.72f,
            IndoorWindowLightMultiplier = 0f,
            IndoorHearthLightMultiplier = 0f,
            BreezeStrength = 0.42f,
            UseAcesTonemapping = true,
            PostExposure = 0.22f,
            Contrast = 11f,
            Saturation = 7f,
            ColorFilter = new Color(1.00f, 0.99f, 0.96f),
            ColorTemperature = 8f,
            ColorTint = 1f,
            SplitShadowTint = new Color(0.47f, 0.50f, 0.54f),
            SplitHighlightTint = new Color(0.54f, 0.51f, 0.47f),
            SplitBalance = 4f,
            BloomThreshold = 0.92f,
            BloomIntensity = 0.28f,
            BloomTint = new Color(1.00f, 0.84f, 0.62f),
            VignetteIntensity = 0.15f,
            VignetteColor = new Color(0.11f, 0.08f, 0.06f)
        };

        // 2. Zishi Market Street (z = 38..84, x ~ 100): Lively market sunlight, blue-gray eaves diffuse & warm red lantern glow
        private static readonly YangguMoodSample PresetZishiMarket = new YangguMoodSample
        {
            DominantZone = YangguZone.ZishiMarketStreet,
            IndoorFactor = 0f,
            MorningFactor = 0f,
            MainLightColor = new Color(1.00f, 0.85f, 0.67f),
            MainLightIntensity = 1.20f,
            MainLightEuler = new Vector3(36f, -144f, 0f),
            ShadowStrength = 0.80f,
            AmbientSky = new Color(0.62f, 0.70f, 0.82f),
            AmbientEquator = new Color(0.58f, 0.51f, 0.45f),
            AmbientGround = new Color(0.41f, 0.33f, 0.27f),
            FogColor = new Color(0.85f, 0.78f, 0.67f),
            FogDensity = 0.015f,
            StreetLanternMultiplier = 1.08f,
            IndoorWindowLightMultiplier = 0.15f,
            IndoorHearthLightMultiplier = 0.15f,
            BreezeStrength = 0.48f,
            UseAcesTonemapping = true,
            PostExposure = 0.20f,
            Contrast = 9f,
            Saturation = 6f,
            ColorFilter = new Color(1.00f, 0.98f, 0.95f),
            ColorTemperature = 10f,
            ColorTint = 2f,
            SplitShadowTint = new Color(0.47f, 0.50f, 0.54f),
            SplitHighlightTint = new Color(0.55f, 0.51f, 0.46f),
            SplitBalance = 6f,
            BloomThreshold = 0.90f,
            BloomIntensity = 0.34f,
            BloomTint = new Color(1.00f, 0.80f, 0.55f),
            VignetteIntensity = 0.18f,
            VignetteColor = new Color(0.10f, 0.07f, 0.05f)
        };

        // 3. Zishi Morning Street (Street.Morning / Warrant): Fresh crisp early-morning light & thin morning mist
        private static readonly YangguMoodSample PresetZishiMorning = new YangguMoodSample
        {
            DominantZone = YangguZone.ZishiMorningStreet,
            IndoorFactor = 0f,
            MorningFactor = 1f,
            MainLightColor = new Color(0.98f, 0.94f, 0.86f),
            MainLightIntensity = 1.18f,
            MainLightEuler = new Vector3(28f, -118f, 0f),
            ShadowStrength = 0.76f,
            AmbientSky = new Color(0.68f, 0.76f, 0.86f),
            AmbientEquator = new Color(0.56f, 0.58f, 0.60f),
            AmbientGround = new Color(0.36f, 0.35f, 0.34f),
            FogColor = new Color(0.83f, 0.86f, 0.88f),
            FogDensity = 0.017f,
            StreetLanternMultiplier = 0.42f,
            IndoorWindowLightMultiplier = 0.35f,
            IndoorHearthLightMultiplier = 0.20f,
            BreezeStrength = 0.34f,
            UseAcesTonemapping = true,
            PostExposure = 0.20f,
            Contrast = 10f,
            Saturation = 3f,
            ColorFilter = new Color(0.98f, 0.99f, 1.00f),
            ColorTemperature = -4f,
            ColorTint = 1f,
            SplitShadowTint = new Color(0.47f, 0.51f, 0.55f),
            SplitHighlightTint = new Color(0.52f, 0.51f, 0.49f),
            SplitBalance = 0f,
            BloomThreshold = 0.92f,
            BloomIntensity = 0.25f,
            BloomTint = new Color(0.95f, 0.92f, 0.85f),
            VignetteIntensity = 0.16f,
            VignetteColor = new Color(0.07f, 0.09f, 0.11f)
        };

        // 4. Wu House Main Hall Indoor (x ~ 130): Soft lattice-window skylight + warm stove/table timber ambiance
        private static readonly YangguMoodSample PresetWuHouseIndoor = new YangguMoodSample
        {
            DominantZone = YangguZone.WuHouseIndoorHall,
            IndoorFactor = 1f,
            MorningFactor = 0f,
            MainLightColor = new Color(0.88f, 0.84f, 0.78f),
            MainLightIntensity = 0.68f,
            MainLightEuler = new Vector3(44f, 76f, 0f), // Angled from -X west lattice window into the main hall
            ShadowStrength = 0.58f,
            AmbientSky = new Color(0.50f, 0.47f, 0.45f),
            AmbientEquator = new Color(0.52f, 0.41f, 0.31f),
            AmbientGround = new Color(0.34f, 0.24f, 0.17f),
            FogColor = new Color(0.46f, 0.39f, 0.33f),
            FogDensity = 0.004f,
            StreetLanternMultiplier = 0.25f,
            IndoorWindowLightMultiplier = 1.15f,
            IndoorHearthLightMultiplier = 1.25f,
            BreezeStrength = 0.14f,
            UseAcesTonemapping = true,
            PostExposure = 0.30f,
            Contrast = 14f,
            Saturation = 8f,
            ColorFilter = new Color(1.00f, 0.96f, 0.90f),
            ColorTemperature = 21f,
            ColorTint = 3f,
            SplitShadowTint = new Color(0.28f, 0.31f, 0.38f),
            SplitHighlightTint = new Color(1.00f, 0.82f, 0.56f),
            SplitBalance = 14f,
            BloomThreshold = 0.88f,
            BloomIntensity = 0.38f,
            BloomTint = new Color(1.00f, 0.78f, 0.50f),
            VignetteIntensity = 0.24f,
            VignetteColor = new Color(0.08f, 0.05f, 0.03f)
        };

        public static YangguMoodSample Evaluate(Vector3 focusPosition, Street streetStep, bool inMarketRoad = true, bool useAces = true)
        {
            // Smooth C1 indoor blend across x = 110 .. 124 (outdoor street sits at x ~ 100, Wu House indoor hall sits at x ~ 126.5..133.5).
            float indoorBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(110f, 124f, focusPosition.x));

            bool isMorning = inMarketRoad && (streetStep == Street.Morning || streetStep == Street.Warrant);
            float streetDepth = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(31f, 43f, focusPosition.z));

            YangguMoodSample outdoor = isMorning
                ? LerpSample(PresetYamenSouthStreet, PresetZishiMorning, Mathf.Lerp(0.75f, 1f, streetDepth))
                : LerpSample(PresetYamenSouthStreet, PresetZishiMarket, streetDepth);

            YangguMoodSample sample = LerpSample(outdoor, PresetWuHouseIndoor, indoorBlend);
            sample.UseAcesTonemapping = useAces;
            sample.IndoorFactor = indoorBlend;
            sample.MorningFactor = isMorning ? (1f - indoorBlend) : 0f;
            sample.DominantZone = indoorBlend >= 0.5f
                ? YangguZone.WuHouseIndoorHall
                : (isMorning ? YangguZone.ZishiMorningStreet
                    : (streetDepth >= 0.5f ? YangguZone.ZishiMarketStreet : YangguZone.CountyYamenSouthStreet));
            return sample;
        }

        public static YangguMoodSample LerpSample(in YangguMoodSample a, in YangguMoodSample b, float t)
        {
            t = Mathf.Clamp01(t);
            Quaternion rot = Quaternion.Slerp(Quaternion.Euler(a.MainLightEuler), Quaternion.Euler(b.MainLightEuler), t);
            return new YangguMoodSample
            {
                DominantZone = t < 0.5f ? a.DominantZone : b.DominantZone,
                IndoorFactor = Mathf.Lerp(a.IndoorFactor, b.IndoorFactor, t),
                MorningFactor = Mathf.Lerp(a.MorningFactor, b.MorningFactor, t),
                MainLightColor = Color.Lerp(a.MainLightColor, b.MainLightColor, t),
                MainLightIntensity = Mathf.Lerp(a.MainLightIntensity, b.MainLightIntensity, t),
                MainLightEuler = rot.eulerAngles,
                ShadowStrength = Mathf.Lerp(a.ShadowStrength, b.ShadowStrength, t),
                AmbientSky = Color.Lerp(a.AmbientSky, b.AmbientSky, t),
                AmbientEquator = Color.Lerp(a.AmbientEquator, b.AmbientEquator, t),
                AmbientGround = Color.Lerp(a.AmbientGround, b.AmbientGround, t),
                FogColor = Color.Lerp(a.FogColor, b.FogColor, t),
                FogDensity = Mathf.Lerp(a.FogDensity, b.FogDensity, t),
                StreetLanternMultiplier = Mathf.Lerp(a.StreetLanternMultiplier, b.StreetLanternMultiplier, t),
                IndoorWindowLightMultiplier = Mathf.Lerp(a.IndoorWindowLightMultiplier, b.IndoorWindowLightMultiplier, t),
                IndoorHearthLightMultiplier = Mathf.Lerp(a.IndoorHearthLightMultiplier, b.IndoorHearthLightMultiplier, t),
                BreezeStrength = Mathf.Lerp(a.BreezeStrength, b.BreezeStrength, t),
                UseAcesTonemapping = t < 0.5f ? a.UseAcesTonemapping : b.UseAcesTonemapping,
                PostExposure = Mathf.Lerp(a.PostExposure, b.PostExposure, t),
                Contrast = Mathf.Lerp(a.Contrast, b.Contrast, t),
                Saturation = Mathf.Lerp(a.Saturation, b.Saturation, t),
                ColorFilter = Color.Lerp(a.ColorFilter, b.ColorFilter, t),
                ColorTemperature = Mathf.Lerp(a.ColorTemperature, b.ColorTemperature, t),
                ColorTint = Mathf.Lerp(a.ColorTint, b.ColorTint, t),
                SplitShadowTint = Color.Lerp(a.SplitShadowTint, b.SplitShadowTint, t),
                SplitHighlightTint = Color.Lerp(a.SplitHighlightTint, b.SplitHighlightTint, t),
                SplitBalance = Mathf.Lerp(a.SplitBalance, b.SplitBalance, t),
                BloomThreshold = Mathf.Lerp(a.BloomThreshold, b.BloomThreshold, t),
                BloomIntensity = Mathf.Lerp(a.BloomIntensity, b.BloomIntensity, t),
                BloomTint = Color.Lerp(a.BloomTint, b.BloomTint, t),
                VignetteIntensity = Mathf.Lerp(a.VignetteIntensity, b.VignetteIntensity, t),
                VignetteColor = Color.Lerp(a.VignetteColor, b.VignetteColor, t)
            };
        }
    }

    public enum YangguSwayKind
    {
        ShopBanner,
        WinePennant,
        HangingLantern
    }

    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class YangguMicroDynamics : MonoBehaviour
    {
        [Serializable]
        public struct SwayNode
        {
            public Transform Target;
            public Quaternion BaseLocalRotation;
            public YangguSwayKind Kind;
            public float Phase;
            public float AmplitudeDegrees;
            public float Frequency;
        }

        [Serializable]
        public struct AccentLightNode
        {
            public Light LightSource;
            public Renderer EmissiveRenderer;
            public float BaseIntensity;
            public float FlickerAmplitude;
            public float FlickerSpeed;
            public float Phase;
            public int Group; // 0 = Street Lantern, 1 = Indoor Window Skylight, 2 = Indoor Hearth/Table Warm
        }

        private struct CivicParticle
        {
            public int AnchorGroup; // 0 = Bakery stall z=57.4, 1 = Wu House outdoor chimney z=72.4, 2 = Wu House indoor stove
            public Vector3 Offset;
            public Vector3 Velocity;
            public float Size;
            public float Phase;
            public float LifeSpan;
            public Color BaseColor;
        }

        [SerializeField] private List<SwayNode> _swayNodes = new List<SwayNode>();
        [SerializeField] private List<AccentLightNode> _accentLights = new List<AccentLightNode>();
        [SerializeField] private Transform _focusTarget;
        [SerializeField] private Camera _viewCamera;

        private const int SteamCount = 36;
        private const int MoteCount = 40;

        private CivicParticle[] _steams;
        private CivicParticle[] _motes;
        private Mesh _steamMesh, _moteMesh;
        private Vector3[] _steamVerts, _moteVerts;
        private Vector2[] _steamUvs, _moteUvs;
        private Color32[] _steamColors, _moteColors;
        private int[] _steamTris, _moteTris;
        private MeshRenderer _steamRenderer, _moteRenderer;
        private Material _steamMaterial, _moteMaterial;
        private MaterialPropertyBlock _propBlock;

        private float _clock;
        private float _breeze = 0.42f;
        private float _indoorFactor;
        private float _streetLanternScale = 1f;
        private float _windowLightScale;
        private float _hearthLightScale;
        private bool _activeInYanggu;

        public int SwayNodeCount => _swayNodes.Count;
        public int AccentLightCount => _accentLights.Count;
        public MeshRenderer SteamParticleRenderer => _steamRenderer;
        public MeshRenderer DustMoteParticleRenderer => _moteRenderer;

        public void BindTargets(Transform focusTarget, Camera viewCamera)
        {
            _focusTarget = focusTarget;
            _viewCamera = viewCamera;
        }

        public void RegisterSwayNode(Transform target, YangguSwayKind kind, float phase, float amplitudeDegrees, float frequency)
        {
            if (target == null) return;
            _swayNodes.Add(new SwayNode
            {
                Target = target,
                BaseLocalRotation = target.localRotation,
                Kind = kind,
                Phase = phase,
                AmplitudeDegrees = amplitudeDegrees,
                Frequency = frequency
            });
        }

        public void RegisterAccentLight(Light lightSource, Renderer emissiveRenderer, float baseIntensity,
            float flickerAmplitude, float flickerSpeed, float phase, int group)
        {
            if (lightSource == null) return;
            _accentLights.Add(new AccentLightNode
            {
                LightSource = lightSource,
                EmissiveRenderer = emissiveRenderer,
                BaseIntensity = baseIntensity,
                FlickerAmplitude = flickerAmplitude,
                FlickerSpeed = flickerSpeed,
                Phase = phase,
                Group = group
            });
        }

        public void SetEnvironmentState(bool activeInYanggu, float breezeStrength, float indoorFactor,
            float streetLanternScale, float windowLightScale, float hearthLightScale)
        {
            _activeInYanggu = activeInYanggu;
            _breeze = Mathf.Clamp(breezeStrength, 0.05f, 1.2f);
            _indoorFactor = Mathf.Clamp01(indoorFactor);
            _streetLanternScale = Mathf.Clamp(streetLanternScale, 0f, 2f);
            _windowLightScale = Mathf.Clamp(windowLightScale, 0f, 2f);
            _hearthLightScale = Mathf.Clamp(hearthLightScale, 0f, 2f);

            if (_steamRenderer != null) _steamRenderer.enabled = activeInYanggu;
            if (_moteRenderer != null) _moteRenderer.enabled = activeInYanggu;
            if (!activeInYanggu)
            {
                for (int i = 0; i < _accentLights.Count; i++)
                    if (_accentLights[i].LightSource != null)
                        _accentLights[i].LightSource.enabled = false;
            }
        }

        private void OnEnable()
        {
            EnsureParticleBatches();
            StepSimulation(0.016f);
        }

        private void OnDestroy()
        {
            DestroySafe(_steamMesh);
            DestroySafe(_moteMesh);
            DestroySafe(_steamMaterial);
            DestroySafe(_moteMaterial);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || !_activeInYanggu) return;
            StepSimulation(Mathf.Min(0.05f, Time.deltaTime));
        }

        public void StepSimulation(float dt)
        {
            _clock += Mathf.Max(0f, dt);
            EnsureParticleBatches();
            UpdateSwayNodes(_clock, _breeze);
            UpdateAccentLights(_clock);
            if (_activeInYanggu)
                UpdateParticles(Mathf.Max(0.001f, dt), _clock);
        }

        private void UpdateSwayNodes(float t, float breeze)
        {
            float gust = 0.76f + 0.24f * Mathf.Sin(t * 0.54f);
            float w = breeze * gust;

            for (int i = 0; i < _swayNodes.Count; i++)
            {
                var node = _swayNodes[i];
                if (node.Target == null) continue;

                float p = Mathf.Sin(t * node.Frequency + node.Phase);
                float s = Mathf.Cos(t * (node.Frequency * 1.67f) + node.Phase * 1.29f);
                float amp = node.AmplitudeDegrees * w;

                Quaternion rotOffset;
                switch (node.Kind)
                {
                    case YangguSwayKind.WinePennant:
                        rotOffset = Quaternion.Euler(s * amp * 0.35f, p * amp * 0.90f, (0.35f + 0.65f * p) * amp);
                        break;
                    case YangguSwayKind.HangingLantern:
                        rotOffset = Quaternion.Euler(p * amp * 0.65f, s * amp * 0.45f, s * amp * 0.65f);
                        break;
                    default: // ShopBanner
                        rotOffset = Quaternion.Euler((0.28f + 0.72f * p) * amp, s * amp * 0.30f, s * amp * 0.25f);
                        break;
                }

                node.Target.localRotation = node.BaseLocalRotation * rotOffset;
            }
        }

        private void UpdateAccentLights(float t)
        {
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();

            for (int i = 0; i < _accentLights.Count; i++)
            {
                var item = _accentLights[i];
                if (item.LightSource == null) continue;

                float groupMult = item.Group == 1 ? _windowLightScale
                    : item.Group == 2 ? _hearthLightScale
                    : _streetLanternScale;

                bool on = _activeInYanggu && groupMult > 0.03f;
                item.LightSource.enabled = on;
                if (!on) continue;

                float wave = Mathf.Sin(t * item.FlickerSpeed + item.Phase) * 0.65f +
                             Mathf.Sin(t * (item.FlickerSpeed * 2.31f) + item.Phase * 1.7f) * 0.35f;
                float intensity = Mathf.Max(0.05f, (item.BaseIntensity + wave * item.FlickerAmplitude) * groupMult);
                item.LightSource.intensity = intensity;

                if (item.EmissiveRenderer != null)
                {
                    float ratio = intensity / Mathf.Max(0.1f, item.BaseIntensity);
                    Color baseGlow = item.Group == 2
                        ? new Color(2.10f, 0.86f, 0.26f)
                        : new Color(1.75f, 0.64f, 0.22f);
                    item.EmissiveRenderer.GetPropertyBlock(_propBlock);
                    _propBlock.SetColor("_EmissionColor", baseGlow * Mathf.Clamp(ratio, 0.25f, 1.65f));
                    item.EmissiveRenderer.SetPropertyBlock(_propBlock);
                }
            }
        }

        private void EnsureParticleBatches()
        {
            if (_steamMesh != null && _moteMesh != null && _steamRenderer != null && _moteRenderer != null)
                return;

            Shader shader = Resources.Load<Shader>("Jingyanggang/JingyangForestParticles")
                            ?? Shader.Find("Xingzhe/JingyangForestParticles")
                            ?? YangguUrpMaterialLibrary.ResolveTransparentShadowShader(true);

            _steamMaterial = new Material(shader) { name = "Yanggu_CookingSteam_Batch" };
            if (_steamMaterial.HasProperty("_LeafMode")) _steamMaterial.SetFloat("_LeafMode", 0f);
            if (_steamMaterial.HasProperty("_Softness")) _steamMaterial.SetFloat("_Softness", 2.2f);
            if (_steamMaterial.HasProperty("_Tint")) _steamMaterial.SetColor("_Tint", Color.white);

            _moteMaterial = new Material(shader) { name = "Yanggu_SunDustMotes_Batch" };
            if (_moteMaterial.HasProperty("_LeafMode")) _moteMaterial.SetFloat("_LeafMode", 0f);
            if (_moteMaterial.HasProperty("_Softness")) _moteMaterial.SetFloat("_Softness", 1.7f);
            if (_moteMaterial.HasProperty("_Tint")) _moteMaterial.SetColor("_Tint", Color.white);

            InitDynamicBatch("市井炊烟热气", SteamCount, _steamMaterial,
                out _steamMesh, out _steamRenderer, out _steamVerts, out _steamUvs, out _steamColors, out _steamTris);
            InitDynamicBatch("阳光浮尘微粒", MoteCount, _moteMaterial,
                out _moteMesh, out _moteRenderer, out _moteVerts, out _moteUvs, out _moteColors, out _moteTris);

            var rng = new System.Random(202701);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

            _steams = new CivicParticle[SteamCount];
            for (int i = 0; i < SteamCount; i++)
            {
                int group = i % 3;
                _steams[i] = new CivicParticle
                {
                    AnchorGroup = group,
                    Offset = new Vector3(Next(-0.32f, 0.32f), Next(0f, 2.2f), Next(-0.32f, 0.32f)),
                    Velocity = new Vector3(Next(-0.08f, 0.14f), Next(0.28f, 0.52f), Next(-0.08f, 0.10f)),
                    Size = Next(0.22f, 0.48f),
                    Phase = Next(0f, Mathf.PI * 2f),
                    LifeSpan = 2.2f,
                    BaseColor = new Color(0.95f, 0.93f, 0.89f, 0.13f)
                };
            }

            _motes = new CivicParticle[MoteCount];
            for (int i = 0; i < MoteCount; i++)
            {
                _motes[i] = new CivicParticle
                {
                    AnchorGroup = 0,
                    Offset = new Vector3(Next(-5.5f, 5.5f), Next(0.45f, 3.3f), Next(-7.5f, 7.5f)),
                    Velocity = new Vector3(Next(-0.09f, 0.14f), Next(-0.04f, 0.05f), Next(-0.10f, 0.12f)),
                    Size = Next(0.032f, 0.072f),
                    Phase = Next(0f, Mathf.PI * 2f),
                    LifeSpan = 1f,
                    BaseColor = new Color(1.00f, 0.91f, 0.72f, 0.32f)
                };
            }

            UpdateParticles(0.016f, 0f);
        }

        private void InitDynamicBatch(string batchName, int quadCount, Material mat,
            out Mesh mesh, out MeshRenderer mr,
            out Vector3[] verts, out Vector2[] uvs, out Color32[] colors, out int[] tris)
        {
            Transform existing = transform.Find(batchName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(batchName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;

            var col = go.GetComponent<Collider>();
            if (col != null) DestroySafe(col);

            var mf = go.GetComponent<MeshFilter>();
            if (mf == null) mf = go.AddComponent<MeshFilter>();
            mr = go.GetComponent<MeshRenderer>();
            if (mr == null) mr = go.AddComponent<MeshRenderer>();

            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            verts = new Vector3[quadCount * 4];
            uvs = new Vector2[quadCount * 4];
            colors = new Color32[quadCount * 4];
            tris = new int[quadCount * 6];

            for (int i = 0; i < quadCount; i++)
            {
                int v = i * 4;
                uvs[v + 0] = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(1f, 0f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(0f, 1f);

                int idx = i * 6;
                tris[idx + 0] = v + 0;
                tris[idx + 1] = v + 2;
                tris[idx + 2] = v + 1;
                tris[idx + 3] = v + 0;
                tris[idx + 4] = v + 3;
                tris[idx + 5] = v + 2;
            }

            mesh = new Mesh { name = batchName + "_Mesh" };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors32 = colors;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(new Vector3(112f, 2f, 42f), new Vector3(90f, 25f, 120f));
            mf.sharedMesh = mesh;
        }

        private void UpdateParticles(float dt, float t)
        {
            if (_steams == null || _motes == null) return;

            Vector3 camRight = _viewCamera != null ? _viewCamera.transform.right : Vector3.right;
            Vector3 camUp = _viewCamera != null ? _viewCamera.transform.up : Vector3.up;

            // Three cooking smoke / steam anchors in world space:
            // 0: Zishi Street flatbread shop eave (97.35, 1.35, 56.8)
            // 1: Zishi Street Wu House roof flue (97.45, 3.45, 72.6)
            // 2: Wu House indoor stove cauldron (131.15, 1.18, 7.05)
            Vector3 anchor0 = new Vector3(97.35f, 1.35f, 56.8f);
            Vector3 anchor1 = new Vector3(97.45f, 3.45f, 72.6f);
            Vector3 anchor2 = new Vector3(131.15f, 1.18f, 7.05f);

            for (int i = 0; i < _steams.Length; i++)
            {
                var p = _steams[i];
                p.Offset.y += p.Velocity.y * dt;
                p.Offset.x += (p.Velocity.x + Mathf.Sin(t * 1.1f + p.Phase) * 0.08f * (0.4f + _breeze)) * dt;
                p.Offset.z += (p.Velocity.z + Mathf.Cos(t * 0.9f + p.Phase) * 0.06f) * dt;
                if (p.Offset.y > p.LifeSpan)
                {
                    p.Offset.y -= p.LifeSpan;
                    p.Offset.x = Mathf.Sin(p.Phase * 3.1f) * 0.20f;
                    p.Offset.z = Mathf.Cos(p.Phase * 2.7f) * 0.20f;
                }
                _steams[i] = p;

                float life01 = Mathf.Clamp01(p.Offset.y / p.LifeSpan);
                float envelope = Mathf.Sin(life01 * Mathf.PI);
                Vector3 emitter = p.AnchorGroup == 2 ? anchor2 : (p.AnchorGroup == 1 ? anchor1 : anchor0);
                float visibility = p.AnchorGroup == 2 ? Mathf.Lerp(0.25f, 1f, _indoorFactor) : Mathf.Lerp(1f, 0.15f, _indoorFactor);

                Vector3 localPos = transform.InverseTransformPoint(emitter + p.Offset);
                float sz = p.Size * Mathf.Lerp(0.65f, 1.55f, life01);
                Vector3 rx = camRight * sz;
                Vector3 ry = camUp * (sz * 1.12f);

                int v = i * 4;
                _steamVerts[v + 0] = localPos - rx - ry;
                _steamVerts[v + 1] = localPos + rx - ry;
                _steamVerts[v + 2] = localPos + rx + ry;
                _steamVerts[v + 3] = localPos - rx + ry;

                Color c = p.BaseColor;
                c.a *= envelope * visibility;
                Color32 c32 = c;
                _steamColors[v + 0] = _steamColors[v + 1] = _steamColors[v + 2] = _steamColors[v + 3] = c32;
            }
            _steamMesh.vertices = _steamVerts;
            _steamMesh.colors32 = _steamColors;

            // Sunlit dust motes follow either the Wu House lattice-window sunbeam (when indoors) or the street hero focus.
            Vector3 moteCenter = _indoorFactor > 0.5f
                ? new Vector3(127.85f, 0.2f, 3.1f)
                : (_focusTarget != null
                    ? new Vector3(Mathf.Clamp(_focusTarget.position.x, 96f, 104f), 0f, Mathf.Clamp(_focusTarget.position.z, 6f, 80f))
                    : new Vector3(100f, 0f, 56f));
            float extentX = Mathf.Lerp(4.2f, 1.45f, _indoorFactor);
            float extentZ = Mathf.Lerp(7.0f, 1.65f, _indoorFactor);

            for (int i = 0; i < _motes.Length; i++)
            {
                var m = _motes[i];
                m.Offset += new Vector3(
                    m.Velocity.x + Mathf.Sin(t * 0.8f + m.Phase) * 0.05f,
                    m.Velocity.y + Mathf.Cos(t * 0.65f + m.Phase) * 0.03f,
                    m.Velocity.z) * dt;
                m.Offset.x = WrapSigned(m.Offset.x, extentX);
                m.Offset.z = WrapSigned(m.Offset.z, extentZ);
                m.Offset.y = Mathf.Clamp(m.Offset.y, 0.45f, _indoorFactor > 0.5f ? 2.35f : 3.25f);
                _motes[i] = m;

                Vector3 localPos = transform.InverseTransformPoint(moteCenter + m.Offset);
                Vector3 rx = camRight * m.Size;
                Vector3 ry = camUp * m.Size;

                int v = i * 4;
                _moteVerts[v + 0] = localPos - rx - ry;
                _moteVerts[v + 1] = localPos + rx - ry;
                _moteVerts[v + 2] = localPos + rx + ry;
                _moteVerts[v + 3] = localPos - rx + ry;

                float twinkle = 0.58f + 0.42f * Mathf.Sin(t * 1.9f + m.Phase);
                Color c = m.BaseColor;
                c.a *= twinkle;
                Color32 c32 = c;
                _moteColors[v + 0] = _moteColors[v + 1] = _moteColors[v + 2] = _moteColors[v + 3] = c32;
            }
            _moteMesh.vertices = _moteVerts;
            _moteMesh.colors32 = _moteColors;
        }

        private static float WrapSigned(float value, float halfExtent)
        {
            float span = Mathf.Max(0.2f, halfExtent * 2f);
            while (value > halfExtent) value -= span;
            while (value < -halfExtent) value += span;
            return value;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }

    [ExecuteAlways]
    [DefaultExecutionOrder(875)]
    [DisallowMultipleComponent]
    public sealed class YangguUrpAtmosphere : MonoBehaviour
    {
        [SerializeField] private JingyanggangDriver _driver;
        [SerializeField] private Light _directionalLight;
        [SerializeField] private Camera _mainCamera;
        [SerializeField] private Volume _yangguVolume;
        [SerializeField] private YangguMicroDynamics _microDynamics;
        [SerializeField] private bool _useAcesTonemapping = true;
        [SerializeField] private float _transitionSpeed = 4.2f;

        private VolumeProfile _runtimeProfile;
        private Tonemapping _tonemapping;
        private ColorAdjustments _colorAdjustments;
        private WhiteBalance _whiteBalance;
        private SplitToning _splitToning;
        private Bloom _bloom;
        private Vignette _vignette;
        private MeshRenderer[] _outdoorTextRenderers;

        private YangguMoodSample _currentMood;
        private bool _initialized;

        public YangguMoodSample CurrentMood => _currentMood;
        public Volume ActiveVolume => _yangguVolume;
        public VolumeProfile ActiveVolumeProfile => _runtimeProfile;
        public YangguMicroDynamics MicroDynamics => _microDynamics;

        public void Configure(JingyanggangDriver driver, Light directionalLight, Camera mainCamera, YangguMicroDynamics microDynamics)
        {
            _driver = driver;
            _directionalLight = directionalLight;
            _mainCamera = mainCamera;
            _microDynamics = microDynamics;
            EnsureUrpVolume();

            if (_driver != null && _driver.IsInYangguZone)
                ApplyImmediate(_driver.Hero != null ? _driver.Hero.position : new Vector3(100f, 0f, 48f), _driver.CurrentStreetStep);
            else
                DeactivateYangguOverrides();
        }

        private void OnEnable()
        {
            EnsureUrpVolume();
        }

        private void OnDestroy()
        {
            if (_runtimeProfile != null)
            {
                if (Application.isPlaying) Destroy(_runtimeProfile);
                else DestroyImmediate(_runtimeProfile);
                _runtimeProfile = null;
            }
        }

        private void LateUpdate() => RefreshZoneState();

        public void RefreshZoneState()
        {
            if (_driver == null || _directionalLight == null) return;

            if (!_driver.IsInYangguZone)
            {
                DeactivateYangguOverrides();
                return;
            }

            // Respect LeaveDoorLook's pre-dawn -> morning-white sun/ambient/background animation during LeaveDoor cutscene!
            if (_driver.LeaveDoorPlaying && _driver.ActiveLeaveDoorLook != null)
            {
                ApplyLeaveDoorCutsceneSynergy(_driver.ActiveLeaveDoorLook);
                return;
            }

            Vector3 focusPos = _driver.Hero != null ? _driver.Hero.position : new Vector3(100f, 0f, 48f);
            YangguMoodSample target = YangguAtmosphereEvaluator.Evaluate(
                focusPos, _driver.CurrentStreetStep, _driver.IsInYangguMarketRoad, _useAcesTonemapping);

            if (!_initialized || !Application.isPlaying)
            {
                _currentMood = target;
                _initialized = true;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-Mathf.Max(0.5f, _transitionSpeed) * Mathf.Min(0.1f, Time.deltaTime));
                _currentMood = YangguAtmosphereEvaluator.LerpSample(_currentMood, target, blend);
            }

            ApplySampleToScene(_currentMood);
        }

        public YangguMoodSample ApplyImmediate(Vector3 focusPosition, Street streetStep, bool inMarketRoad = true, bool? useAces = null)
        {
            if (useAces.HasValue) _useAcesTonemapping = useAces.Value;
            EnsureUrpVolume();
            if (focusPosition.x < 65f || focusPosition.x > 180f)
            {
                DeactivateYangguOverrides();
                return _currentMood;
            }
            _currentMood = YangguAtmosphereEvaluator.Evaluate(focusPosition, streetStep, inMarketRoad, _useAcesTonemapping);
            _initialized = true;
            ApplySampleToScene(_currentMood);
            return _currentMood;
        }

        private void DeactivateYangguOverrides()
        {
            _initialized = false;
            SetOutdoorSignageVisible(true);
            if (_yangguVolume != null)
            {
                _yangguVolume.weight = 0f;
                _yangguVolume.enabled = false;
            }
            if (_microDynamics != null)
                _microDynamics.SetEnvironmentState(false, 0.25f, 0f, 0f, 0f, 0f);
        }

        private void ApplyLeaveDoorCutsceneSynergy(LeaveDoorLook look)
        {
            EnsureUrpVolume();
            float dawn = Mathf.Clamp01(look.DawnProgress);
            bool outdoor = _driver.ActiveCutsceneTime >= LeaveDoor.CrackShotEnd;
            float indoorWeight = outdoor ? 0f : 1f;
            SetOutdoorSignageVisible(outdoor);

            if (_yangguVolume != null)
            {
                _yangguVolume.enabled = true;
                _yangguVolume.weight = 1f;
            }

            if (_tonemapping != null)
                _tonemapping.mode.Override(_useAcesTonemapping ? TonemappingMode.ACES : TonemappingMode.Neutral);
            if (_colorAdjustments != null)
            {
                _colorAdjustments.postExposure.Override(Mathf.Lerp(0.10f, 0.22f, dawn));
                _colorAdjustments.contrast.Override(Mathf.Lerp(16f, 11f, dawn));
                _colorAdjustments.saturation.Override(Mathf.Lerp(-4f, 4f, dawn));
                _colorAdjustments.colorFilter.Override(Color.Lerp(new Color(0.86f, 0.90f, 1.00f), Color.white, dawn));
            }
            if (_whiteBalance != null)
            {
                _whiteBalance.temperature.Override(Mathf.Lerp(-16f, -3f, dawn));
                _whiteBalance.tint.Override(1f);
            }
            if (_bloom != null)
            {
                _bloom.threshold.Override(0.90f);
                _bloom.intensity.Override(Mathf.Lerp(0.34f, 0.24f, dawn));
            }
            if (_vignette != null)
            {
                _vignette.intensity.Override(Mathf.Lerp(0.28f, 0.17f, dawn));
            }

            if (_microDynamics != null)
            {
                _microDynamics.SetEnvironmentState(
                    activeInYanggu: true,
                    breezeStrength: outdoor ? 0.36f : 0.14f,
                    indoorFactor: indoorWeight,
                    streetLanternScale: Mathf.Lerp(0.85f, 0.40f, dawn),
                    windowLightScale: indoorWeight * Mathf.Lerp(0.25f, 1.10f, dawn),
                    hearthLightScale: indoorWeight * Mathf.Lerp(0.85f, 0.45f, dawn));
            }
        }

        private void EnsureUrpVolume()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
            {
                var urpAsset = Resources.Load<UniversalRenderPipelineAsset>("Jingyanggang/JingyanggangURP");
                if (urpAsset != null)
                    QualitySettings.renderPipeline = urpAsset;
            }

            if (_mainCamera != null)
            {
                _mainCamera.allowHDR = true;
                var camData = _mainCamera.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                }
            }

            if (_yangguVolume == null)
            {
                Transform volNode = transform.Find("阳谷县 · URP市井后处理");
                GameObject go = volNode != null ? volNode.gameObject : new GameObject("阳谷县 · URP市井后处理");
                go.transform.SetParent(transform, false);
                _yangguVolume = go.GetComponent<Volume>();
                if (_yangguVolume == null) _yangguVolume = go.AddComponent<Volume>();
            }

            _yangguVolume.isGlobal = true;
            _yangguVolume.priority = 14f;

            if (_runtimeProfile == null)
            {
                _runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                _runtimeProfile.name = "YangguRuntimeVolumeProfile";
                _tonemapping = _runtimeProfile.Add<Tonemapping>(true);
                _colorAdjustments = _runtimeProfile.Add<ColorAdjustments>(true);
                _whiteBalance = _runtimeProfile.Add<WhiteBalance>(true);
                _splitToning = _runtimeProfile.Add<SplitToning>(true);
                _bloom = _runtimeProfile.Add<Bloom>(true);
                _vignette = _runtimeProfile.Add<Vignette>(true);
                _yangguVolume.sharedProfile = _runtimeProfile;
            }
        }

        private void ApplySampleToScene(in YangguMoodSample s)
        {
            // Prevent GUI/Text Shader (ZTest Always) on Zishi Street signage (x ~ 100) from bleeding through Wu House walls (x ~ 130).
            SetOutdoorSignageVisible(s.IndoorFactor < 0.85f);

            if (_directionalLight != null)
            {
                _directionalLight.color = s.MainLightColor;
                _directionalLight.intensity = s.MainLightIntensity;
                _directionalLight.shadowStrength = s.ShadowStrength;
                _directionalLight.transform.rotation = Quaternion.Euler(s.MainLightEuler);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = s.AmbientSky;
            RenderSettings.ambientEquatorColor = s.AmbientEquator;
            RenderSettings.ambientGroundColor = s.AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = s.FogColor;
            RenderSettings.fogDensity = s.FogDensity;

            if (_mainCamera != null)
            {
                _mainCamera.clearFlags = CameraClearFlags.SolidColor;
                _mainCamera.backgroundColor = Color.Lerp(s.FogColor, s.AmbientSky * 0.86f, 0.25f * (1f - s.IndoorFactor));
            }

            if (_yangguVolume != null)
            {
                _yangguVolume.enabled = true;
                _yangguVolume.weight = 1f;
            }

            if (_tonemapping != null)
                _tonemapping.mode.Override(s.UseAcesTonemapping ? TonemappingMode.ACES : TonemappingMode.Neutral);

            if (_colorAdjustments != null)
            {
                _colorAdjustments.postExposure.Override(s.PostExposure);
                _colorAdjustments.contrast.Override(s.Contrast);
                _colorAdjustments.saturation.Override(s.Saturation);
                _colorAdjustments.colorFilter.Override(s.ColorFilter);
            }

            if (_whiteBalance != null)
            {
                _whiteBalance.temperature.Override(s.ColorTemperature);
                _whiteBalance.tint.Override(s.ColorTint);
            }

            if (_splitToning != null)
            {
                _splitToning.shadows.Override(s.SplitShadowTint);
                _splitToning.highlights.Override(s.SplitHighlightTint);
                _splitToning.balance.Override(s.SplitBalance);
            }

            if (_bloom != null)
            {
                _bloom.threshold.Override(s.BloomThreshold);
                _bloom.intensity.Override(s.BloomIntensity);
                _bloom.scatter.Override(0.65f);
                _bloom.tint.Override(s.BloomTint);
            }

            if (_vignette != null)
            {
                _vignette.color.Override(s.VignetteColor);
                _vignette.intensity.Override(s.VignetteIntensity);
                _vignette.smoothness.Override(0.40f);
            }

            if (_microDynamics != null)
            {
                _microDynamics.SetEnvironmentState(
                    activeInYanggu: true,
                    breezeStrength: s.BreezeStrength,
                    indoorFactor: s.IndoorFactor,
                    streetLanternScale: s.StreetLanternMultiplier,
                    windowLightScale: s.IndoorWindowLightMultiplier,
                    hearthLightScale: s.IndoorHearthLightMultiplier);
                if (!Application.isPlaying)
                    _microDynamics.StepSimulation(0f);
            }
        }

        private void SetOutdoorSignageVisible(bool visible)
        {
            if (_outdoorTextRenderers == null)
            {
                var list = new List<MeshRenderer>();
                foreach (var tm in UnityEngine.Object.FindObjectsByType<TextMesh>())
                {
                    if (tm == null) continue;
                    float wx = tm.transform.position.x;
                    if (wx > 80f && wx < 115f)
                    {
                        var mr = tm.GetComponent<MeshRenderer>();
                        if (mr != null) list.Add(mr);
                    }
                }
                _outdoorTextRenderers = list.ToArray();
            }

            for (int i = 0; i < _outdoorTextRenderers.Length; i++)
            {
                if (_outdoorTextRenderers[i] != null)
                    _outdoorTextRenderers[i].enabled = visible;
            }
        }
    }
}
#endif

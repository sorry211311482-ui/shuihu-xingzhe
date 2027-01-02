#if UNITY_5_3_OR_NEWER
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Xingzhe.Arena
{
    public enum JingyangZone
    {
        TavernDusk = 0,
        AscentForest = 1,
        RuinedShrine = 2,
        TigerArenaMoonnight = 3
    }

    [Serializable]
    public struct JingyangZoneWeights
    {
        public float TavernDusk;
        public float AscentForest;
        public float RuinedShrine;
        public float TigerArena;

        public float Sum => TavernDusk + AscentForest + RuinedShrine + TigerArena;

        public JingyangZone DominantZone
        {
            get
            {
                JingyangZone best = JingyangZone.TavernDusk;
                float max = TavernDusk;
                if (AscentForest > max) { max = AscentForest; best = JingyangZone.AscentForest; }
                if (RuinedShrine > max) { max = RuinedShrine; best = JingyangZone.RuinedShrine; }
                if (TigerArena > max) { best = JingyangZone.TigerArenaMoonnight; }
                return best;
            }
        }
    }

    [Serializable]
    public struct JingyangMoodSample
    {
        public JingyangZoneWeights Weights;
        public JingyangZone DominantZone;

        // Directional Sun -> Moon
        public Color MainLightColor;
        public float MainLightIntensity;
        public Vector3 MainLightEuler;
        public float ShadowStrength;

        // Trilight Ambient
        public Color AmbientSky;
        public Color AmbientEquator;
        public Color AmbientGround;

        // Distance Fog
        public Color FogColor;
        public float FogDensity;

        // Local Accent Light Multipliers & Wind
        public float TavernLanternMultiplier;
        public float ShrineCandleMultiplier;
        public float BluestoneRimMultiplier;
        public float WindStrength;
        public float NightFactor;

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

    public static class JingyangAtmosphereEvaluator
    {
        private static readonly JingyangMoodSample PresetTavernDusk = new JingyangMoodSample
        {
            MainLightColor = new Color(1.00f, 0.74f, 0.46f),
            MainLightIntensity = 1.42f,
            MainLightEuler = new Vector3(26f, -142f, 0f),
            ShadowStrength = 0.82f,
            AmbientSky = new Color(0.66f, 0.60f, 0.62f),
            AmbientEquator = new Color(0.64f, 0.50f, 0.38f),
            AmbientGround = new Color(0.36f, 0.28f, 0.22f),
            FogColor = new Color(0.80f, 0.63f, 0.47f),
            FogDensity = 0.019f,
            TavernLanternMultiplier = 1.05f,
            ShrineCandleMultiplier = 0.45f,
            BluestoneRimMultiplier = 0.15f,
            WindStrength = 0.36f,
            NightFactor = 0.10f,
            UseAcesTonemapping = true,
            PostExposure = 0.28f,
            Contrast = 10f,
            Saturation = 6f,
            ColorFilter = new Color(1.00f, 0.96f, 0.90f),
            ColorTemperature = 24f,
            ColorTint = 4f,
            SplitShadowTint = new Color(0.32f, 0.30f, 0.38f),
            SplitHighlightTint = new Color(1.00f, 0.82f, 0.56f),
            SplitBalance = 14f,
            BloomThreshold = 0.90f,
            BloomIntensity = 0.38f,
            BloomTint = new Color(1.00f, 0.82f, 0.58f),
            VignetteIntensity = 0.19f,
            VignetteColor = new Color(0.10f, 0.06f, 0.04f)
        };

        private static readonly JingyangMoodSample PresetAscentForest = new JingyangMoodSample
        {
            MainLightColor = new Color(0.55f, 0.75f, 0.88f),
            MainLightIntensity = 1.18f,
            MainLightEuler = new Vector3(35f, -124f, 0f),
            ShadowStrength = 0.78f,
            AmbientSky = new Color(0.34f, 0.50f, 0.62f),
            AmbientEquator = new Color(0.24f, 0.38f, 0.48f),
            AmbientGround = new Color(0.14f, 0.22f, 0.27f),
            FogColor = new Color(0.26f, 0.41f, 0.50f),
            FogDensity = 0.029f,
            TavernLanternMultiplier = 0.78f,
            ShrineCandleMultiplier = 0.72f,
            BluestoneRimMultiplier = 0.30f,
            WindStrength = 0.56f,
            NightFactor = 0.58f,
            UseAcesTonemapping = true,
            PostExposure = 0.36f,
            Contrast = 14f,
            Saturation = -7f,
            ColorFilter = new Color(0.92f, 0.98f, 1.00f),
            ColorTemperature = -16f,
            ColorTint = -3f,
            SplitShadowTint = new Color(0.18f, 0.30f, 0.38f),
            SplitHighlightTint = new Color(0.68f, 0.83f, 0.89f),
            SplitBalance = -14f,
            BloomThreshold = 0.92f,
            BloomIntensity = 0.26f,
            BloomTint = new Color(0.74f, 0.88f, 0.94f),
            VignetteIntensity = 0.26f,
            VignetteColor = new Color(0.03f, 0.07f, 0.09f)
        };

        private static readonly JingyangMoodSample PresetRuinedShrine = new JingyangMoodSample
        {
            MainLightColor = new Color(0.64f, 0.78f, 0.95f),
            MainLightIntensity = 1.28f,
            MainLightEuler = new Vector3(40f, -128f, 0f),
            ShadowStrength = 0.82f,
            AmbientSky = new Color(0.28f, 0.41f, 0.56f),
            AmbientEquator = new Color(0.20f, 0.29f, 0.43f),
            AmbientGround = new Color(0.12f, 0.16f, 0.24f),
            FogColor = new Color(0.21f, 0.31f, 0.45f),
            FogDensity = 0.025f,
            TavernLanternMultiplier = 0.52f,
            ShrineCandleMultiplier = 1.22f,
            BluestoneRimMultiplier = 0.48f,
            WindStrength = 0.64f,
            NightFactor = 0.78f,
            UseAcesTonemapping = true,
            PostExposure = 0.42f,
            Contrast = 18f,
            Saturation = -9f,
            ColorFilter = new Color(0.94f, 0.96f, 1.00f),
            ColorTemperature = -22f,
            ColorTint = -1f,
            SplitShadowTint = new Color(0.15f, 0.22f, 0.36f),
            SplitHighlightTint = new Color(0.98f, 0.77f, 0.50f),
            SplitBalance = -8f,
            BloomThreshold = 0.90f,
            BloomIntensity = 0.35f,
            BloomTint = new Color(0.96f, 0.82f, 0.64f),
            VignetteIntensity = 0.29f,
            VignetteColor = new Color(0.03f, 0.04f, 0.08f)
        };

        private static readonly JingyangMoodSample PresetTigerArena = new JingyangMoodSample
        {
            MainLightColor = new Color(0.74f, 0.86f, 1.00f),
            MainLightIntensity = 1.62f,
            MainLightEuler = new Vector3(45f, -132f, 0f),
            ShadowStrength = 0.86f,
            AmbientSky = new Color(0.27f, 0.39f, 0.57f),
            AmbientEquator = new Color(0.18f, 0.27f, 0.41f),
            AmbientGround = new Color(0.11f, 0.15f, 0.24f),
            FogColor = new Color(0.18f, 0.27f, 0.42f),
            FogDensity = 0.015f,
            TavernLanternMultiplier = 0.30f,
            ShrineCandleMultiplier = 0.60f,
            BluestoneRimMultiplier = 1.15f,
            WindStrength = 0.88f,
            NightFactor = 1.00f,
            UseAcesTonemapping = true,
            PostExposure = 0.48f,
            Contrast = 25f,
            Saturation = -6f,
            ColorFilter = new Color(0.93f, 0.97f, 1.00f),
            ColorTemperature = -30f,
            ColorTint = -2f,
            SplitShadowTint = new Color(0.12f, 0.19f, 0.34f),
            SplitHighlightTint = new Color(0.84f, 0.92f, 1.00f),
            SplitBalance = -6f,
            BloomThreshold = 0.88f,
            BloomIntensity = 0.44f,
            BloomTint = new Color(0.78f, 0.89f, 1.00f),
            VignetteIntensity = 0.34f,
            VignetteColor = new Color(0.02f, 0.04f, 0.08f)
        };

        public static JingyangZoneWeights EvaluateWeights(Vector3 position, ChapterStage stage)
        {
            float z = position.z;

            if (stage == ChapterStage.Fight || stage == ChapterStage.Lost || stage == ChapterStage.Won)
            {
                float combatBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(34f, 39.5f, Mathf.Max(z, 40f)));
                return Normalize(0f, 0f, 1f - combatBlend, combatBlend);
            }

            if (stage == ChapterStage.Forest)
            {
                // Before drinking at the inn (z in [0, 23]):
                // Spawn & tavern clearing are bathed in warm dusk sunset, while the shaded dual-fork forest
                // (z = 7..15, especially the left stream path) carries a cool twilight forest undertone.
                float forkShade = BellCurve(z, 10.5f, 4.8f) * (position.x < -1.5f ? 0.46f : 0.32f);
                float tavernWarm = 1f - forkShade;
                return Normalize(tavernWarm, forkShade, 0f, 0f);
            }

            // ChapterStage.Ascent: player has finished drinking and climbs into nightfall across z = 18..40+.
            float toForest = SmoothRange(19.5f, 23.8f, z);
            float toShrine = SmoothRange(27.2f, 30.2f, z);
            float toArena = SmoothRange(35.0f, 38.5f, z);

            float wTavern = 1f - toForest;
            float wForest = toForest * (1f - toShrine);
            float wShrine = toShrine * (1f - toArena);
            float wArena = toArena;

            return Normalize(wTavern, wForest, wShrine, wArena);
        }

        public static JingyangMoodSample Evaluate(Vector3 position, ChapterStage stage, bool useAces = true)
        {
            JingyangZoneWeights w = EvaluateWeights(position, stage);
            JingyangMoodSample result = Blend(w, useAces);

            // Slight relief softening right after winning the tiger fight while waiting for the hunter on the ridge.
            if (stage == ChapterStage.Won)
            {
                result.VignetteIntensity = Mathf.Max(0.24f, result.VignetteIntensity - 0.09f);
                result.PostExposure += 0.06f;
                result.WindStrength *= 0.65f;
            }

            return result;
        }

        public static JingyangMoodSample LerpSample(in JingyangMoodSample a, in JingyangMoodSample b, float t)
        {
            t = Mathf.Clamp01(t);
            var w = Normalize(
                Mathf.Lerp(a.Weights.TavernDusk, b.Weights.TavernDusk, t),
                Mathf.Lerp(a.Weights.AscentForest, b.Weights.AscentForest, t),
                Mathf.Lerp(a.Weights.RuinedShrine, b.Weights.RuinedShrine, t),
                Mathf.Lerp(a.Weights.TigerArena, b.Weights.TigerArena, t));

            Quaternion rot = Quaternion.Slerp(Quaternion.Euler(a.MainLightEuler), Quaternion.Euler(b.MainLightEuler), t);

            return new JingyangMoodSample
            {
                Weights = w,
                DominantZone = w.DominantZone,
                MainLightColor = Color.Lerp(a.MainLightColor, b.MainLightColor, t),
                MainLightIntensity = Mathf.Lerp(a.MainLightIntensity, b.MainLightIntensity, t),
                MainLightEuler = rot.eulerAngles,
                ShadowStrength = Mathf.Lerp(a.ShadowStrength, b.ShadowStrength, t),
                AmbientSky = Color.Lerp(a.AmbientSky, b.AmbientSky, t),
                AmbientEquator = Color.Lerp(a.AmbientEquator, b.AmbientEquator, t),
                AmbientGround = Color.Lerp(a.AmbientGround, b.AmbientGround, t),
                FogColor = Color.Lerp(a.FogColor, b.FogColor, t),
                FogDensity = Mathf.Lerp(a.FogDensity, b.FogDensity, t),
                TavernLanternMultiplier = Mathf.Lerp(a.TavernLanternMultiplier, b.TavernLanternMultiplier, t),
                ShrineCandleMultiplier = Mathf.Lerp(a.ShrineCandleMultiplier, b.ShrineCandleMultiplier, t),
                BluestoneRimMultiplier = Mathf.Lerp(a.BluestoneRimMultiplier, b.BluestoneRimMultiplier, t),
                WindStrength = Mathf.Lerp(a.WindStrength, b.WindStrength, t),
                NightFactor = Mathf.Lerp(a.NightFactor, b.NightFactor, t),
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

        private static JingyangMoodSample Blend(JingyangZoneWeights w, bool useAces)
        {
            float w0 = w.TavernDusk, w1 = w.AscentForest, w2 = w.RuinedShrine, w3 = w.TigerArena;

            // Blend directional rotations via weighted forward vectors to avoid Euler wrap discontinuities.
            Quaternion r0 = Quaternion.Euler(PresetTavernDusk.MainLightEuler);
            Quaternion r1 = Quaternion.Euler(PresetAscentForest.MainLightEuler);
            Quaternion r2 = Quaternion.Euler(PresetRuinedShrine.MainLightEuler);
            Quaternion r3 = Quaternion.Euler(PresetTigerArena.MainLightEuler);
            Vector3 fwd = (r0 * Vector3.forward) * w0 +
                          (r1 * Vector3.forward) * w1 +
                          (r2 * Vector3.forward) * w2 +
                          (r3 * Vector3.forward) * w3;
            Vector3 euler = fwd.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(fwd.normalized, Vector3.up).eulerAngles
                : PresetTavernDusk.MainLightEuler;

            return new JingyangMoodSample
            {
                Weights = w,
                DominantZone = w.DominantZone,
                MainLightColor = PresetTavernDusk.MainLightColor * w0 + PresetAscentForest.MainLightColor * w1 +
                                 PresetRuinedShrine.MainLightColor * w2 + PresetTigerArena.MainLightColor * w3,
                MainLightIntensity = PresetTavernDusk.MainLightIntensity * w0 + PresetAscentForest.MainLightIntensity * w1 +
                                     PresetRuinedShrine.MainLightIntensity * w2 + PresetTigerArena.MainLightIntensity * w3,
                MainLightEuler = euler,
                ShadowStrength = PresetTavernDusk.ShadowStrength * w0 + PresetAscentForest.ShadowStrength * w1 +
                                 PresetRuinedShrine.ShadowStrength * w2 + PresetTigerArena.ShadowStrength * w3,
                AmbientSky = PresetTavernDusk.AmbientSky * w0 + PresetAscentForest.AmbientSky * w1 +
                             PresetRuinedShrine.AmbientSky * w2 + PresetTigerArena.AmbientSky * w3,
                AmbientEquator = PresetTavernDusk.AmbientEquator * w0 + PresetAscentForest.AmbientEquator * w1 +
                                 PresetRuinedShrine.AmbientEquator * w2 + PresetTigerArena.AmbientEquator * w3,
                AmbientGround = PresetTavernDusk.AmbientGround * w0 + PresetAscentForest.AmbientGround * w1 +
                                PresetRuinedShrine.AmbientGround * w2 + PresetTigerArena.AmbientGround * w3,
                FogColor = PresetTavernDusk.FogColor * w0 + PresetAscentForest.FogColor * w1 +
                           PresetRuinedShrine.FogColor * w2 + PresetTigerArena.FogColor * w3,
                FogDensity = PresetTavernDusk.FogDensity * w0 + PresetAscentForest.FogDensity * w1 +
                             PresetRuinedShrine.FogDensity * w2 + PresetTigerArena.FogDensity * w3,
                TavernLanternMultiplier = PresetTavernDusk.TavernLanternMultiplier * w0 + PresetAscentForest.TavernLanternMultiplier * w1 +
                                          PresetRuinedShrine.TavernLanternMultiplier * w2 + PresetTigerArena.TavernLanternMultiplier * w3,
                ShrineCandleMultiplier = PresetTavernDusk.ShrineCandleMultiplier * w0 + PresetAscentForest.ShrineCandleMultiplier * w1 +
                                         PresetRuinedShrine.ShrineCandleMultiplier * w2 + PresetTigerArena.ShrineCandleMultiplier * w3,
                BluestoneRimMultiplier = PresetTavernDusk.BluestoneRimMultiplier * w0 + PresetAscentForest.BluestoneRimMultiplier * w1 +
                                         PresetRuinedShrine.BluestoneRimMultiplier * w2 + PresetTigerArena.BluestoneRimMultiplier * w3,
                WindStrength = PresetTavernDusk.WindStrength * w0 + PresetAscentForest.WindStrength * w1 +
                               PresetRuinedShrine.WindStrength * w2 + PresetTigerArena.WindStrength * w3,
                NightFactor = PresetTavernDusk.NightFactor * w0 + PresetAscentForest.NightFactor * w1 +
                              PresetRuinedShrine.NightFactor * w2 + PresetTigerArena.NightFactor * w3,
                UseAcesTonemapping = useAces,
                PostExposure = PresetTavernDusk.PostExposure * w0 + PresetAscentForest.PostExposure * w1 +
                               PresetRuinedShrine.PostExposure * w2 + PresetTigerArena.PostExposure * w3,
                Contrast = PresetTavernDusk.Contrast * w0 + PresetAscentForest.Contrast * w1 +
                           PresetRuinedShrine.Contrast * w2 + PresetTigerArena.Contrast * w3,
                Saturation = PresetTavernDusk.Saturation * w0 + PresetAscentForest.Saturation * w1 +
                             PresetRuinedShrine.Saturation * w2 + PresetTigerArena.Saturation * w3,
                ColorFilter = PresetTavernDusk.ColorFilter * w0 + PresetAscentForest.ColorFilter * w1 +
                              PresetRuinedShrine.ColorFilter * w2 + PresetTigerArena.ColorFilter * w3,
                ColorTemperature = PresetTavernDusk.ColorTemperature * w0 + PresetAscentForest.ColorTemperature * w1 +
                                   PresetRuinedShrine.ColorTemperature * w2 + PresetTigerArena.ColorTemperature * w3,
                ColorTint = PresetTavernDusk.ColorTint * w0 + PresetAscentForest.ColorTint * w1 +
                            PresetRuinedShrine.ColorTint * w2 + PresetTigerArena.ColorTint * w3,
                SplitShadowTint = PresetTavernDusk.SplitShadowTint * w0 + PresetAscentForest.SplitShadowTint * w1 +
                                  PresetRuinedShrine.SplitShadowTint * w2 + PresetTigerArena.SplitShadowTint * w3,
                SplitHighlightTint = PresetTavernDusk.SplitHighlightTint * w0 + PresetAscentForest.SplitHighlightTint * w1 +
                                     PresetRuinedShrine.SplitHighlightTint * w2 + PresetTigerArena.SplitHighlightTint * w3,
                SplitBalance = PresetTavernDusk.SplitBalance * w0 + PresetAscentForest.SplitBalance * w1 +
                               PresetRuinedShrine.SplitBalance * w2 + PresetTigerArena.SplitBalance * w3,
                BloomThreshold = PresetTavernDusk.BloomThreshold * w0 + PresetAscentForest.BloomThreshold * w1 +
                                 PresetRuinedShrine.BloomThreshold * w2 + PresetTigerArena.BloomThreshold * w3,
                BloomIntensity = PresetTavernDusk.BloomIntensity * w0 + PresetAscentForest.BloomIntensity * w1 +
                                 PresetRuinedShrine.BloomIntensity * w2 + PresetTigerArena.BloomIntensity * w3,
                BloomTint = PresetTavernDusk.BloomTint * w0 + PresetAscentForest.BloomTint * w1 +
                            PresetRuinedShrine.BloomTint * w2 + PresetTigerArena.BloomTint * w3,
                VignetteIntensity = PresetTavernDusk.VignetteIntensity * w0 + PresetAscentForest.VignetteIntensity * w1 +
                                    PresetRuinedShrine.VignetteIntensity * w2 + PresetTigerArena.VignetteIntensity * w3,
                VignetteColor = PresetTavernDusk.VignetteColor * w0 + PresetAscentForest.VignetteColor * w1 +
                                PresetRuinedShrine.VignetteColor * w2 + PresetTigerArena.VignetteColor * w3
            };
        }

        private static float SmoothRange(float edge0, float edge1, float x) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));

        private static float BellCurve(float x, float center, float halfWidth)
        {
            float d = Mathf.Abs(x - center) / Mathf.Max(0.01f, halfWidth);
            if (d >= 1f) return 0f;
            float t = 1f - d;
            return t * t * (3f - 2f * t);
        }

        private static JingyangZoneWeights Normalize(float a, float b, float c, float d)
        {
            a = Mathf.Max(0f, a);
            b = Mathf.Max(0f, b);
            c = Mathf.Max(0f, c);
            d = Mathf.Max(0f, d);
            float sum = a + b + c + d;
            if (sum < 0.00001f)
                return new JingyangZoneWeights { TavernDusk = 1f };
            float inv = 1f / sum;
            return new JingyangZoneWeights
            {
                TavernDusk = a * inv,
                AscentForest = b * inv,
                RuinedShrine = c * inv,
                TigerArena = d * inv
            };
        }
    }

    [ExecuteAlways]
    [DefaultExecutionOrder(850)]
    [DisallowMultipleComponent]
    public sealed class JingyanggangUrpAtmosphere : MonoBehaviour
    {
        [SerializeField] private JingyanggangDriver _driver;
        [SerializeField] private Light _directionalLight;
        [SerializeField] private Camera _mainCamera;
        [SerializeField] private Volume _globalVolume;
        [SerializeField] private JingyanggangMicroDynamics _microDynamics;
        [SerializeField] private Light _bluestoneRimLight;
        [SerializeField] private bool _useAcesTonemapping = true;
        [SerializeField] private float _transitionSpeed = 3.6f;

        private VolumeProfile _runtimeProfile;
        private Tonemapping _tonemapping;
        private ColorAdjustments _colorAdjustments;
        private WhiteBalance _whiteBalance;
        private SplitToning _splitToning;
        private Bloom _bloom;
        private Vignette _vignette;

        private JingyangMoodSample _currentMood;
        private bool _initialized;

        public JingyangMoodSample CurrentMood => _currentMood;
        public Volume GlobalVolume => _globalVolume;
        public VolumeProfile ActiveVolumeProfile => _runtimeProfile;
        public Light MainDirectionalLight => _directionalLight;
        public Camera BoundCamera => _mainCamera;

        public void Configure(JingyanggangDriver driver, Light directionalLight, Camera mainCamera,
            JingyanggangMicroDynamics microDynamics, Light bluestoneRimLight)
        {
            _driver = driver;
            _directionalLight = directionalLight;
            _mainCamera = mainCamera;
            _microDynamics = microDynamics;
            _bluestoneRimLight = bluestoneRimLight;
            EnsureUrpPipelineAndVolume();
            ApplyImmediate(Vector3.zero, ChapterStage.Forest);
        }

        private void OnEnable()
        {
            EnsureUrpPipelineAndVolume();
            if (_driver != null && _driver.Hero != null)
                ApplyImmediate(_driver.Hero.position, _driver.CurrentChapterStage);
            else if (_directionalLight != null)
                ApplyImmediate(Vector3.zero, ChapterStage.Forest);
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

        private void LateUpdate()
        {
            if (_driver == null || _directionalLight == null) return;

            if (!_driver.IsInJingyanggangZone)
            {
                ApplyTownOrHighwayBaseline();
                return;
            }

            Vector3 pos = _driver.Hero != null ? _driver.Hero.position : Vector3.zero;
            JingyangMoodSample target = JingyangAtmosphereEvaluator.Evaluate(pos, _driver.CurrentChapterStage, _useAcesTonemapping);

            if (!_initialized || !Application.isPlaying)
            {
                _currentMood = target;
                _initialized = true;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-Mathf.Max(0.5f, _transitionSpeed) * Mathf.Min(0.1f, Time.deltaTime));
                _currentMood = JingyangAtmosphereEvaluator.LerpSample(_currentMood, target, blend);
            }

            ApplySampleToScene(_currentMood);
        }

        public JingyangMoodSample ApplyImmediate(Vector3 position, ChapterStage stage, bool? useAces = null)
        {
            if (useAces.HasValue) _useAcesTonemapping = useAces.Value;
            EnsureUrpPipelineAndVolume();
            _currentMood = JingyangAtmosphereEvaluator.Evaluate(position, stage, _useAcesTonemapping);
            _initialized = true;
            ApplySampleToScene(_currentMood);
            return _currentMood;
        }

        private void EnsureUrpPipelineAndVolume()
        {
            // Load the committed Jingyanggang URP pipeline asset if no render pipeline is currently active.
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

            if (_globalVolume == null)
            {
                Transform volNode = transform.Find("景阳冈 · URP全局后处理");
                GameObject go = volNode != null ? volNode.gameObject : new GameObject("景阳冈 · URP全局后处理");
                go.transform.SetParent(transform, false);
                _globalVolume = go.GetComponent<Volume>();
                if (_globalVolume == null) _globalVolume = go.AddComponent<Volume>();
            }

            _globalVolume.isGlobal = true;
            _globalVolume.priority = 10f;
            _globalVolume.weight = 1f;

            if (_runtimeProfile == null)
            {
                _runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                _runtimeProfile.name = "JingyanggangRuntimeVolumeProfile";
                _tonemapping = _runtimeProfile.Add<Tonemapping>(true);
                _colorAdjustments = _runtimeProfile.Add<ColorAdjustments>(true);
                _whiteBalance = _runtimeProfile.Add<WhiteBalance>(true);
                _splitToning = _runtimeProfile.Add<SplitToning>(true);
                _bloom = _runtimeProfile.Add<Bloom>(true);
                _vignette = _runtimeProfile.Add<Vignette>(true);
                _globalVolume.sharedProfile = _runtimeProfile;
            }
        }

        private void ApplySampleToScene(in JingyangMoodSample s)
        {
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
                _mainCamera.backgroundColor = Color.Lerp(s.FogColor, s.AmbientSky * 0.72f, 0.35f);
            }

            if (_bluestoneRimLight != null)
            {
                _bluestoneRimLight.enabled = s.BluestoneRimMultiplier > 0.05f;
                _bluestoneRimLight.intensity = 1.95f * s.BluestoneRimMultiplier;
            }

            if (_globalVolume != null)
            {
                _globalVolume.enabled = true;
                _globalVolume.weight = 1f;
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
                _bloom.scatter.Override(0.66f);
                _bloom.tint.Override(s.BloomTint);
            }

            if (_vignette != null)
            {
                _vignette.color.Override(s.VignetteColor);
                _vignette.intensity.Override(s.VignetteIntensity);
                _vignette.smoothness.Override(0.42f);
            }

            if (_microDynamics != null)
            {
                _microDynamics.SetEnvironmentFactors(s.WindStrength, s.NightFactor, true,
                    s.TavernLanternMultiplier, s.ShrineCandleMultiplier);
                if (!Application.isPlaying)
                    _microDynamics.StepSimulation(0f);
            }
        }

        private void ApplyTownOrHighwayBaseline()
        {
            // Yield cleanly to YangguUrpAtmosphere when active in Yanggu Town / Wu House (x=100..130) or during LeaveDoor cutscene.
            if (_driver.IsInYangguZone && GetComponent<YangguUrpAtmosphere>() != null)
            {
                if (_bluestoneRimLight != null) _bluestoneRimLight.enabled = false;
                if (_globalVolume != null) _globalVolume.weight = 0f;
                if (_microDynamics != null) _microDynamics.SetEnvironmentFactors(0.25f, 0f, false);
                return;
            }

            // Restore warm afternoon/dusk baseline when the player transitions into Yanggu Town (x=100) or Guandao (x=260),
            // leaving HighwayView ([DefaultExecutionOrder(900)]) free to adjust RenderSettings.fogDensity along the highway.
            if (_directionalLight != null)
            {
                _directionalLight.color = new Color(1f, 0.86f, 0.69f);
                _directionalLight.intensity = 1.14f;
                _directionalLight.shadowStrength = 0.87f;
                _directionalLight.transform.rotation = Quaternion.Euler(36f, -142f, 0f);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.72f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.54f, 0.49f, 0.46f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.32f, 0.29f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            var townFog = new Color(0.86f, 0.79f, 0.67f);
            RenderSettings.fogColor = townFog;
            if (_driver.Route == null || !_driver.Route.gameObject.activeInHierarchy)
                RenderSettings.fogDensity = 0.026f;

            if (_mainCamera != null)
                _mainCamera.backgroundColor = townFog;

            if (_bluestoneRimLight != null)
                _bluestoneRimLight.enabled = false;

            if (_globalVolume != null)
                _globalVolume.weight = 0.18f;

            if (_microDynamics != null)
                _microDynamics.SetEnvironmentFactors(0.25f, 0f, false);
        }
    }
}
#endif

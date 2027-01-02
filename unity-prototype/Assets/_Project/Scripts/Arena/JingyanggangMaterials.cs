#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Xingzhe.Arena
{
    public enum JingyangSurfaceKind
    {
        RammedEarthRoad,
        ForestGround,
        GneissRock,
        WetBluestone,
        StoneMoss,
        PineBark,
        DeadwoodBark,
        PineCanopy,
        PineCanopyDark,
        ShrubGrass,
        AgedTimber,
        WeatheredBrick,
        DarkRoofTile,
        MountainStream,
        WarmLanternPaper,
        WineBannerCloth,
        OfficialNoticePaper,
        VermilionSeal,
        CeramicBowl,
        WineLiquor,
        TigerFur,
        TigerStripeInk,
        TigerEyeAmber,
        InkMountainNear,
        InkMountainFar
    }

    public struct JingyangExternalTextures
    {
        public Texture2D GneissAlbedo;
        public Texture2D GneissNormal;
        public Texture2D SiltAlbedo;
        public Texture2D RoadRutsAlbedo;
    }

    public sealed class JingyanggangMaterialLibrary : IDisposable
    {
        public static readonly string[] UrpShaderFallbackOrder =
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Simple Lit",
            "Standard"
        };

        public static readonly string[] BuiltInShaderFallbackOrder =
        {
            "Standard",
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Simple Lit"
        };

        private readonly Dictionary<JingyangSurfaceKind, Material> _materials = new Dictionary<JingyangSurfaceKind, Material>();
        private readonly List<Texture2D> _generatedTextures = new List<Texture2D>();
        private readonly JingyangExternalTextures _external;
        private readonly bool _preferUrp;
        private readonly Shader _litShader;

        private Texture2D _procStoneAlbedo, _procStoneNormal;
        private Texture2D _procEarthAlbedo, _procEarthNormal;
        private Texture2D _procBarkAlbedo, _procBarkNormal;
        private Texture2D _procFoliageAlbedo, _procFoliageNormal;
        private Texture2D _procBrickAlbedo, _procBrickNormal;
        private Texture2D _procTileAlbedo, _procTileNormal;
        private Texture2D _procTimberAlbedo, _procTimberNormal;
        private Texture2D _procNoticeAlbedo;

        public Shader ActiveLitShader => _litShader;
        public bool UsingUrp => _preferUrp;
        public IReadOnlyDictionary<JingyangSurfaceKind, Material> Materials => _materials;

        public JingyanggangMaterialLibrary(JingyangExternalTextures external = default, bool? forceUrp = null,
            Func<string, Shader> shaderFinder = null)
        {
            _external = external;
            _preferUrp = forceUrp ?? IsUrpPipelineActive();
            _litShader = ResolveLitShader(_preferUrp, shaderFinder);
            BuildProceduralMaps();
        }

        public static bool IsUrpPipelineActive() =>
            GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset;

        public static Shader ResolveLitShader(bool preferUrp, Func<string, Shader> shaderFinder = null)
        {
            var finder = shaderFinder ?? Shader.Find;
            var chain = preferUrp ? UrpShaderFallbackOrder : BuiltInShaderFallbackOrder;
            for (int i = 0; i < chain.Length; i++)
            {
                var candidate = finder(chain[i]);
                if (IsValidShader(candidate))
                    return candidate;
            }
            var unlit = finder("Unlit/Color");
            return IsValidShader(unlit) ? unlit : Shader.Find("Sprites/Default");
        }

        public static bool IsValidShader(Shader shader) =>
            shader != null &&
            shader.isSupported &&
            !string.Equals(shader.name, "Hidden/InternalErrorShader", StringComparison.Ordinal);

        public static bool IsIntentionalNonLitShader(string shaderName)
        {
            if (string.IsNullOrEmpty(shaderName)) return false;
            return shaderName.StartsWith("Xingzhe/", StringComparison.Ordinal) ||
                   shaderName.StartsWith("Unlit/", StringComparison.Ordinal) ||
                   shaderName.StartsWith("GUI/", StringComparison.Ordinal) ||
                   shaderName.StartsWith("Hidden/TextCore", StringComparison.Ordinal) ||
                   shaderName.StartsWith("Sprites/", StringComparison.Ordinal) ||
                   shaderName.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal);
        }

        public Material Get(JingyangSurfaceKind kind)
        {
            if (_materials.TryGetValue(kind, out var existing) && existing != null)
                return existing;

            Material mat = CreateSurfaceMaterial(kind);
            _materials[kind] = mat;
            return mat;
        }

        private Material CreateSurfaceMaterial(JingyangSurfaceKind kind)
        {
            var mat = new Material(_litShader)
            {
                name = "Jingyang_" + kind,
                enableInstancing = true
            };

            Texture2D stoneTex = _external.GneissAlbedo != null ? _external.GneissAlbedo : _procStoneAlbedo;
            Texture2D stoneNrm = _external.GneissNormal != null ? _external.GneissNormal : _procStoneNormal;
            Texture2D siltTex = _external.SiltAlbedo != null ? _external.SiltAlbedo : _procEarthAlbedo;
            Texture2D rutsTex = _external.RoadRutsAlbedo != null ? _external.RoadRutsAlbedo : siltTex;

            switch (kind)
            {
                case JingyangSurfaceKind.RammedEarthRoad:
                    ConfigurePbr(mat, new Color(0.68f, 0.55f, 0.41f), rutsTex, _procEarthNormal,
                        smoothness: 0.11f, metallic: 0f, bumpScale: 0.85f, tiling: new Vector2(1.4f, 1.4f));
                    break;

                case JingyangSurfaceKind.ForestGround:
                    ConfigurePbr(mat, new Color(0.30f, 0.35f, 0.25f), siltTex, _procEarthNormal,
                        smoothness: 0.09f, metallic: 0f, bumpScale: 0.78f, tiling: new Vector2(6f, 9f));
                    break;

                case JingyangSurfaceKind.GneissRock:
                    ConfigurePbr(mat, new Color(0.50f, 0.54f, 0.56f), stoneTex, stoneNrm,
                        smoothness: 0.21f, metallic: 0.02f, bumpScale: 1.05f, tiling: new Vector2(0.85f, 0.85f));
                    break;

                case JingyangSurfaceKind.WetBluestone:
                    // Smooth dew-wet bluestone slab: catches cold moonlight rim specular and normal micro-relief.
                    ConfigurePbr(mat, new Color(0.46f, 0.56f, 0.63f), stoneTex, stoneNrm,
                        smoothness: 0.64f, metallic: 0.09f, bumpScale: 0.92f, tiling: new Vector2(1.35f, 1.35f));
                    break;

                case JingyangSurfaceKind.StoneMoss:
                    ConfigurePbr(mat, new Color(0.20f, 0.33f, 0.23f), _procFoliageAlbedo, _procEarthNormal,
                        smoothness: 0.08f, metallic: 0f, bumpScale: 0.95f, tiling: new Vector2(2.4f, 2.4f));
                    break;

                case JingyangSurfaceKind.PineBark:
                    ConfigurePbr(mat, new Color(0.34f, 0.23f, 0.16f), _procBarkAlbedo, _procBarkNormal,
                        smoothness: 0.10f, metallic: 0f, bumpScale: 1.18f, tiling: new Vector2(1.5f, 3.2f));
                    break;

                case JingyangSurfaceKind.DeadwoodBark:
                    ConfigurePbr(mat, new Color(0.42f, 0.39f, 0.36f), _procBarkAlbedo, _procBarkNormal,
                        smoothness: 0.07f, metallic: 0f, bumpScale: 1.05f, tiling: new Vector2(1.2f, 2.8f));
                    break;

                case JingyangSurfaceKind.PineCanopy:
                    ConfigurePbr(mat, new Color(0.14f, 0.28f, 0.24f), _procFoliageAlbedo, _procFoliageNormal,
                        smoothness: 0.17f, metallic: 0f, bumpScale: 0.72f, tiling: new Vector2(2.2f, 2.2f));
                    break;

                case JingyangSurfaceKind.PineCanopyDark:
                    ConfigurePbr(mat, new Color(0.09f, 0.20f, 0.19f), _procFoliageAlbedo, _procFoliageNormal,
                        smoothness: 0.15f, metallic: 0f, bumpScale: 0.68f, tiling: new Vector2(2.0f, 2.0f));
                    break;

                case JingyangSurfaceKind.ShrubGrass:
                    ConfigurePbr(mat, new Color(0.24f, 0.34f, 0.22f), _procFoliageAlbedo, _procFoliageNormal,
                        smoothness: 0.13f, metallic: 0f, bumpScale: 0.60f, tiling: new Vector2(1.8f, 1.8f));
                    break;

                case JingyangSurfaceKind.AgedTimber:
                    ConfigurePbr(mat, new Color(0.38f, 0.24f, 0.15f), _procTimberAlbedo, _procTimberNormal,
                        smoothness: 0.16f, metallic: 0f, bumpScale: 0.82f, tiling: new Vector2(1.4f, 2.2f));
                    break;

                case JingyangSurfaceKind.WeatheredBrick:
                    ConfigurePbr(mat, new Color(0.49f, 0.47f, 0.44f), _procBrickAlbedo, _procBrickNormal,
                        smoothness: 0.12f, metallic: 0f, bumpScale: 1.02f, tiling: new Vector2(1.8f, 1.8f));
                    break;

                case JingyangSurfaceKind.DarkRoofTile:
                    ConfigurePbr(mat, new Color(0.18f, 0.21f, 0.25f), _procTileAlbedo, _procTileNormal,
                        smoothness: 0.30f, metallic: 0.04f, bumpScale: 1.10f, tiling: new Vector2(3.2f, 2.4f));
                    break;

                case JingyangSurfaceKind.MountainStream:
                    ConfigurePbr(mat, new Color(0.18f, 0.32f, 0.36f), _procStoneAlbedo, _procEarthNormal,
                        smoothness: 0.88f, metallic: 0.14f, bumpScale: 0.34f, tiling: new Vector2(2.0f, 8.0f));
                    break;

                case JingyangSurfaceKind.WarmLanternPaper:
                    ConfigurePbr(mat, new Color(1.00f, 0.78f, 0.42f), null, null,
                        smoothness: 0.25f, metallic: 0f, bumpScale: 0f, tiling: Vector2.one,
                        emission: new Color(1.85f, 1.08f, 0.36f));
                    break;

                case JingyangSurfaceKind.WineBannerCloth:
                    ConfigurePbr(mat, new Color(0.78f, 0.16f, 0.09f), _procTimberAlbedo, _procFoliageNormal,
                        smoothness: 0.12f, metallic: 0f, bumpScale: 0.38f, tiling: new Vector2(1.5f, 2.0f));
                    break;

                case JingyangSurfaceKind.OfficialNoticePaper:
                    ConfigurePbr(mat, new Color(0.91f, 0.83f, 0.66f), _procNoticeAlbedo, _procEarthNormal,
                        smoothness: 0.10f, metallic: 0f, bumpScale: 0.25f, tiling: Vector2.one);
                    break;

                case JingyangSurfaceKind.VermilionSeal:
                    ConfigurePbr(mat, new Color(0.76f, 0.12f, 0.07f), null, _procEarthNormal,
                        smoothness: 0.22f, metallic: 0f, bumpScale: 0.20f, tiling: Vector2.one,
                        emission: new Color(0.24f, 0.03f, 0.01f));
                    break;

                case JingyangSurfaceKind.CeramicBowl:
                    ConfigurePbr(mat, new Color(0.84f, 0.79f, 0.69f), stoneTex, null,
                        smoothness: 0.56f, metallic: 0.02f, bumpScale: 0f, tiling: Vector2.one);
                    break;

                case JingyangSurfaceKind.WineLiquor:
                    ConfigurePbr(mat, new Color(0.92f, 0.74f, 0.42f), null, null,
                        smoothness: 0.92f, metallic: 0.05f, bumpScale: 0f, tiling: Vector2.one);
                    break;

                case JingyangSurfaceKind.TigerFur:
                    ConfigurePbr(mat, new Color(0.88f, 0.53f, 0.16f), _procBarkAlbedo, _procFoliageNormal,
                        smoothness: 0.20f, metallic: 0f, bumpScale: 0.45f, tiling: new Vector2(2.2f, 2.2f));
                    break;

                case JingyangSurfaceKind.TigerStripeInk:
                    ConfigurePbr(mat, new Color(0.11f, 0.10f, 0.11f), null, null,
                        smoothness: 0.16f, metallic: 0f, bumpScale: 0f, tiling: Vector2.one);
                    break;

                case JingyangSurfaceKind.TigerEyeAmber:
                    ConfigurePbr(mat, new Color(1.00f, 0.76f, 0.20f), null, null,
                        smoothness: 0.85f, metallic: 0f, bumpScale: 0f, tiling: Vector2.one,
                        emission: new Color(1.55f, 0.95f, 0.18f));
                    break;

                case JingyangSurfaceKind.InkMountainNear:
                    ConfigurePbr(mat, new Color(0.15f, 0.21f, 0.26f), stoneTex, stoneNrm,
                        smoothness: 0.05f, metallic: 0f, bumpScale: 0.45f, tiling: new Vector2(2.5f, 1.5f));
                    break;

                default: // InkMountainFar
                    ConfigurePbr(mat, new Color(0.11f, 0.16f, 0.22f), null, null,
                        smoothness: 0.02f, metallic: 0f, bumpScale: 0f, tiling: Vector2.one);
                    break;
            }

            return mat;
        }

        public static void ConfigurePbr(Material mat, Color baseColor, Texture2D albedo, Texture2D normalMap,
            float smoothness, float metallic, float bumpScale, Vector2 tiling, Color emission = default)
        {
            if (mat == null) return;

            mat.color = baseColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);

            if (albedo != null)
            {
                mat.mainTexture = albedo;
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", albedo);
                    mat.SetTextureScale("_BaseMap", tiling);
                }
                if (mat.HasProperty("_MainTex"))
                {
                    mat.SetTexture("_MainTex", albedo);
                    mat.SetTextureScale("_MainTex", tiling);
                }
            }

            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

            if (normalMap != null && bumpScale > 0.001f && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normalMap);
                mat.SetTextureScale("_BumpMap", tiling);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (emission.maxColorComponent > 0.001f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
        }

        // Ensures every renderer in the scene (including Yanggu Town x=100, Guandao x=260, WuSong FBX)
        // uses a valid shader for the active pipeline without magenta/error shaders or lost PBR properties.
        public static int UpgradeRenderersForActivePipeline(Transform root, Func<string, Shader> shaderFinder = null)
        {
            if (root == null) return 0;
            bool urp = IsUrpPipelineActive();
            Shader targetShader = ResolveLitShader(urp, shaderFinder);
            if (!IsValidShader(targetShader)) return 0;

            var upgradedCache = new Dictionary<Material, Material>();
            int convertedCount = 0;

            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || renderer.GetComponent<TextMesh>() != null) continue;
                var shared = renderer.sharedMaterials;
                bool changed = false;

                for (int i = 0; i < shared.Length; i++)
                {
                    var src = shared[i];
                    if (src == null)
                    {
                        shared[i] = new Material(targetShader) { name = "Fallback_Lit", enableInstancing = true };
                        changed = true;
                        convertedCount++;
                        continue;
                    }

                    string shaderName = src.shader != null ? src.shader.name : string.Empty;
                    bool invalid = !IsValidShader(src.shader);
                    bool needsUrpUpgrade = urp && !invalid && !IsIntentionalNonLitShader(shaderName);
                    bool needsBuiltInFallback = !urp && !invalid &&
                        shaderName.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal);

                    if (!invalid && !needsUrpUpgrade && !needsBuiltInFallback)
                    {
                        SyncLitPropertiesInPlace(src);
                        continue;
                    }

                    if (!upgradedCache.TryGetValue(src, out var converted))
                    {
                        converted = ConvertMaterialToShader(src, targetShader);
                        upgradedCache[src] = converted;
                        convertedCount++;
                    }
                    shared[i] = converted;
                    changed = true;
                }

                if (changed)
                    renderer.sharedMaterials = shared;
            }

            return convertedCount;
        }

        public static Material ConvertMaterialToShader(Material src, Shader targetShader)
        {
            Color tint = Color.white;
            if (src.HasProperty("_BaseColor")) tint = src.GetColor("_BaseColor");
            else if (src.HasProperty("_Color")) tint = src.GetColor("_Color");

            Texture mainTex = null;
            Vector2 scale = Vector2.one;
            Vector2 offset = Vector2.zero;
            if (src.HasProperty("_BaseMap") && src.GetTexture("_BaseMap") != null)
            {
                mainTex = src.GetTexture("_BaseMap");
                scale = src.GetTextureScale("_BaseMap");
                offset = src.GetTextureOffset("_BaseMap");
            }
            else if (src.HasProperty("_MainTex") && src.GetTexture("_MainTex") != null)
            {
                mainTex = src.GetTexture("_MainTex");
                scale = src.GetTextureScale("_MainTex");
                offset = src.GetTextureOffset("_MainTex");
            }

            float smoothness = 0.14f;
            if (src.HasProperty("_Glossiness")) smoothness = src.GetFloat("_Glossiness");
            else if (src.HasProperty("_Smoothness")) smoothness = src.GetFloat("_Smoothness");
            // Imported untextured FBX materials often default to 0.5 plastic gloss; clamp legacy Standard materials slightly unless wet/water.
            if (src.shader != null && src.shader.name == "Standard" && Mathf.Approximately(smoothness, 0.5f))
                smoothness = 0.16f;

            float metallic = src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f;
            Texture bumpMap = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : null;
            float bumpScale = src.HasProperty("_BumpScale") ? src.GetFloat("_BumpScale") : 1f;

            var dst = new Material(targetShader)
            {
                name = src.name + "_PipelineLit",
                enableInstancing = true
            };

            dst.color = tint;
            if (dst.HasProperty("_BaseColor")) dst.SetColor("_BaseColor", tint);
            if (dst.HasProperty("_Color")) dst.SetColor("_Color", tint);

            if (mainTex != null)
            {
                dst.mainTexture = mainTex;
                if (dst.HasProperty("_BaseMap"))
                {
                    dst.SetTexture("_BaseMap", mainTex);
                    dst.SetTextureScale("_BaseMap", scale);
                    dst.SetTextureOffset("_BaseMap", offset);
                }
                if (dst.HasProperty("_MainTex"))
                {
                    dst.SetTexture("_MainTex", mainTex);
                    dst.SetTextureScale("_MainTex", scale);
                    dst.SetTextureOffset("_MainTex", offset);
                }
            }

            if (dst.HasProperty("_Smoothness")) dst.SetFloat("_Smoothness", smoothness);
            if (dst.HasProperty("_Glossiness")) dst.SetFloat("_Glossiness", smoothness);
            if (dst.HasProperty("_Metallic")) dst.SetFloat("_Metallic", metallic);

            if (bumpMap != null && dst.HasProperty("_BumpMap"))
            {
                dst.SetTexture("_BumpMap", bumpMap);
                if (dst.HasProperty("_BumpScale")) dst.SetFloat("_BumpScale", bumpScale);
                dst.EnableKeyword("_NORMALMAP");
            }

            return dst;
        }

        private static void SyncLitPropertiesInPlace(Material mat)
        {
            if (mat == null) return;
            // Keep _Glossiness and _Smoothness aligned when scene builders only set _Glossiness (e.g. GuandaoArt).
            if (mat.HasProperty("_Smoothness") && mat.HasProperty("_Glossiness"))
            {
                float g = mat.GetFloat("_Glossiness");
                float s = mat.GetFloat("_Smoothness");
                if (!Mathf.Approximately(g, 0.5f) && Mathf.Approximately(s, 0.5f))
                    mat.SetFloat("_Smoothness", g);
            }
            if (mat.HasProperty("_BaseMap") && mat.HasProperty("_MainTex"))
            {
                var main = mat.GetTexture("_MainTex");
                if (main != null && mat.GetTexture("_BaseMap") == null)
                    mat.SetTexture("_BaseMap", main);
            }
        }

        private void BuildProceduralMaps()
        {
            const int size = 128;
            _procStoneAlbedo = MakeTexture("Proc_GneissAlbedo", size, false, (u, v) =>
            {
                float n = Fbm(u * 7f, v * 7f, 4) * 0.65f + Fbm(u * 23f, v * 19f, 2) * 0.35f;
                float vein = Mathf.Abs(Mathf.Sin((u * 3.5f + v * 1.8f + n * 1.2f) * Mathf.PI * 2f));
                float shade = Mathf.Lerp(0.58f, 0.96f, n) * Mathf.Lerp(0.84f, 1.04f, vein);
                return new Color(shade * 0.94f, shade * 0.97f, shade, 1f);
            });
            _procStoneNormal = MakeNormalFromHeight("Proc_GneissNormal", size, 2.4f,
                (u, v) => Fbm(u * 9f, v * 9f, 4) * 0.7f + Fbm(u * 26f, v * 26f, 2) * 0.3f);

            _procEarthAlbedo = MakeTexture("Proc_EarthAlbedo", size, false, (u, v) =>
            {
                float grain = Fbm(u * 14f, v * 14f, 4);
                float rut = 0.88f + 0.12f * Mathf.Cos(u * Mathf.PI * 6f + grain * 1.8f);
                float g = Mathf.Lerp(0.68f, 1.0f, grain) * rut;
                return new Color(g, g * 0.93f, g * 0.84f, 1f);
            });
            _procEarthNormal = MakeNormalFromHeight("Proc_EarthNormal", size, 1.9f,
                (u, v) => Fbm(u * 16f, v * 16f, 3) * 0.75f + 0.25f * Mathf.Sin(u * Mathf.PI * 6f));

            _procBarkAlbedo = MakeTexture("Proc_PineBarkAlbedo", size, false, (u, v) =>
            {
                float ridge = Mathf.Abs(Mathf.Sin((u * 11f + Fbm(u * 5f, v * 12f, 3) * 1.7f) * Mathf.PI));
                float scale = Fbm(u * 8f, v * 22f, 3);
                float val = Mathf.Lerp(0.52f, 1.02f, ridge * 0.65f + scale * 0.35f);
                return new Color(val, val * 0.90f, val * 0.82f, 1f);
            });
            _procBarkNormal = MakeNormalFromHeight("Proc_PineBarkNormal", size, 3.1f,
                (u, v) => Mathf.Abs(Mathf.Sin((u * 11f + Fbm(u * 5f, v * 12f, 3) * 1.7f) * Mathf.PI)));

            _procFoliageAlbedo = MakeTexture("Proc_PineNeedleAlbedo", size, false, (u, v) =>
            {
                float fan = Fbm(u * 18f, v * 18f, 3);
                float needle = 0.75f + 0.25f * Mathf.Sin((u * 28f + v * 14f + fan * 3f) * Mathf.PI);
                float lum = Mathf.Lerp(0.66f, 1.06f, fan) * needle;
                return new Color(lum * 0.88f, lum, lum * 0.94f, 1f);
            });
            _procFoliageNormal = MakeNormalFromHeight("Proc_PineNeedleNormal", size, 1.5f,
                (u, v) => Fbm(u * 20f, v * 20f, 3));

            _procBrickAlbedo = MakeTexture("Proc_WeatheredBrickAlbedo", size, false, (u, v) =>
            {
                float row = Mathf.Floor(v * 8f);
                float brickU = Frac(u * 4f + (row % 2f) * 0.5f);
                float brickV = Frac(v * 8f);
                float mortar = (brickU < 0.07f || brickV < 0.11f) ? 0.72f : 1.0f;
                float mottle = Fbm(u * 6f, v * 6f, 4);
                float plaster = mottle > 0.62f ? 1.16f : 1.0f;
                float s = Mathf.Lerp(0.65f, 0.98f, mottle) * mortar * plaster;
                return new Color(s, s * 0.98f, s * 0.94f, 1f);
            });
            _procBrickNormal = MakeNormalFromHeight("Proc_WeatheredBrickNormal", size, 2.6f, (u, v) =>
            {
                float row = Mathf.Floor(v * 8f);
                float brickU = Frac(u * 4f + (row % 2f) * 0.5f);
                float brickV = Frac(v * 8f);
                float mortar = (brickU < 0.07f || brickV < 0.11f) ? 0.2f : 0.85f;
                return mortar + Fbm(u * 12f, v * 12f, 3) * 0.35f;
            });

            _procTileAlbedo = MakeTexture("Proc_DarkRoofTileAlbedo", size, false, (u, v) =>
            {
                float rib = 0.72f + 0.28f * Mathf.Sin(u * Mathf.PI * 16f);
                float lap = 0.86f + 0.14f * Frac(v * 10f);
                float wear = Mathf.Lerp(0.84f, 1.08f, Fbm(u * 9f, v * 9f, 3));
                float c = rib * lap * wear;
                return new Color(c * 0.92f, c * 0.96f, c, 1f);
            });
            _procTileNormal = MakeNormalFromHeight("Proc_DarkRoofTileNormal", size, 2.8f,
                (u, v) => 0.5f + 0.4f * Mathf.Sin(u * Mathf.PI * 16f) + 0.1f * Frac(v * 10f));

            _procTimberAlbedo = MakeTexture("Proc_AgedTimberAlbedo", size, false, (u, v) =>
            {
                float grain = 0.80f + 0.20f * Mathf.Sin((u * 18f + Fbm(u * 4f, v * 3f, 2) * 2.2f) * Mathf.PI);
                float knot = Mathf.Lerp(0.75f, 1.05f, Fbm(u * 7f, v * 16f, 3));
                float c = grain * knot;
                return new Color(c, c * 0.91f, c * 0.82f, 1f);
            });
            _procTimberNormal = MakeNormalFromHeight("Proc_AgedTimberNormal", size, 1.6f,
                (u, v) => 0.5f + 0.35f * Mathf.Sin((u * 18f + Fbm(u * 4f, v * 3f, 2) * 2.2f) * Mathf.PI));

            _procNoticeAlbedo = MakeTexture("Proc_NoticePaper", size, false, (u, v) =>
            {
                float paper = Mathf.Lerp(0.88f, 1.0f, Fbm(u * 10f, v * 10f, 3));
                bool outerTrim = u < 0.06f || u > 0.94f || v < 0.05f || v > 0.95f;
                bool innerLine = !outerTrim && (Mathf.Abs(u - 0.09f) < 0.008f || Mathf.Abs(u - 0.91f) < 0.008f ||
                                                Mathf.Abs(v - 0.08f) < 0.008f || Mathf.Abs(v - 0.92f) < 0.008f);
                // Faint traditional vertical xuan-paper grid lines so the real Chinese calligraphy TextMesh reads cleanly.
                float colRule = Mathf.Abs(Frac(u * 5f) - 0.5f) > 0.47f && v > 0.10f && v < 0.90f ? 0.91f : 1.0f;
                float lum = outerTrim ? paper * 0.74f : (innerLine ? paper * 0.56f : paper * colRule);
                return new Color(lum, lum * 0.93f, lum * 0.78f, 1f);
            });
        }

        private Texture2D MakeTexture(string texName, int size, bool linear, Func<float, float, Color> pixel)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, linear)
            {
                name = texName,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var colors = new Color[size * size];
            float inv = 1f / size;
            for (int y = 0; y < size; y++)
            {
                float v = y * inv;
                int row = y * size;
                for (int x = 0; x < size; x++)
                    colors[row + x] = pixel(x * inv, v);
            }
            tex.SetPixels(colors);
            tex.Apply(true, false);
            _generatedTextures.Add(tex);
            return tex;
        }

        private Texture2D MakeNormalFromHeight(string texName, int size, float strength, Func<float, float, float> height)
        {
            float step = 1f / size;
            // With A = 1.0 and linear = true, both Desktop DXT5nm (packed.x * packed.w, packed.y)
            // and Mobile RGB normal unpacking decode identically to tangent-space (nx, ny, nz).
            return MakeTexture(texName, size, true, (u, v) =>
            {
                float hL = height(Mathf.Repeat(u - step, 1f), v);
                float hR = height(Mathf.Repeat(u + step, 1f), v);
                float hD = height(u, Mathf.Repeat(v - step, 1f));
                float hU = height(u, Mathf.Repeat(v + step, 1f));
                var n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            });
        }

        private static float Frac(float x) => x - Mathf.Floor(x);

        private static float Hash21(float x, float y)
        {
            float h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        private static float ValueNoise(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash21(ix, iy);
            float b = Hash21(ix + 1f, iy);
            float c = Hash21(ix, iy + 1f);
            float d = Hash21(ix + 1f, iy + 1f);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += ValueNoise(x, y) * amp;
                norm += amp;
                x *= 2.03f;
                y *= 2.01f;
                amp *= 0.5f;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        public void Dispose()
        {
            foreach (var pair in _materials)
            {
                if (pair.Value != null)
                    DestroySafe(pair.Value);
            }
            _materials.Clear();

            for (int i = 0; i < _generatedTextures.Count; i++)
            {
                if (_generatedTextures[i] != null)
                    DestroySafe(_generatedTextures[i]);
            }
            _generatedTextures.Clear();
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
#endif

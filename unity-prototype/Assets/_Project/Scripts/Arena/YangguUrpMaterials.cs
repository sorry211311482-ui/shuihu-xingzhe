#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Xingzhe.Arena
{
    public enum YangguSurfaceKind
    {
        CityGrayBrick,
        WhiteLimePlaster,
        MossyDampDado,
        AgedElmTimber,
        LatticeWindowWood,
        VermilionLacquer,
        BlueBlackRoofTile,
        BluestoneSlab,
        BluestoneCurb,
        RoadShoulderSilt,
        ShopBannerIndigo,
        ShopBannerSaffron,
        ShopBannerCrimson,
        ShopBannerHemp,
        WovenBambooSteamer,
        SteamedCakeDough,
        WarmRedLantern,
        TranslucentWindowPaper,
        KitchenHearthBrick,
        HearthEmberGlow,
        CastIronWok,
        CoarseCeramicBowl,
        TarnishedSilver,
        DistantCitySilhouetteNear,
        DistantCitySilhouetteFar
    }

    public struct YangguExternalTextures
    {
        public Texture2D GneissAlbedo;
        public Texture2D GneissNormal;
        public Texture2D SiltAlbedo;
    }

    public sealed class YangguUrpMaterialLibrary : IDisposable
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

        public static readonly string[] UrpTransparentUnlitFallbackOrder =
        {
            "Universal Render Pipeline/Unlit",
            "Sprites/Default",
            "Unlit/Transparent"
        };

        private readonly Dictionary<YangguSurfaceKind, Material> _materials = new Dictionary<YangguSurfaceKind, Material>();
        private readonly List<Material> _upgradedVariants = new List<Material>();
        private readonly List<Texture2D> _generatedTextures = new List<Texture2D>();
        private readonly YangguExternalTextures _external;
        private readonly bool _preferUrp;
        private readonly Shader _litShader;

        private Texture2D _procBrickAlbedo, _procBrickNormal;
        private Texture2D _procPlasterAlbedo, _procPlasterNormal;
        private Texture2D _procDadoAlbedo, _procDadoNormal;
        private Texture2D _procTimberAlbedo, _procTimberNormal;
        private Texture2D _procTileAlbedo, _procTileNormal;
        private Texture2D _procFabricAlbedo, _procFabricNormal;
        private Texture2D _procBambooAlbedo, _procBambooNormal;
        private Texture2D _procStoneAlbedo, _procStoneNormal;
        private Texture2D _procEarthAlbedo, _procEarthNormal;
        private Texture2D _procPaperAlbedo;

        public Shader ActiveLitShader => _litShader;
        public bool UsingUrp => _preferUrp;
        public IReadOnlyDictionary<YangguSurfaceKind, Material> Materials => _materials;

        public YangguUrpMaterialLibrary(YangguExternalTextures external = default, bool? forceUrp = null,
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

        public static Shader ResolveTransparentShadowShader(bool preferUrp, Func<string, Shader> shaderFinder = null)
        {
            var finder = shaderFinder ?? Shader.Find;
            if (preferUrp)
            {
                for (int i = 0; i < UrpTransparentUnlitFallbackOrder.Length; i++)
                {
                    var candidate = finder(UrpTransparentUnlitFallbackOrder[i]);
                    if (IsValidShader(candidate))
                        return candidate;
                }
            }
            var legacy = finder("Unlit/Transparent");
            if (IsValidShader(legacy)) return legacy;
            return finder("Sprites/Default");
        }

        public static bool IsValidShader(Shader shader) =>
            shader != null &&
            shader.isSupported &&
            !string.Equals(shader.name, "Hidden/InternalErrorShader", StringComparison.Ordinal);

        public static Material CreateFootContactShadowMaterial(Texture2D fadeTexture, bool? forceUrp = null,
            Func<string, Shader> shaderFinder = null)
        {
            bool urp = forceUrp ?? IsUrpPipelineActive();
            Shader shader = ResolveTransparentShadowShader(urp, shaderFinder);
            var mat = new Material(shader)
            {
                name = "Yanggu_FootContactShadow_URP",
                enableInstancing = true,
                renderQueue = (int)RenderQueue.Transparent
            };

            mat.color = Color.white;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

            if (fadeTexture != null)
            {
                mat.mainTexture = fadeTexture;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", fadeTexture);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", fadeTexture);
            }

            // Configure Universal Render Pipeline/Unlit transparent alpha blending cleanly.
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);     // Alpha
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Back);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Transparent");

            return mat;
        }

        public Material Get(YangguSurfaceKind kind)
        {
            if (_materials.TryGetValue(kind, out var existing) && existing != null)
                return existing;

            Material created = CreateSurfaceMaterial(kind);
            _materials[kind] = created;
            return created;
        }

        private Material CreateSurfaceMaterial(YangguSurfaceKind kind)
        {
            var mat = new Material(_litShader)
            {
                name = "Yanggu_" + kind,
                enableInstancing = true
            };

            Texture2D stoneTex = _external.GneissAlbedo != null ? _external.GneissAlbedo : _procStoneAlbedo;
            Texture2D stoneNrm = _external.GneissNormal != null ? _external.GneissNormal : _procStoneNormal;
            Texture2D siltTex = _external.SiltAlbedo != null ? _external.SiltAlbedo : _procEarthAlbedo;

            switch (kind)
            {
                case YangguSurfaceKind.CityGrayBrick:
                    ConfigurePbr(mat, new Color(0.49f, 0.50f, 0.51f), _procBrickAlbedo, _procBrickNormal,
                        smoothness: 0.14f, metallic: 0f, bumpScale: 1.05f, tiling: new Vector2(2.2f, 2.0f));
                    break;

                case YangguSurfaceKind.WhiteLimePlaster:
                    ConfigurePbr(mat, new Color(0.87f, 0.82f, 0.72f), _procPlasterAlbedo, _procPlasterNormal,
                        smoothness: 0.11f, metallic: 0f, bumpScale: 0.72f, tiling: new Vector2(1.8f, 1.6f));
                    break;

                case YangguSurfaceKind.MossyDampDado:
                    ConfigurePbr(mat, new Color(0.37f, 0.40f, 0.35f), _procDadoAlbedo, _procDadoNormal,
                        smoothness: 0.23f, metallic: 0f, bumpScale: 1.12f, tiling: new Vector2(2.4f, 1.2f));
                    break;

                case YangguSurfaceKind.AgedElmTimber:
                    ConfigurePbr(mat, new Color(0.36f, 0.23f, 0.15f), _procTimberAlbedo, _procTimberNormal,
                        smoothness: 0.19f, metallic: 0f, bumpScale: 0.92f, tiling: new Vector2(1.5f, 2.4f));
                    break;

                case YangguSurfaceKind.LatticeWindowWood:
                    ConfigurePbr(mat, new Color(0.48f, 0.31f, 0.18f), _procTimberAlbedo, _procTimberNormal,
                        smoothness: 0.27f, metallic: 0f, bumpScale: 0.68f, tiling: new Vector2(1.2f, 2.0f));
                    break;

                case YangguSurfaceKind.VermilionLacquer:
                    ConfigurePbr(mat, new Color(0.67f, 0.16f, 0.09f), _procTimberAlbedo, _procTimberNormal,
                        smoothness: 0.35f, metallic: 0.02f, bumpScale: 0.52f, tiling: new Vector2(1.2f, 2.2f));
                    break;

                case YangguSurfaceKind.BlueBlackRoofTile:
                    ConfigurePbr(mat, new Color(0.19f, 0.22f, 0.26f), _procTileAlbedo, _procTileNormal,
                        smoothness: 0.31f, metallic: 0.04f, bumpScale: 1.15f, tiling: new Vector2(3.6f, 2.6f));
                    break;

                case YangguSurfaceKind.BluestoneSlab:
                    ConfigurePbr(mat, new Color(0.76f, 0.78f, 0.80f), stoneTex, stoneNrm,
                        smoothness: 0.26f, metallic: 0.02f, bumpScale: 0.86f, tiling: new Vector2(1.4f, 1.4f));
                    break;

                case YangguSurfaceKind.BluestoneCurb:
                    ConfigurePbr(mat, new Color(0.62f, 0.65f, 0.67f), stoneTex, stoneNrm,
                        smoothness: 0.22f, metallic: 0.02f, bumpScale: 0.96f, tiling: new Vector2(1.2f, 1.2f));
                    break;

                case YangguSurfaceKind.RoadShoulderSilt:
                    ConfigurePbr(mat, new Color(0.50f, 0.48f, 0.45f), siltTex, _procEarthNormal,
                        smoothness: 0.07f, metallic: 0f, bumpScale: 0.82f, tiling: new Vector2(2.4f, 16.0f));
                    break;

                case YangguSurfaceKind.ShopBannerIndigo:
                    ConfigurePbr(mat, new Color(0.18f, 0.32f, 0.42f), _procFabricAlbedo, _procFabricNormal,
                        smoothness: 0.10f, metallic: 0f, bumpScale: 0.64f, tiling: new Vector2(2.0f, 2.6f));
                    break;

                case YangguSurfaceKind.ShopBannerSaffron:
                    ConfigurePbr(mat, new Color(0.84f, 0.63f, 0.28f), _procFabricAlbedo, _procFabricNormal,
                        smoothness: 0.11f, metallic: 0f, bumpScale: 0.64f, tiling: new Vector2(2.0f, 2.6f));
                    break;

                case YangguSurfaceKind.ShopBannerCrimson:
                    ConfigurePbr(mat, new Color(0.73f, 0.20f, 0.13f), _procFabricAlbedo, _procFabricNormal,
                        smoothness: 0.11f, metallic: 0f, bumpScale: 0.64f, tiling: new Vector2(2.0f, 2.6f));
                    break;

                case YangguSurfaceKind.ShopBannerHemp:
                    ConfigurePbr(mat, new Color(0.82f, 0.75f, 0.61f), _procFabricAlbedo, _procFabricNormal,
                        smoothness: 0.09f, metallic: 0f, bumpScale: 0.68f, tiling: new Vector2(2.2f, 2.6f));
                    break;

                case YangguSurfaceKind.WovenBambooSteamer:
                    ConfigurePbr(mat, new Color(0.76f, 0.56f, 0.31f), _procBambooAlbedo, _procBambooNormal,
                        smoothness: 0.18f, metallic: 0f, bumpScale: 0.98f, tiling: new Vector2(2.8f, 2.8f));
                    break;

                case YangguSurfaceKind.SteamedCakeDough:
                    ConfigurePbr(mat, new Color(0.92f, 0.76f, 0.52f), _procPlasterAlbedo, _procEarthNormal,
                        smoothness: 0.10f, metallic: 0f, bumpScale: 0.32f, tiling: new Vector2(1.5f, 1.5f));
                    break;

                case YangguSurfaceKind.WarmRedLantern:
                    ConfigurePbr(mat, new Color(0.94f, 0.27f, 0.14f), _procPaperAlbedo, _procFabricNormal,
                        smoothness: 0.24f, metallic: 0f, bumpScale: 0.25f, tiling: new Vector2(1.5f, 1.5f),
                        emission: new Color(1.75f, 0.62f, 0.20f));
                    break;

                case YangguSurfaceKind.TranslucentWindowPaper:
                    ConfigurePbr(mat, new Color(0.94f, 0.91f, 0.83f), _procPaperAlbedo, _procFabricNormal,
                        smoothness: 0.15f, metallic: 0f, bumpScale: 0.18f, tiling: new Vector2(2.0f, 2.0f),
                        emission: new Color(0.22f, 0.21f, 0.17f));
                    break;

                case YangguSurfaceKind.KitchenHearthBrick:
                    ConfigurePbr(mat, new Color(0.29f, 0.26f, 0.25f), _procBrickAlbedo, _procBrickNormal,
                        smoothness: 0.15f, metallic: 0.02f, bumpScale: 1.08f, tiling: new Vector2(2.4f, 1.6f));
                    break;

                case YangguSurfaceKind.HearthEmberGlow:
                    ConfigurePbr(mat, new Color(0.95f, 0.42f, 0.12f), _procEarthAlbedo, _procEarthNormal,
                        smoothness: 0.20f, metallic: 0f, bumpScale: 0.40f, tiling: Vector2.one,
                        emission: new Color(2.15f, 0.82f, 0.22f));
                    break;

                case YangguSurfaceKind.CastIronWok:
                    ConfigurePbr(mat, new Color(0.16f, 0.17f, 0.19f), stoneTex, _procPlasterNormal,
                        smoothness: 0.42f, metallic: 0.68f, bumpScale: 0.30f, tiling: new Vector2(1.5f, 1.5f));
                    break;

                case YangguSurfaceKind.CoarseCeramicBowl:
                    ConfigurePbr(mat, new Color(0.84f, 0.79f, 0.70f), _procPlasterAlbedo, _procPlasterNormal,
                        smoothness: 0.54f, metallic: 0.02f, bumpScale: 0.22f, tiling: Vector2.one);
                    break;

                case YangguSurfaceKind.TarnishedSilver:
                    ConfigurePbr(mat, new Color(0.86f, 0.89f, 0.91f), stoneTex, _procPlasterNormal,
                        smoothness: 0.64f, metallic: 0.78f, bumpScale: 0.20f, tiling: Vector2.one);
                    break;

                case YangguSurfaceKind.DistantCitySilhouetteNear:
                    ConfigurePbr(mat, new Color(0.36f, 0.40f, 0.45f), _procTileAlbedo, _procTileNormal,
                        smoothness: 0.08f, metallic: 0f, bumpScale: 0.45f, tiling: new Vector2(3.0f, 2.0f));
                    break;

                default: // DistantCitySilhouetteFar
                    ConfigurePbr(mat, new Color(0.56f, 0.58f, 0.60f), null, null,
                        smoothness: 0.04f, metallic: 0f, bumpScale: 0f, tiling: Vector2.one);
                    break;
            }

            return mat;
        }

        public Material CreateTintedPbrVariant(string name, Color tint, YangguSurfaceKind templateKind, float? smoothnessOverride = null)
        {
            Material baseMat = Get(templateKind);
            var variant = new Material(baseMat)
            {
                name = name,
                enableInstancing = true
            };
            variant.color = tint;
            if (variant.HasProperty("_BaseColor")) variant.SetColor("_BaseColor", tint);
            if (variant.HasProperty("_Color")) variant.SetColor("_Color", tint);
            if (smoothnessOverride.HasValue)
            {
                if (variant.HasProperty("_Smoothness")) variant.SetFloat("_Smoothness", smoothnessOverride.Value);
                if (variant.HasProperty("_Glossiness")) variant.SetFloat("_Glossiness", smoothnessOverride.Value);
            }
            _upgradedVariants.Add(variant);
            return variant;
        }

        public void UpgradeStreetPavingMaterials(MeshRenderer pavingRenderer)
        {
            if (pavingRenderer == null) return;
            Texture2D stoneTex = _external.GneissAlbedo != null ? _external.GneissAlbedo : _procStoneAlbedo;
            Texture2D stoneNrm = _external.GneissNormal != null ? _external.GneissNormal : _procStoneNormal;
            Texture2D siltTex = _external.SiltAlbedo != null ? _external.SiltAlbedo : _procEarthAlbedo;

            Color[] slabTints =
            {
                new Color(0.88f, 0.90f, 0.92f),
                new Color(0.80f, 0.84f, 0.88f),
                new Color(0.90f, 0.87f, 0.81f),
                new Color(0.75f, 0.77f, 0.78f),
                new Color(0.67f, 0.70f, 0.71f),
                new Color(0.53f, 0.50f, 0.46f) // Slot 5: natural low-saturation compacted silt roadbed
            };
            float[] slabSmoothness = { 0.27f, 0.31f, 0.22f, 0.25f, 0.20f, 0.09f };

            var shared = pavingRenderer.sharedMaterials;
            int count = Mathf.Min(shared.Length, slabTints.Length);
            for (int i = 0; i < count; i++)
            {
                bool isSilt = i == 5;
                var mat = new Material(_litShader)
                {
                    name = (isSilt ? "Yanggu_SiltBed_" : "Yanggu_Bluestone_") + i,
                    enableInstancing = true
                };
                ConfigurePbr(
                    mat,
                    slabTints[i],
                    isSilt ? siltTex : stoneTex,
                    isSilt ? _procEarthNormal : stoneNrm,
                    smoothness: slabSmoothness[i],
                    metallic: isSilt ? 0f : 0.02f,
                    bumpScale: isSilt ? 0.88f : 0.92f,
                    tiling: isSilt ? new Vector2(1.8f, 1.8f) : Vector2.one);
                _upgradedVariants.Add(mat);
                shared[i] = mat;
            }
            pavingRenderer.sharedMaterials = shared;
        }

        // Upgrades primitive architecture blocks, citizen/prop primitives, and imported FBX sub-materials
        // (Street.fbx, Carry.fbx, Bowl0-2.fbx, Silver.fbx) in Yanggu Town & Wu House to normal-mapped URP PBR materials
        // while preserving TextMesh font materials and textured FBX character skins (WuDa).
        public int UpgradeYangguTownHierarchy(Transform townRoot)
        {
            if (townRoot == null) return 0;
            int upgraded = 0;
            var fbxCache = new Dictionary<Material, Material>();
            var citizenColorCache = new Dictionary<Color32, Material>();

            foreach (var r in townRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.GetComponent<TextMesh>() != null) continue;
                if (r is SkinnedMeshRenderer) continue;
                if (IsInsideFbxCharacterRig(r.transform, townRoot)) continue;
                if (IsTexturedFbxCharacterRenderer(r)) continue;
                if (r.name == "紫石街 · 旧石错缝") continue;

                // Upgrade procedural Citizen / Pan Jinlian / Bailiff / Magistrate primitive parts to fresh URP Lit materials
                // so they receive proper Trilight ambient in eaves shadow instead of legacy primitive Lit.mat blackouts.
                if (TryResolveCitizenPartMaterial(r.gameObject.name, r, citizenColorCache, out Material citizenMat))
                {
                    r.sharedMaterial = citizenMat;
                    upgraded++;
                    continue;
                }

                // Map well-known named architectural/prop primitives directly to dedicated PBR surfaces.
                if (TryResolveNamedObjectMaterial(r.gameObject.name, r, out Material namedMat))
                {
                    r.sharedMaterial = namedMat;
                    upgraded++;
                    continue;
                }

                // Upgrade multi-slot FBX renderers (Street.fbx, Carry.fbx, Bowl0-2.fbx, Silver.fbx).
                var slots = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    Material src = slots[i];
                    if (src == null) continue;
                    // Already one of our Yanggu PBR materials
                    if (src.name.StartsWith("Yanggu_", StringComparison.Ordinal)) continue;

                    if (!fbxCache.TryGetValue(src, out Material pbrMat))
                    {
                        pbrMat = ClassifyAndUpgradeFbxMaterial(r.gameObject.name, src);
                        fbxCache[src] = pbrMat;
                    }
                    slots[i] = pbrMat;
                    changed = true;
                    upgraded++;
                }
                if (changed)
                    r.sharedMaterials = slots;
            }

            return upgraded;
        }

        private bool TryResolveNamedObjectMaterial(string objName, Renderer r, out Material mat)
        {
            mat = null;
            switch (objName)
            {
                case "夯土墙":
                    Color c = r.sharedMaterial != null ? r.sharedMaterial.color : Color.white;
                    mat = (c.r > 0.70f)
                        ? Get(YangguSurfaceKind.WhiteLimePlaster)
                        : Get(YangguSurfaceKind.CityGrayBrick);
                    return true;
                case "灶墙":
                    mat = Get(YangguSurfaceKind.WhiteLimePlaster);
                    return true;
                case "堂屋侧墙":
                    mat = Get(YangguSurfaceKind.CityGrayBrick);
                    return true;
                case "石脚":
                    mat = Get(YangguSurfaceKind.MossyDampDado);
                    return true;
                case "瓦坡":
                    mat = Get(YangguSurfaceKind.BlueBlackRoofTile);
                    return true;
                case "脊瓦":
                    mat = Get(YangguSurfaceKind.BluestoneCurb);
                    return true;
                case "堂屋地面":
                    mat = CreateTintedPbrVariant("Yanggu_IndoorHallFloor", new Color(0.39f, 0.27f, 0.18f), YangguSurfaceKind.AgedElmTimber, 0.21f);
                    if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", new Vector2(5.0f, 6.5f));
                    if (mat.HasProperty("_BumpMap")) mat.SetTextureScale("_BumpMap", new Vector2(5.0f, 6.5f));
                    return true;
                case "门柱":
                case "木门":
                case "堂屋门槛":
                case "桌身":
                case "兵架":
                case "扁担":
                    mat = Get(YangguSurfaceKind.AgedElmTimber);
                    return true;
                case "矮凳":
                case "堂屋窗棂":
                case "窗棂":
                    mat = Get(YangguSurfaceKind.LatticeWindowWood);
                    return true;
                case "公案":
                    mat = Get(YangguSurfaceKind.VermilionLacquer);
                    return true;
                case "窗纸":
                    mat = Get(YangguSurfaceKind.TranslucentWindowPaper);
                    return true;
                case "后灶":
                    mat = Get(YangguSurfaceKind.KitchenHearthBrick);
                    return true;
                case "菜盘":
                case "碗":
                    mat = Get(YangguSurfaceKind.CoarseCeramicBowl);
                    return true;
                case "筐":
                    mat = Get(YangguSurfaceKind.WovenBambooSteamer);
                    return true;
                case "筷":
                    Color chopTint = r.sharedMaterial != null ? r.sharedMaterial.color : Color.black;
                    mat = chopTint.r > 0.6f
                        ? Get(YangguSurfaceKind.WovenBambooSteamer)
                        : Get(YangguSurfaceKind.AgedElmTimber);
                    return true;
                case "赏银":
                    mat = Get(YangguSurfaceKind.TarnishedSilver);
                    return true;
                default:
                    return false;
            }
        }

        private Material ClassifyAndUpgradeFbxMaterial(string rendererName, Material src)
        {
            Color tint = Color.white;
            if (src.HasProperty("_BaseColor")) tint = src.GetColor("_BaseColor");
            else if (src.HasProperty("_Color")) tint = src.GetColor("_Color");

            Texture existingTex = null;
            Vector2 texScale = Vector2.one;
            Vector2 texOffset = Vector2.zero;
            if (src.HasProperty("_BaseMap") && src.GetTexture("_BaseMap") != null)
            {
                existingTex = src.GetTexture("_BaseMap");
                texScale = src.GetTextureScale("_BaseMap");
                texOffset = src.GetTextureOffset("_BaseMap");
            }
            else if (src.HasProperty("_MainTex") && src.GetTexture("_MainTex") != null)
            {
                existingTex = src.GetTexture("_MainTex");
                texScale = src.GetTextureScale("_MainTex");
                texOffset = src.GetTextureOffset("_MainTex");
            }

            string matKey = src.name;
            if (rendererName.StartsWith("Silver", StringComparison.OrdinalIgnoreCase) ||
                matKey.StartsWith("849CA9", StringComparison.OrdinalIgnoreCase) ||
                matKey.StartsWith("E2ECEE", StringComparison.OrdinalIgnoreCase))
            {
                return CreatePreservedFbxMaterial("Yanggu_Silver_" + matKey, tint, existingTex, texScale, texOffset,
                    smoothness: 0.62f, metallic: 0.76f);
            }

            if (rendererName.StartsWith("Bowl", StringComparison.OrdinalIgnoreCase) ||
                matKey.StartsWith("AF9673", StringComparison.OrdinalIgnoreCase))
            {
                return CreatePreservedFbxMaterial("Yanggu_Bowl_" + matKey, tint, existingTex, texScale, texOffset,
                    smoothness: 0.48f, metallic: 0.02f);
            }

            if (rendererName.StartsWith("Carry", StringComparison.OrdinalIgnoreCase))
            {
                float carrySmooth = matKey.StartsWith("F7C880", StringComparison.OrdinalIgnoreCase) ? 0.10f : 0.19f;
                return CreatePreservedFbxMaterial("Yanggu_Carry_" + matKey, tint, existingTex, texScale, texOffset,
                    smoothness: carrySmooth, metallic: 0f);
            }

            // Preserve 100% of Street.fbx's original per-slot _Color -> _BaseColor and _MainTex -> _BaseMap
            // (red lanterns, autumn scarlet/amber trees, teal shop awnings, crimson plaques, plaster walls & dark tiles)
            // without overwriting UV-less submeshes with procedural brick/wood textures or degenerate tangent normal maps.
            Color emission = default;
            float smoothness = 0.16f;
            float metallic = 0f;

            if (matKey.StartsWith("D44322", StringComparison.OrdinalIgnoreCase))
            {
                // Overhead & eave crimson silk lanterns: add subtle warm red lantern glow
                smoothness = 0.24f;
                emission = new Color(0.28f, 0.05f, 0.015f);
            }
            else if (matKey.StartsWith("FFF1C4", StringComparison.OrdinalIgnoreCase) ||
                     matKey.StartsWith("FFE5AC", StringComparison.OrdinalIgnoreCase))
            {
                // Glowing lantern core / lit window paper in Street.fbx
                smoothness = 0.22f;
                emission = new Color(0.42f, 0.28f, 0.10f);
            }
            else if (matKey.StartsWith("F7C36C", StringComparison.OrdinalIgnoreCase) ||
                     matKey.StartsWith("F2C577", StringComparison.OrdinalIgnoreCase))
            {
                // Warm gold lantern hoops & sign lettering trim
                smoothness = 0.34f;
                metallic = 0.08f;
                emission = new Color(0.14f, 0.09f, 0.02f);
            }
            else if (matKey.StartsWith("242934", StringComparison.OrdinalIgnoreCase) ||
                     matKey.StartsWith("34424B", StringComparison.OrdinalIgnoreCase) ||
                     matKey.StartsWith("52616B", StringComparison.OrdinalIgnoreCase))
            {
                // Blue-black Song barrel roof tiles
                smoothness = 0.29f;
                metallic = 0.04f;
            }
            else if (matKey.StartsWith("BE6229", StringComparison.OrdinalIgnoreCase) ||
                     matKey.StartsWith("CD8526", StringComparison.OrdinalIgnoreCase) ||
                     matKey.StartsWith("E6A432", StringComparison.OrdinalIgnoreCase) ||
                     matKey.StartsWith("B4522D", StringComparison.OrdinalIgnoreCase) ||
                     matKey.StartsWith("9E4822", StringComparison.OrdinalIgnoreCase))
            {
                // Northern-Song autumn red & ochre-amber street tree canopies
                smoothness = 0.12f;
            }

            return CreatePreservedFbxMaterial("Yanggu_StreetFbx_" + matKey, tint, existingTex, texScale, texOffset,
                smoothness, metallic, emission);
        }

        private Material CreatePreservedFbxMaterial(string matName, Color baseColor, Texture existingTex,
            Vector2 texScale, Vector2 texOffset, float smoothness, float metallic, Color emission = default)
        {
            var mat = new Material(_litShader)
            {
                name = matName,
                enableInstancing = true
            };

            mat.color = baseColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);

            if (existingTex != null)
            {
                mat.mainTexture = existingTex;
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", existingTex);
                    mat.SetTextureScale("_BaseMap", texScale);
                    mat.SetTextureOffset("_BaseMap", texOffset);
                }
                if (mat.HasProperty("_MainTex"))
                {
                    mat.SetTexture("_MainTex", existingTex);
                    mat.SetTextureScale("_MainTex", texScale);
                    mat.SetTextureOffset("_MainTex", texOffset);
                }
            }

            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

            if (emission.maxColorComponent > 0.001f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }

            _upgradedVariants.Add(mat);
            return mat;
        }

        private static bool IsInsideFbxCharacterRig(Transform t, Transform stopAt)
        {
            Transform cur = t;
            while (cur != null && cur != stopAt)
            {
                if (cur.name == "炊饼担") return false;
                if (cur.GetComponent<BakerPose>() != null || cur.GetComponent<WuSongStride>() != null)
                    return true;
                if (cur.name.StartsWith("WuDa", StringComparison.Ordinal) ||
                    cur.name.StartsWith("WuSong", StringComparison.Ordinal))
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        private static bool IsTexturedFbxCharacterRenderer(Renderer r)
        {
            var mat = r.sharedMaterial;
            if (mat != null && mat.mainTexture != null)
            {
                string texName = mat.mainTexture.name;
                if (texName.IndexOf("BaseColor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    mat.name.StartsWith("wu_", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private bool TryResolveCitizenPartMaterial(string partName, Renderer r,
            Dictionary<Color32, Material> cache, out Material mat)
        {
            mat = null;
            switch (partName)
            {
                case "斗笠":
                case "笠顶":
                    mat = Get(YangguSurfaceKind.WovenBambooSteamer);
                    return true;
                case "袍":
                case "襟":
                case "袖":
                case "领":
                case "裤":
                case "鞋":
                case "束带":
                case "巾":
                case "面":
                case "鼻":
                case "手":
                case "发":
                case "髻":
                case "眼":
                case "眉":
                case "嘴":
                    Color srcColor = r.sharedMaterial != null ? r.sharedMaterial.color : new Color(0.35f, 0.35f, 0.35f);
                    // Lift overly dark ink cloth slightly so Song citizen robes retain visible fabric folds in eaves shadow.
                    if (srcColor.maxColorComponent < 0.18f && (partName == "袍" || partName == "襟" || partName == "袖" || partName == "裤"))
                        srcColor = new Color(0.20f, 0.23f, 0.27f);
                    Color32 key = srcColor;
                    if (!cache.TryGetValue(key, out mat))
                    {
                        bool isSkin = partName == "面" || partName == "鼻" || partName == "手";
                        mat = CreateTintedPbrVariant("Yanggu_Citizen_" + partName, srcColor,
                            isSkin ? YangguSurfaceKind.WhiteLimePlaster : YangguSurfaceKind.ShopBannerHemp,
                            isSkin ? 0.16f : 0.11f);
                        cache[key] = mat;
                    }
                    return true;
                default:
                    return false;
            }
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

        private void BuildProceduralMaps()
        {
            const int size = 128;

            // High-key normalized procedural detail maps (range ~0.76..1.06) so tint colors stay rich and accurate.
            _procBrickAlbedo = MakeTexture("Yanggu_BrickAlbedo", size, false, (u, v) =>
            {
                float row = Mathf.Floor(v * 10f);
                float bu = Frac(u * 5f + (row % 2f) * 0.5f);
                float bv = Frac(v * 10f);
                float mortar = (bu < 0.065f || bv < 0.10f) ? 0.76f : 1.0f;
                float wear = Mathf.Lerp(0.84f, 1.06f, Fbm(u * 8f, v * 8f, 3));
                float s = mortar * wear;
                return new Color(s * 0.98f, s * 0.99f, s, 1f);
            });
            _procBrickNormal = MakeNormalFromHeight("Yanggu_BrickNormal", size, 2.5f, (u, v) =>
            {
                float row = Mathf.Floor(v * 10f);
                float bu = Frac(u * 5f + (row % 2f) * 0.5f);
                float bv = Frac(v * 10f);
                float mortar = (bu < 0.065f || bv < 0.10f) ? 0.18f : 0.88f;
                return mortar + Fbm(u * 14f, v * 14f, 3) * 0.28f;
            });

            _procPlasterAlbedo = MakeTexture("Yanggu_LimePlasterAlbedo", size, false, (u, v) =>
            {
                float trowel = Fbm(u * 7f, v * 6f, 4);
                float fine = Fbm(u * 22f, v * 20f, 2);
                float s = Mathf.Lerp(0.88f, 1.05f, trowel * 0.7f + fine * 0.3f);
                return new Color(s, s * 0.99f, s * 0.96f, 1f);
            });
            _procPlasterNormal = MakeNormalFromHeight("Yanggu_LimePlasterNormal", size, 1.35f,
                (u, v) => Fbm(u * 9f, v * 8f, 3) * 0.7f + Fbm(u * 24f, v * 24f, 2) * 0.3f);

            _procDadoAlbedo = MakeTexture("Yanggu_MossyDadoAlbedo", size, false, (u, v) =>
            {
                float damp = Mathf.SmoothStep(1.0f, 0.25f, v);
                float mossNoise = Fbm(u * 11f, v * 9f, 4);
                bool mossy = (mossNoise + damp * 0.42f) > 0.72f;
                float stone = Mathf.Lerp(0.80f, 1.04f, mossNoise);
                return mossy
                    ? new Color(stone * 0.76f, stone * 0.98f, stone * 0.74f, 1f)
                    : new Color(stone * 0.95f, stone * 0.96f, stone * 0.94f, 1f);
            });
            _procDadoNormal = MakeNormalFromHeight("Yanggu_MossyDadoNormal", size, 2.4f,
                (u, v) => Fbm(u * 12f, v * 12f, 4));

            _procTimberAlbedo = MakeTexture("Yanggu_ElmTimberAlbedo", size, false, (u, v) =>
            {
                float grain = 0.94f + 0.06f * Mathf.Sin((u * 34f + Fbm(u * 5f, v * 4f, 2) * 1.8f) * Mathf.PI);
                float ring = Mathf.Lerp(0.92f, 1.04f, Fbm(u * 10f, v * 20f, 3));
                float c = grain * ring;
                return new Color(c, c * 0.97f, c * 0.93f, 1f);
            });
            _procTimberNormal = MakeNormalFromHeight("Yanggu_ElmTimberNormal", size, 1.15f,
                (u, v) => 0.5f + 0.25f * Mathf.Sin((u * 34f + Fbm(u * 5f, v * 4f, 2) * 1.8f) * Mathf.PI));

            _procTileAlbedo = MakeTexture("Yanggu_BarrelTileAlbedo", size, false, (u, v) =>
            {
                float barrel = 0.76f + 0.24f * Mathf.Sin(u * Mathf.PI * 18f);
                float course = 0.88f + 0.12f * Frac(v * 11f);
                float patina = Mathf.Lerp(0.88f, 1.06f, Fbm(u * 10f, v * 10f, 3));
                float c = barrel * course * patina;
                return new Color(c * 0.95f, c * 0.98f, c, 1f);
            });
            _procTileNormal = MakeNormalFromHeight("Yanggu_BarrelTileNormal", size, 2.9f,
                (u, v) => 0.5f + 0.42f * Mathf.Sin(u * Mathf.PI * 18f) + 0.10f * Frac(v * 11f));

            _procFabricAlbedo = MakeTexture("Yanggu_WovenClothAlbedo", size, false, (u, v) =>
            {
                float warp = 0.93f + 0.07f * Mathf.Sin(u * Mathf.PI * 44f);
                float weft = 0.93f + 0.07f * Mathf.Sin(v * Mathf.PI * 44f);
                float fold = Mathf.Lerp(0.88f, 1.05f, Fbm(u * 5f, v * 7f, 3));
                float c = warp * weft * fold;
                return new Color(c, c * 0.99f, c * 0.97f, 1f);
            });
            _procFabricNormal = MakeNormalFromHeight("Yanggu_WovenClothNormal", size, 1.25f,
                (u, v) => 0.35f * Mathf.Sin(u * Mathf.PI * 44f) + 0.35f * Mathf.Sin(v * Mathf.PI * 44f) + Fbm(u * 6f, v * 8f, 2) * 0.5f);

            _procBambooAlbedo = MakeTexture("Yanggu_BambooWeaveAlbedo", size, false, (u, v) =>
            {
                float cellU = Mathf.Floor(u * 12f);
                float cellV = Mathf.Floor(v * 12f);
                bool over = ((int)(cellU + cellV) & 1) == 0;
                float strip = over
                    ? 0.84f + 0.18f * Mathf.Sin(Frac(v * 12f) * Mathf.PI)
                    : 0.80f + 0.18f * Mathf.Sin(Frac(u * 12f) * Mathf.PI);
                float c = strip * Mathf.Lerp(0.90f, 1.05f, Fbm(u * 9f, v * 9f, 2));
                return new Color(c, c * 0.96f, c * 0.88f, 1f);
            });
            _procBambooNormal = MakeNormalFromHeight("Yanggu_BambooWeaveNormal", size, 2.3f, (u, v) =>
            {
                float cellU = Mathf.Floor(u * 12f);
                float cellV = Mathf.Floor(v * 12f);
                bool over = ((int)(cellU + cellV) & 1) == 0;
                return over ? Mathf.Sin(Frac(v * 12f) * Mathf.PI) : 0.72f * Mathf.Sin(Frac(u * 12f) * Mathf.PI);
            });

            _procStoneAlbedo = MakeTexture("Yanggu_BluestoneAlbedo", size, false, (u, v) =>
            {
                float n = Fbm(u * 8f, v * 8f, 4) * 0.7f + Fbm(u * 22f, v * 20f, 2) * 0.3f;
                float s = Mathf.Lerp(0.80f, 1.04f, n);
                return new Color(s * 0.97f, s * 0.99f, s, 1f);
            });
            _procStoneNormal = MakeNormalFromHeight("Yanggu_BluestoneNormal", size, 2.1f,
                (u, v) => Fbm(u * 10f, v * 10f, 4));

            _procEarthAlbedo = MakeTexture("Yanggu_SiltAlbedo", size, false, (u, v) =>
            {
                float grain = Fbm(u * 15f, v * 15f, 4);
                float s = Mathf.Lerp(0.82f, 1.04f, grain);
                return new Color(s, s * 0.96f, s * 0.90f, 1f);
            });
            _procEarthNormal = MakeNormalFromHeight("Yanggu_SiltNormal", size, 1.8f,
                (u, v) => Fbm(u * 16f, v * 16f, 3));

            _procPaperAlbedo = MakeTexture("Yanggu_PaperFiberAlbedo", size, false, (u, v) =>
            {
                float fiber = Fbm(u * 18f, v * 12f, 3);
                float rib = 0.95f + 0.05f * Mathf.Sin(v * Mathf.PI * 28f);
                float s = Mathf.Lerp(0.91f, 1.03f, fiber) * rib;
                return new Color(s, s * 0.99f, s * 0.96f, 1f);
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
                if (pair.Value != null) DestroySafe(pair.Value);
            _materials.Clear();

            for (int i = 0; i < _upgradedVariants.Count; i++)
                if (_upgradedVariants[i] != null) DestroySafe(_upgradedVariants[i]);
            _upgradedVariants.Clear();

            for (int i = 0; i < _generatedTextures.Count; i++)
                if (_generatedTextures[i] != null) DestroySafe(_generatedTextures[i]);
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

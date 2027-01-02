using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Xingzhe.ZishiCase
{
    public enum CaseSurfaceKind
    {
        WetBluestoneA,
        WetBluestoneB,
        WetBluestoneC,
        WetMortarRoadbed,
        KaifengOfficialBrick,
        DampLimePlaster,
        DampClayWall,
        MossyStonePlinth,
        RainWetBarrelTile,
        AgedElmTimber,
        SealedDoorPlank,
        VermilionPillarLacquer,
        IndigoTeaCloth,
        DampHempCloth,
        WovenBamboo,
        DossierPaper,
        MourningWhitePaper,
        VermilionSeal,
        CoarseStonewareBowl,
        PurpleClayTeapot,
        ColdSootHearth,
        ColdWoodAsh,
        ColdCastIron,
        WarmWindowGlow,
        CharacterCloth,
        CharacterSkin
    }

    public sealed class CaseWorldUrpEnhancer : IDisposable
    {
        public static readonly string[] UrpShaderFallbackOrder =
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Simple Lit",
            "Standard"
        };

        public static readonly string[] TransparentUnlitFallbackOrder =
        {
            "Universal Render Pipeline/Unlit",
            "Sprites/Default",
            "Unlit/Transparent"
        };

        private sealed class SharedTexturePack
        {
            public Texture2D GneissAlbedo;
            public Texture2D GneissNormal;
            public Texture2D SiltAlbedo;
            public Texture2D SiltNormal;
            public Texture2D BrickAlbedo, BrickNormal;
            public Texture2D PlasterAlbedo, PlasterNormal;
            public Texture2D DadoAlbedo, DadoNormal;
            public Texture2D TileAlbedo, TileNormal;
            public Texture2D TimberAlbedo, TimberNormal;
            public Texture2D ClothAlbedo, ClothNormal;
            public Texture2D BambooAlbedo, BambooNormal;
            public Texture2D AshAlbedo, AshNormal;
            public Texture2D FootShadowTex;
            public Texture2D GroundAnchorTex;
        }

        private static SharedTexturePack s_sharedTextures;

        private readonly Transform _root;
        private readonly Transform _tokyo;
        private readonly Transform _yanggu;
        private readonly Camera _camera;
        private readonly Light _mainLight;
        private readonly Transform _wuDoorLeaf;
        private readonly Transform _hero;
        private readonly Shader _litShader;
        private readonly bool _usingUrp;

        private readonly Dictionary<CaseSurfaceKind, Material> _materials = new Dictionary<CaseSurfaceKind, Material>();
        private readonly List<Material> _customVariants = new List<Material>();
        private Material _contactShadowMat;
        private Material _groundAnchorMat;

        private Volume _volume;
        private VolumeProfile _volumeProfile;
        private Tonemapping _tonemapping;
        private ColorAdjustments _colorAdjustments;
        private WhiteBalance _whiteBalance;
        private SplitToning _splitToning;
        private Bloom _bloom;
        private Vignette _vignette;

        public Shader ActiveLitShader => _litShader;
        public bool UsingUrp => _usingUrp;
        public Volume PostVolume => _volume;
        public VolumeProfile PostVolumeProfile => _volumeProfile;
        public int ContactShadowCount { get; private set; }
        public int GroundAnchorCount { get; private set; }
        public int UpgradedRendererCount { get; private set; }
        public CaseTravel CurrentTravelMood { get; private set; }

        internal static CaseWorldUrpEnhancer Attach(CaseWorld owner, Transform root, Transform tokyo, Transform yanggu,
            Camera camera, Light mainLight, Transform wuDoorLeaf, Transform hero)
        {
            return new CaseWorldUrpEnhancer(root, tokyo, yanggu, camera, mainLight, wuDoorLeaf, hero);
        }

        public CaseWorldUrpEnhancer(Transform root, Transform tokyo, Transform yanggu,
            Camera camera, Light mainLight, Transform wuDoorLeaf, Transform hero,
            bool? forceUrp = null, Func<string, Shader> shaderFinder = null)
        {
            _root = root;
            _tokyo = tokyo;
            _yanggu = yanggu;
            _camera = camera;
            _mainLight = mainLight;
            _wuDoorLeaf = wuDoorLeaf;
            _hero = hero;

            EnsureUrpPipelineActive();
            _usingUrp = forceUrp ?? (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset);
            _litShader = ResolveLitShader(_usingUrp, shaderFinder);

            EnsureSharedTextures();
            BuildContactAndAnchorMaterials(shaderFinder);
            SetupCameraAndVolume();

            UpgradeExistingHierarchy();
            EnhanceTokyoKaifengCompound();
            EnhanceYangguZishiInvestigation();
            AttachCharacterContactShadows();
            BuildGroundInvestigationAnchors();

            ApplyTravelMood(CaseTravel.TokyoDesk);
        }

        public static Shader ResolveLitShader(bool preferUrp, Func<string, Shader> shaderFinder = null)
        {
            var finder = shaderFinder ?? Shader.Find;
            if (preferUrp)
            {
                for (int i = 0; i < UrpShaderFallbackOrder.Length; i++)
                {
                    var s = finder(UrpShaderFallbackOrder[i]);
                    if (IsValidShader(s)) return s;
                }
            }
            else
            {
                var std = finder("Standard");
                if (IsValidShader(std)) return std;
                var urp = finder("Universal Render Pipeline/Lit");
                if (IsValidShader(urp)) return urp;
            }
            var unlit = finder("Unlit/Color");
            return IsValidShader(unlit) ? unlit : Shader.Find("Sprites/Default");
        }

        public static Shader ResolveTransparentShader(bool preferUrp, Func<string, Shader> shaderFinder = null)
        {
            var finder = shaderFinder ?? Shader.Find;
            if (preferUrp)
            {
                for (int i = 0; i < TransparentUnlitFallbackOrder.Length; i++)
                {
                    var s = finder(TransparentUnlitFallbackOrder[i]);
                    if (IsValidShader(s)) return s;
                }
            }
            return finder("Unlit/Transparent") ?? finder("Sprites/Default");
        }

        public static bool IsValidShader(Shader shader) =>
            shader != null &&
            shader.isSupported &&
            !string.Equals(shader.name, "Hidden/InternalErrorShader", StringComparison.Ordinal);

        public Material GetMaterial(CaseSurfaceKind kind)
        {
            if (_materials.TryGetValue(kind, out var existing) && existing != null)
                return existing;

            Material created = CreateSurfaceMaterial(kind);
            _materials[kind] = created;
            return created;
        }

        public void ApplyTravelMood(CaseTravel travel)
        {
            CurrentTravelMood = travel;
            bool isYanggu = travel == CaseTravel.Yanggu;

            if (!isYanggu)
            {
                // Tokyo Kaifeng Prefectural Courier Compound: Crisp cool morning mist & solemn blue-brick courtyard light
                if (_mainLight != null)
                {
                    _mainLight.color = new Color(0.78f, 0.86f, 0.94f);
                    _mainLight.intensity = 1.08f;
                    _mainLight.shadowStrength = 0.72f;
                    _mainLight.transform.rotation = Quaternion.Euler(44f, -34f, 0f);
                }

                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.48f, 0.57f, 0.66f);
                RenderSettings.ambientEquatorColor = new Color(0.34f, 0.39f, 0.44f);
                RenderSettings.ambientGroundColor = new Color(0.21f, 0.23f, 0.26f);
                RenderSettings.fog = false;

                if (_camera != null)
                    _camera.backgroundColor = new Color(0.16f, 0.20f, 0.24f);

                ApplyVolumeOverrides(
                    postExposure: 0.16f,
                    contrast: 11f,
                    saturation: -4f,
                    temperature: -11f,
                    shadowTint: new Color(0.24f, 0.33f, 0.44f),
                    highlightTint: new Color(0.92f, 0.88f, 0.80f),
                    splitBalance: -6f,
                    bloomIntensity: 0.22f,
                    vignetteIntensity: 0.17f);
            }
            else
            {
                // Yanggu Zishi Street Investigation: Post-rain cold cyan wet-bluestone sheen + warm local evidence lights
                if (_mainLight != null)
                {
                    _mainLight.color = new Color(0.69f, 0.80f, 0.91f);
                    _mainLight.intensity = 1.05f;
                    _mainLight.shadowStrength = 0.76f;
                    _mainLight.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
                }

                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.40f, 0.49f, 0.58f);
                RenderSettings.ambientEquatorColor = new Color(0.28f, 0.33f, 0.38f);
                RenderSettings.ambientGroundColor = new Color(0.17f, 0.19f, 0.23f);
                RenderSettings.fog = false;

                if (_camera != null)
                    _camera.backgroundColor = new Color(0.13f, 0.16f, 0.19f);

                ApplyVolumeOverrides(
                    postExposure: 0.20f,
                    contrast: 14f,
                    saturation: -6f,
                    temperature: -16f,
                    shadowTint: new Color(0.20f, 0.30f, 0.41f),
                    highlightTint: new Color(0.96f, 0.82f, 0.60f),
                    splitBalance: -8f,
                    bloomIntensity: 0.28f,
                    vignetteIntensity: 0.20f);
            }
        }

        private void EnsureUrpPipelineActive()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
            {
                var urpAsset = Resources.Load<UniversalRenderPipelineAsset>("Jingyanggang/JingyanggangURP");
                if (urpAsset != null)
                    QualitySettings.renderPipeline = urpAsset;
            }
        }

        private void SetupCameraAndVolume()
        {
            if (_camera != null)
            {
                _camera.allowHDR = true;
                var camData = _camera.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                }
            }

            if (_root == null) return;
            var volGo = new GameObject("紫石街疑案 · URP公案后处理");
            volGo.transform.SetParent(_root, false);
            _volume = volGo.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 20f;
            _volume.weight = 1f;

            _volumeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _volumeProfile.name = "ZishiCaseRuntimeVolumeProfile";
            _tonemapping = _volumeProfile.Add<Tonemapping>(true);
            _colorAdjustments = _volumeProfile.Add<ColorAdjustments>(true);
            _whiteBalance = _volumeProfile.Add<WhiteBalance>(true);
            _splitToning = _volumeProfile.Add<SplitToning>(true);
            _bloom = _volumeProfile.Add<Bloom>(true);
            _vignette = _volumeProfile.Add<Vignette>(true);
            _volume.sharedProfile = _volumeProfile;
        }

        private void ApplyVolumeOverrides(float postExposure, float contrast, float saturation, float temperature,
            Color shadowTint, Color highlightTint, float splitBalance, float bloomIntensity, float vignetteIntensity)
        {
            // Neutral tonemapping preserves crisp orthographic CaseHud gold/ivory typography while grading HDR highlights cleanly.
            if (_tonemapping != null)
                _tonemapping.mode.Override(TonemappingMode.Neutral);
            if (_colorAdjustments != null)
            {
                _colorAdjustments.postExposure.Override(postExposure);
                _colorAdjustments.contrast.Override(contrast);
                _colorAdjustments.saturation.Override(saturation);
                _colorAdjustments.colorFilter.Override(Color.white);
            }
            if (_whiteBalance != null)
            {
                _whiteBalance.temperature.Override(temperature);
                _whiteBalance.tint.Override(-1f);
            }
            if (_splitToning != null)
            {
                _splitToning.shadows.Override(shadowTint);
                _splitToning.highlights.Override(highlightTint);
                _splitToning.balance.Override(splitBalance);
            }
            if (_bloom != null)
            {
                _bloom.threshold.Override(0.92f);
                _bloom.intensity.Override(bloomIntensity);
                _bloom.scatter.Override(0.62f);
                _bloom.tint.Override(new Color(0.96f, 0.85f, 0.68f));
            }
            if (_vignette != null)
            {
                _vignette.color.Override(new Color(0.04f, 0.06f, 0.08f));
                _vignette.intensity.Override(vignetteIntensity);
                _vignette.smoothness.Override(0.42f);
            }
        }

        // ==================== 1. UPGRADE ALL EXISTING CASEWORLD & REUSED FBX RENDERERS ====================

        private void UpgradeExistingHierarchy()
        {
            if (_root == null) return;
            var fbxCache = new Dictionary<Material, Material>();
            var characterColorCache = new Dictionary<Color32, Material>();
            int slabIndex = 0;

            foreach (var r in _root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.GetComponent<TextMesh>() != null) continue;
                string n = r.gameObject.name;

                // 1. Reused Street.fbx ("阳谷街景 · Yamen/Gate/Stalls") & Bowl0.fbx ("武大缺口碗")
                if (IsUnderReusedAsset(r.transform, out bool isBowlAsset))
                {
                    var slots = r.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        Material src = slots[i];
                        if (src == null)
                        {
                            slots[i] = GetMaterial(isBowlAsset ? CaseSurfaceKind.CoarseStonewareBowl : CaseSurfaceKind.DampLimePlaster);
                            continue;
                        }
                        if (!fbxCache.TryGetValue(src, out Material converted))
                        {
                            converted = ClassifyReusedFbxMaterial(src, isBowlAsset);
                            fbxCache[src] = converted;
                        }
                        slots[i] = converted;
                    }
                    r.sharedMaterials = slots;
                    UpgradedRendererCount++;
                    continue;
                }

                // 2. Character proxy parts (keep clean distinct garment colors with matte fabric/skin normal texture)
                if (IsCharacterBodyPart(n))
                {
                    if (n == "头")
                    {
                        r.sharedMaterial = GetMaterial(CaseSurfaceKind.CharacterSkin);
                    }
                    else
                    {
                        Color32 c32 = r.sharedMaterial != null ? (Color32)r.sharedMaterial.color : new Color32(120, 120, 120, 255);
                        if (!characterColorCache.TryGetValue(c32, out Material charMat))
                        {
                            charMat = CreateTintedVariant("ZishiCase_Char_" + n, c32, CaseSurfaceKind.CharacterCloth, 0.14f);
                            characterColorCache[c32] = charMat;
                        }
                        r.sharedMaterial = charMat;
                    }
                    UpgradedRendererCount++;
                    continue;
                }

                // 3. Rain-wet staggered bluestone slabs ("青石板")
                if (n == "青石板")
                {
                    int pick = (slabIndex++) % 3;
                    r.sharedMaterial = GetMaterial(
                        pick == 0 ? CaseSurfaceKind.WetBluestoneA :
                        pick == 1 ? CaseSurfaceKind.WetBluestoneB : CaseSurfaceKind.WetBluestoneC);
                    UpgradedRendererCount++;
                    continue;
                }

                // 4. Named architecture & forensic props
                r.sharedMaterial = ResolveNamedPropMaterial(n, r);
                UpgradedRendererCount++;
            }
        }

        private Material ResolveNamedPropMaterial(string objName, Renderer r)
        {
            switch (objName)
            {
                case "驿署地面":
                case "巷基":
                    return GetMaterial(CaseSurfaceKind.WetMortarRoadbed);

                case "石脚":
                case "堂屋石脚":
                case "县衙台阶":
                    return GetMaterial(CaseSurfaceKind.MossyStonePlinth);

                case "墙身":
                    bool inTokyo = _tokyo != null && r.transform.IsChildOf(_tokyo);
                    if (inTokyo) return GetMaterial(CaseSurfaceKind.KaifengOfficialBrick);
                    Color wc = r.sharedMaterial != null ? r.sharedMaterial.color : Color.white;
                    return wc.r > 0.65f ? GetMaterial(CaseSurfaceKind.DampLimePlaster) : GetMaterial(CaseSurfaceKind.DampClayWall);

                case "后灶墙":
                case "门侧矮墙":
                    return GetMaterial(CaseSurfaceKind.DampLimePlaster);

                case "堂屋边墙":
                    return GetMaterial(CaseSurfaceKind.DampClayWall);

                case "灰瓦屋坡":
                case "瓦楞":
                case "屋脊":
                    return GetMaterial(CaseSurfaceKind.RainWetBarrelTile);

                case "柱":
                    bool tokyoPillar = _tokyo != null && r.transform.IsChildOf(_tokyo);
                    return GetMaterial(tokyoPillar ? CaseSurfaceKind.VermilionPillarLacquer : CaseSurfaceKind.AgedElmTimber);

                case "木门":
                case "旧门框":
                case "门楣":
                case "堂屋地板":
                case "檐柱":
                case "回程路牌":
                case "交差案":
                case "县衙外案":
                case "鞋匠矮案":
                case "茶桌":
                case "何记案":
                case "武家方桌":
                case "武大空座":
                case "凳脚":
                case "长案立脚":
                    return GetMaterial(CaseSurfaceKind.AgedElmTimber);

                case "果篮":
                    return GetMaterial(CaseSurfaceKind.WovenBamboo);

                case "布檐":
                    Color ac = r.sharedMaterial != null ? r.sharedMaterial.color : Color.blue;
                    return GetMaterial(ac.b >= ac.r ? CaseSurfaceKind.IndigoTeaCloth : CaseSurfaceKind.DampHempCloth);

                case "文书":
                case "状纸":
                case "何记副签":
                case "牌面":
                case "窗格":
                case "梨":
                    return GetMaterial(CaseSurfaceKind.DossierPaper);

                case "私印":
                    return GetMaterial(CaseSurfaceKind.VermilionSeal);

                case "茶壶":
                    return GetMaterial(CaseSurfaceKind.PurpleClayTeapot);

                case "旧碗底":
                case "缺口碗沿":
                    return GetMaterial(CaseSurfaceKind.CoarseStonewareBowl);

                case "冷灶":
                    return GetMaterial(CaseSurfaceKind.ColdSootHearth);

                case "掌钉":
                case "门闩":
                case "高钉眼":
                case "低钉眼":
                case "门板缝":
                    return GetMaterial(CaseSurfaceKind.ColdCastIron);

                default:
                    return GetMaterial(CaseSurfaceKind.AgedElmTimber);
            }
        }

        private Material ClassifyReusedFbxMaterial(Material src, bool isBowlAsset)
        {
            Color tint = Color.white;
            if (src.HasProperty("_BaseColor")) tint = src.GetColor("_BaseColor");
            else if (src.HasProperty("_Color")) tint = src.GetColor("_Color");

            if (isBowlAsset || src.name.StartsWith("AF9673", StringComparison.OrdinalIgnoreCase))
                return CreateTintedVariant("ZishiCase_Bowl_" + src.name, tint * 1.04f, CaseSurfaceKind.CoarseStonewareBowl, 0.50f);

            Color.RGBToHSV(tint, out float h, out float s, out float v);

            // Slightly cool & darken imported sunlit Street.fbx colors so they match the rain-damp suspense palette seamlessly.
            Color dampTint = Color.Lerp(tint, new Color(tint.r * 0.84f, tint.g * 0.88f, tint.b * 0.94f, 1f), 0.45f);

            if (v < 0.35f && (s < 0.40f || (h > 0.48f && h < 0.72f)))
                return CreateTintedVariant("ZishiCase_FbxWetTile_" + src.name, dampTint, CaseSurfaceKind.RainWetBarrelTile, 0.48f);

            if ((h < 0.06f || h > 0.94f) && s > 0.45f)
                return CreateTintedVariant("ZishiCase_FbxVermilion_" + src.name, dampTint, CaseSurfaceKind.VermilionPillarLacquer, 0.36f);

            if (h >= 0.44f && h <= 0.66f && s > 0.24f)
                return CreateTintedVariant("ZishiCase_FbxIndigo_" + src.name, dampTint, CaseSurfaceKind.IndigoTeaCloth, 0.16f);

            if (h >= 0.06f && h <= 0.14f && s > 0.36f && v >= 0.52f)
                return CreateTintedVariant("ZishiCase_FbxBamboo_" + src.name, dampTint, CaseSurfaceKind.WovenBamboo, 0.22f);

            if (h >= 0.03f && h <= 0.13f && s >= 0.24f && v < 0.56f)
                return CreateTintedVariant("ZishiCase_FbxTimber_" + src.name, dampTint, CaseSurfaceKind.AgedElmTimber, 0.24f);

            if (v >= 0.64f)
                return CreateTintedVariant("ZishiCase_FbxPlaster_" + src.name, dampTint, CaseSurfaceKind.DampLimePlaster, 0.19f);

            return CreateTintedVariant("ZishiCase_FbxBrick_" + src.name, dampTint, CaseSurfaceKind.KaifengOfficialBrick, 0.22f);
        }

        private static bool IsUnderReusedAsset(Transform t, out bool isBowl)
        {
            isBowl = false;
            Transform cur = t;
            while (cur != null)
            {
                if (cur.name == "武大缺口碗")
                {
                    isBowl = true;
                    return true;
                }
                if (cur.name.StartsWith("阳谷街景 ·", StringComparison.Ordinal))
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        private static bool IsCharacterBodyPart(string name) =>
            name == "下襟" || name == "上衣" || name == "腰带" || name == "头" ||
            name == "发髻" || name == "鬓发" || name == "袖" || name == "裤" || name == "布鞋";

        // ==================== 2. TOKYO KAIFENG COURIER COMPOUND DETAILS ====================

        private void EnhanceTokyoKaifengCompound()
        {
            if (_tokyo == null) return;
            var group = NewGroup(_tokyo, "开封府驿署 · URP公廨陈设");

            Material brick = GetMaterial(CaseSurfaceKind.KaifengOfficialBrick);
            Material plinth = GetMaterial(CaseSurfaceKind.MossyStonePlinth);
            Material tile = GetMaterial(CaseSurfaceKind.RainWetBarrelTile);
            Material vermilion = GetMaterial(CaseSurfaceKind.VermilionPillarLacquer);
            Material timber = GetMaterial(CaseSurfaceKind.AgedElmTimber);
            Material paper = GetMaterial(CaseSurfaceKind.DossierPaper);
            Material seal = GetMaterial(CaseSurfaceKind.VermilionSeal);
            Material iron = GetMaterial(CaseSurfaceKind.ColdCastIron);
            Material warmGlow = GetMaterial(CaseSurfaceKind.WarmWindowGlow);

            // Courtyard enclosing blue-brick walls on West/East flanks (outside TokyoCourt [-5.6, 5.6] x [-2.6, 4.1]; South open for ortho camera!)
            foreach (int side in new[] { -1, 1 })
            {
                float wx = side * 6.35f;
                Decor(group, "驿署青砖院墙", brick, PrimitiveType.Cube, new Vector3(wx, 0.88f, 1.85f), new Vector3(0.28f, 1.76f, 10.2f));
                Decor(group, "院墙石基", plinth, PrimitiveType.Cube, new Vector3(wx, 0.16f, 1.85f), new Vector3(0.38f, 0.32f, 10.3f));
                Decor(group, "院墙筒瓦压顶", tile, PrimitiveType.Cube, new Vector3(wx, 1.82f, 1.85f), new Vector3(0.46f, 0.14f, 10.4f));
            }

            // Four stately Vermilion Colonnade Pillars ("朱漆立柱") & carved bluestone plinths along Kaifeng Yamen veranda (z = 4.46)
            foreach (float px in new[] { -3.85f, -1.42f, 1.42f, 3.85f })
            {
                Decor(group, "开封府柱础", plinth, PrimitiveType.Cylinder, new Vector3(px, 0.11f, 4.46f), new Vector3(0.42f, 0.11f, 0.42f));
                Decor(group, "开封府朱漆立柱", vermilion, PrimitiveType.Cylinder, new Vector3(px, 1.42f, 4.46f), new Vector3(0.24f, 1.32f, 0.24f));
            }
            Decor(group, "公廨额枋", vermilion, PrimitiveType.Cube, new Vector3(0f, 2.66f, 4.46f), new Vector3(8.4f, 0.18f, 0.22f));
            Decor(group, "公廨匾额", iron, PrimitiveType.Cube, new Vector3(0f, 2.86f, 4.38f), new Vector3(1.85f, 0.44f, 0.08f));

            // Official Case Desk Dossiers ("公案卷宗陈设" on "交差案" at (0, 4.23), tabletop y = 0.90m)
            Decor(group, "架阁卷宗匣", timber, PrimitiveType.Cube, new Vector3(-0.82f, 0.98f, 4.34f), new Vector3(0.46f, 0.16f, 0.30f));
            for (int s = 0; s < 3; s++)
            {
                var scroll = Decor(group, "公案卷轴", paper, PrimitiveType.Cylinder,
                    new Vector3(-0.82f + (s - 1) * 0.11f, 1.09f, 4.32f), new Vector3(0.065f, 0.15f, 0.065f));
                scroll.localRotation = Quaternion.Euler(0f, 12f * s, 90f);
            }
            Decor(group, "官印朱匣", seal, PrimitiveType.Cube, new Vector3(0.32f, 0.95f, 4.16f), new Vector3(0.16f, 0.10f, 0.16f));
            Decor(group, "端砚", iron, PrimitiveType.Cube, new Vector3(0.06f, 0.915f, 4.15f), new Vector3(0.15f, 0.03f, 0.20f));
            Decor(group, "笔架", timber, PrimitiveType.Cube, new Vector3(0.06f, 0.98f, 4.30f), new Vector3(0.22f, 0.13f, 0.04f));

            // Desk lantern & East Yanggu courier road post lantern
            Decor(group, "交差案风灯", warmGlow, PrimitiveType.Cylinder, new Vector3(0.96f, 1.01f, 4.22f), new Vector3(0.15f, 0.11f, 0.15f));
            AddWarmClueLight(group, "开封府公案暖光", new Vector3(0.15f, 1.65f, 3.85f), new Color(1.00f, 0.78f, 0.48f), 1.35f, 4.6f);

            Decor(group, "驿路拴马石桩", plinth, PrimitiveType.Cylinder, new Vector3(5.38f, 0.36f, 0.52f), new Vector3(0.22f, 0.36f, 0.22f));
            Decor(group, "驿路号灯", warmGlow, PrimitiveType.Sphere, new Vector3(5.05f, 2.24f, 1.10f), new Vector3(0.22f, 0.26f, 0.22f));
            AddWarmClueLight(group, "阳谷驿路引导灯", new Vector3(4.85f, 2.15f, 0.95f), new Color(1.00f, 0.74f, 0.42f), 1.15f, 4.0f);
        }

        // ==================== 3. YANGGU ZISHI STREET FORENSIC SANDBOX DETAILS ====================

        private void EnhanceYangguZishiInvestigation()
        {
            if (_yanggu == null) return;
            var group = NewGroup(_yanggu, "紫石街疑案 · URP现场物证细节");

            Material wetCurb = GetMaterial(CaseSurfaceKind.MossyStonePlinth);
            Material sealedWood = GetMaterial(CaseSurfaceKind.SealedDoorPlank);
            Material elmWood = GetMaterial(CaseSurfaceKind.AgedElmTimber);
            Material mourningPaper = GetMaterial(CaseSurfaceKind.MourningWhitePaper);
            Material dossierPaper = GetMaterial(CaseSurfaceKind.DossierPaper);
            Material indigoCloth = GetMaterial(CaseSurfaceKind.IndigoTeaCloth);
            Material hempCloth = GetMaterial(CaseSurfaceKind.DampHempCloth);
            Material bamboo = GetMaterial(CaseSurfaceKind.WovenBamboo);
            Material ceramic = GetMaterial(CaseSurfaceKind.CoarseStonewareBowl);
            Material sootBrick = GetMaterial(CaseSurfaceKind.ColdSootHearth);
            Material coldAsh = GetMaterial(CaseSurfaceKind.ColdWoodAsh);
            Material coldIron = GetMaterial(CaseSurfaceKind.ColdCastIron);
            Material warmGlow = GetMaterial(CaseSurfaceKind.WarmWindowGlow);
            Material sealMat = GetMaterial(CaseSurfaceKind.VermilionSeal);

            // 1. Wet bluestone drainage gutter curbs flanking main Zishi Street (outside [-2.47, 2.47] walkable width, flush y = 0.008m)
            Decor(group, "西侧湿石水沟缘", wetCurb, PrimitiveType.Cube, new Vector3(-2.54f, 0.008f, 4.2f), new Vector3(0.11f, 0.025f, 10.2f));
            Decor(group, "西侧北段水沟缘", wetCurb, PrimitiveType.Cube, new Vector3(-2.54f, 0.008f, 22.8f), new Vector3(0.11f, 0.025f, 8.2f));
            Decor(group, "东侧中段水沟缘", wetCurb, PrimitiveType.Cube, new Vector3(2.54f, 0.008f, 15.6f), new Vector3(0.11f, 0.025f, 9.2f));

            // 2. WU HOUSE SEALED DOOR PLANKS & MOURNING STRIPS ("武家封门木板", swings naturally with _wuDoorLeaf!)
            if (_wuDoorLeaf != null)
            {
                var battenA = Decor(_wuDoorLeaf, "武家封门斜木板", sealedWood, PrimitiveType.Cube,
                    new Vector3(0.095f, 1.36f, -0.52f), new Vector3(0.032f, 0.14f, 0.96f));
                battenA.localRotation = Quaternion.Euler(14f, 0f, 0f);

                var battenB = Decor(_wuDoorLeaf, "武家封门横木条", sealedWood, PrimitiveType.Cube,
                    new Vector3(0.095f, 0.76f, -0.52f), new Vector3(0.030f, 0.12f, 0.92f));
                battenB.localRotation = Quaternion.Euler(-8f, 0f, 0f);

                var strip = Decor(_wuDoorLeaf, "武家素白封条", mourningPaper, PrimitiveType.Cube,
                    new Vector3(0.112f, 1.48f, -0.48f), new Vector3(0.008f, 0.36f, 0.085f));
                strip.localRotation = Quaternion.Euler(11f, 0f, 0f);
            }
            // Idle unloaded flatbread carrying pole leaning cold outside Wu House wall (-2.52, z = 19.35)
            var idlePole = Decor(group, "武家倚墙空扁担", bamboo, PrimitiveType.Cube,
                new Vector3(-2.50f, 0.92f, 19.35f), new Vector3(0.055f, 1.86f, 0.075f));
            idlePole.localRotation = Quaternion.Euler(7f, 0f, -6f);
            Decor(group, "门楣素白纸幡", mourningPaper, PrimitiveType.Cube,
                new Vector3(-2.49f, 2.18f, 17.12f), new Vector3(0.015f, 0.32f, 0.09f));

            // 3. WU HOUSE COLD HEARTH RESIDUAL ASH & TABLE MOURNING CLUES ("冷灶残灰", stove at (-6.72, 0.47, 20.45))
            Decor(group, "冷灶青石灶台面", wetCurb, PrimitiveType.Cube,
                new Vector3(-6.72f, 0.945f, 20.45f), new Vector3(1.20f, 0.035f, 0.80f));
            Decor(group, "冷灶铁锅", coldIron, PrimitiveType.Cylinder,
                new Vector3(-6.72f, 0.98f, 20.45f), new Vector3(0.56f, 0.045f, 0.56f));
            var coldLid = Decor(group, "斜盖冷锅木盖", sealedWood, PrimitiveType.Cylinder,
                new Vector3(-6.66f, 1.03f, 20.48f), new Vector3(0.52f, 0.022f, 0.52f));
            coldLid.localRotation = Quaternion.Euler(4f, 18f, -6f);

            Decor(group, "冷灶黑窟灶口", coldIron, PrimitiveType.Cube,
                new Vector3(-6.13f, 0.24f, 20.45f), new Vector3(0.04f, 0.38f, 0.40f));
            Decor(group, "冷灶残灰堆", coldAsh, PrimitiveType.Sphere,
                new Vector3(-5.98f, 0.055f, 20.44f), new Vector3(0.46f, 0.075f, 0.52f));
            Decor(group, "灶口散落冷灰", coldAsh, PrimitiveType.Cylinder,
                new Vector3(-5.80f, 0.042f, 20.38f), new Vector3(0.36f, 0.012f, 0.34f));
            for (int c = 0; c < 2; c++)
            {
                var charStick = Decor(group, "熄灭残炭", coldIron, PrimitiveType.Cylinder,
                    new Vector3(-5.92f + c * 0.08f, 0.075f, 20.42f + c * 0.07f), new Vector3(0.045f, 0.14f, 0.045f));
                charStick.localRotation = Quaternion.Euler(84f, 32f + c * 44f, 0f);
            }
            Decor(group, "冷灶烟熏墙迹", sootBrick, PrimitiveType.Cube,
                new Vector3(-6.72f, 1.48f, 20.88f), new Vector3(0.82f, 1.05f, 0.03f));

            // Mourning cloth strip & cold incense dish on Wu House table (-5.24, 19.22) beside outward-chipped bowl (-5.7, 0.9, 19.04)
            Decor(group, "方桌素麻桌旗", mourningPaper, PrimitiveType.Cube,
                new Vector3(-5.24f, 0.903f, 19.22f), new Vector3(1.42f, 0.008f, 0.34f));
            Decor(group, "冷香灰碟", coldAsh, PrimitiveType.Cylinder,
                new Vector3(-5.22f, 0.92f, 19.18f), new Vector3(0.18f, 0.020f, 0.18f));
            Decor(group, "案头残油灯盏", warmGlow, PrimitiveType.Cylinder,
                new Vector3(-4.72f, 0.93f, 19.46f), new Vector3(0.11f, 0.035f, 0.11f));

            AddWarmClueLight(group, "武家门口悬疑微光", new Vector3(-2.10f, 2.25f, 17.60f), new Color(1.00f, 0.72f, 0.40f), 1.15f, 4.0f);
            AddWarmClueLight(group, "武家缺口碗灵前微灯", new Vector3(-5.35f, 1.65f, 19.10f), new Color(1.00f, 0.75f, 0.44f), 1.38f, 4.4f);

            // 4. WANG PO TEAHOUSE SPLIT DOOR CURTAIN & TEA PENNANT ("王婆茶坊门帘茶幌", house at (-4.06, 13.85), table (-2.62, 12.22))
            Decor(group, "王婆茶坊帘杆", bamboo, PrimitiveType.Cylinder,
                new Vector3(-2.74f, 2.02f, 13.85f), new Vector3(0.05f, 0.56f, 0.05f))
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            // Split indigo/bamboo doorway curtain panels (left hung low, right tied half-up)
            Decor(group, "王婆茶坊门帘左幅", indigoCloth, PrimitiveType.Cube,
                new Vector3(-2.74f, 1.48f, 13.60f), new Vector3(0.035f, 1.02f, 0.42f));
            Decor(group, "王婆茶坊门帘右卷", indigoCloth, PrimitiveType.Cube,
                new Vector3(-2.74f, 1.70f, 14.08f), new Vector3(0.035f, 0.58f, 0.42f));
            Decor(group, "茶坊竹编帘眉", bamboo, PrimitiveType.Cube,
                new Vector3(-2.73f, 1.96f, 13.84f), new Vector3(0.045f, 0.14f, 0.94f));

            // Projecting Tea Pennant ("茶幌")
            Decor(group, "王婆茶幌挑竿", bamboo, PrimitiveType.Cube,
                new Vector3(-2.35f, 2.52f, 14.42f), new Vector3(0.96f, 0.05f, 0.05f))
                .localRotation = Quaternion.Euler(0f, 0f, 10f);
            Decor(group, "王婆茶幌布幡", indigoCloth, PrimitiveType.Cube,
                new Vector3(-1.95f, 2.04f, 14.42f), new Vector3(0.025f, 0.84f, 0.38f));
            Decor(group, "茶幌题签", dossierPaper, PrimitiveType.Cube,
                new Vector3(-1.93f, 2.08f, 14.42f), new Vector3(0.012f, 0.34f, 0.24f));

            // Teacups & tray on Wang Po's tea table (-2.62, 12.22)
            Decor(group, "茶坊竹茶盘", bamboo, PrimitiveType.Cube,
                new Vector3(-2.62f, 0.905f, 12.42f), new Vector3(0.36f, 0.016f, 0.44f));
            for (int cup = 0; cup < 2; cup++)
            {
                Decor(group, "粗陶茶盏", ceramic, PrimitiveType.Cylinder,
                    new Vector3(-2.58f + cup * 0.10f, 0.93f, 12.36f + cup * 0.14f), new Vector3(0.09f, 0.028f, 0.09f));
            }
            Decor(group, "茶坊檐下小灯", warmGlow, PrimitiveType.Sphere,
                new Vector3(-2.62f, 2.28f, 12.95f), new Vector3(0.20f, 0.24f, 0.20f));
            AddWarmClueLight(group, "王婆茶坊微暖灯", new Vector3(-2.35f, 2.10f, 12.85f), new Color(1.00f, 0.74f, 0.42f), 1.12f, 3.9f);

            // 5. COBBLER STALL (4.18, 10.15), YUN GE ALLEY (-6.65, 14.15), HE JIUSHU WORKBENCH (4.22, 23.0), YAMEN DESK (4.55, 0.76)
            Decor(group, "鞋匠竹针线筐", bamboo, PrimitiveType.Cylinder,
                new Vector3(4.36f, 0.94f, 10.22f), new Vector3(0.28f, 0.045f, 0.28f));
            Decor(group, "待纳布鞋底", hempCloth, PrimitiveType.Cube,
                new Vector3(4.10f, 0.91f, 10.24f), new Vector3(0.11f, 0.018f, 0.24f));

            Decor(group, "后巷潮湿草席", bamboo, PrimitiveType.Cube,
                new Vector3(-6.65f, 0.012f, 14.25f), new Vector3(0.86f, 0.012f, 0.76f));

            // He Jiushu Coroner Evidence Pouch & Inspection Tray (table at (4.22, 23.0))
            Decor(group, "何九叔验骨木盘", elmWood, PrimitiveType.Cube,
                new Vector3(4.44f, 0.91f, 23.08f), new Vector3(0.38f, 0.022f, 0.26f));
            Decor(group, "何九叔收殓布囊", hempCloth, PrimitiveType.Sphere,
                new Vector3(4.42f, 0.96f, 23.08f), new Vector3(0.22f, 0.11f, 0.18f));
            Decor(group, "何记案头风灯", warmGlow, PrimitiveType.Cylinder,
                new Vector3(4.68f, 0.98f, 22.82f), new Vector3(0.13f, 0.09f, 0.13f));
            AddWarmClueLight(group, "何九叔证物暖灯", new Vector3(4.15f, 1.75f, 22.75f), new Color(1.00f, 0.76f, 0.45f), 1.28f, 4.2f);

            // County Yamen Petition Desk & Barrier (4.55, 0.76)
            Decor(group, "县衙卷宗叠册", dossierPaper, PrimitiveType.Cube,
                new Vector3(4.78f, 0.93f, 0.68f), new Vector3(0.32f, 0.06f, 0.24f));
            Decor(group, "县衙朱漆镇尺", sealMat, PrimitiveType.Cube,
                new Vector3(4.36f, 0.935f, 0.88f), new Vector3(0.05f, 0.025f, 0.24f));
            AddWarmClueLight(group, "县衙外案灯火", new Vector3(4.35f, 1.85f, 1.25f), new Color(1.00f, 0.78f, 0.48f), 1.20f, 4.3f);

            // North End Lion Tower 2nd-Floor Warm Banquet Windows ("狮子楼二楼" lead at (0, 31.0))
            for (int w = -1; w <= 1; w++)
            {
                Decor(group, "狮子楼二楼暖窗", warmGlow, PrimitiveType.Cube,
                    new Vector3(w * 1.45f, 2.35f, 28.58f), new Vector3(0.72f, 0.68f, 0.06f));
            }
            Decor(group, "狮子楼朱漆阑干", sealMat, PrimitiveType.Cube,
                new Vector3(0f, 1.86f, 28.52f), new Vector3(4.8f, 0.26f, 0.08f));
            AddWarmClueLight(group, "狮子楼二楼灯火", new Vector3(0f, 2.45f, 27.9f), new Color(1.00f, 0.72f, 0.38f), 1.25f, 5.2f);
        }

        // ==================== 4. SOFT FOOT CONTACT SHADOWS & RESTRAINED GROUND ANCHORS ====================

        private void AttachCharacterContactShadows()
        {
            if (_root == null || _contactShadowMat == null) return;

            string[] characterNames =
            {
                "武松 · 预览替身",
                "东京差吏",
                "潘金莲",
                "王婆",
                "郓哥 · 后巷",
                "郓哥 · 台阶",
                "何九叔",
                "书吏",
                "鞋匠"
            };

            foreach (var tr in _root.GetComponentsInChildren<Transform>(true))
            {
                bool match = false;
                for (int i = 0; i < characterNames.Length; i++)
                {
                    if (tr.name == characterNames[i]) { match = true; break; }
                }
                if (!match) continue;

                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "脚底接触影";
                DestroySafe(quad.GetComponent<Collider>());
                quad.transform.SetParent(tr, false);
                quad.transform.localPosition = new Vector3(0f, 0.012f, 0.02f);
                quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                quad.transform.localScale = new Vector3(0.88f, 0.76f, 1f);

                var mr = quad.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _contactShadowMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                ContactShadowCount++;
            }
        }

        private void BuildGroundInvestigationAnchors()
        {
            if (_groundAnchorMat == null) return;

            if (_tokyo != null)
            {
                var tokyoAnchors = NewGroup(_tokyo, "东京勘查点地面锚点");
                foreach (var pt in CaseMap.Points(CaseTravel.TokyoDesk))
                    CreateGroundAnchorQuad(tokyoAnchors, pt);
            }

            if (_yanggu != null)
            {
                var yangguAnchors = NewGroup(_yanggu, "阳谷勘查点地面锚点");
                foreach (var pt in CaseMap.Points(CaseTravel.Yanggu))
                    CreateGroundAnchorQuad(yangguAnchors, pt);
            }
        }

        private void CreateGroundAnchorQuad(Transform parent, CasePoint pt)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "勘查地面锚点 · " + pt.Label;
            DestroySafe(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = new Vector3(pt.Position.x, 0.015f, pt.Position.y);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float diameter = Mathf.Clamp(pt.Radius * 0.92f, 1.02f, 1.32f);
            quad.transform.localScale = new Vector3(diameter, diameter, 1f);

            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _groundAnchorMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            GroundAnchorCount++;
        }

        // ==================== 5. MATERIAL & SHARED PROCEDURAL TEXTURE BUILDERS ====================

        private void BuildContactAndAnchorMaterials(Func<string, Shader> shaderFinder)
        {
            Shader transShader = ResolveTransparentShader(_usingUrp, shaderFinder);
            _contactShadowMat = CreateTransparentUnlitMaterial("ZishiCase_FootContactShadow", transShader, s_sharedTextures.FootShadowTex);
            _groundAnchorMat = CreateTransparentUnlitMaterial("ZishiCase_GroundAnchorRing", transShader, s_sharedTextures.GroundAnchorTex);
        }

        private static Material CreateTransparentUnlitMaterial(string matName, Shader shader, Texture2D tex)
        {
            var mat = new Material(shader)
            {
                name = matName,
                enableInstancing = true,
                renderQueue = (int)RenderQueue.Transparent
            };
            mat.color = Color.white;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            return mat;
        }

        private Material CreateSurfaceMaterial(CaseSurfaceKind kind)
        {
            var mat = new Material(_litShader)
            {
                name = "ZishiCase_" + kind,
                enableInstancing = true
            };
            var t = s_sharedTextures;

            switch (kind)
            {
                case CaseSurfaceKind.WetBluestoneA:
                    ConfigurePbr(mat, new Color(0.45f, 0.49f, 0.53f), t.GneissAlbedo, t.GneissNormal, 0.62f, 0.06f, 0.96f, new Vector2(0.85f, 0.85f));
                    break;
                case CaseSurfaceKind.WetBluestoneB:
                    ConfigurePbr(mat, new Color(0.40f, 0.45f, 0.50f), t.GneissAlbedo, t.GneissNormal, 0.68f, 0.07f, 0.92f, new Vector2(0.95f, 0.95f));
                    break;
                case CaseSurfaceKind.WetBluestoneC:
                    ConfigurePbr(mat, new Color(0.48f, 0.50f, 0.51f), t.GneissAlbedo, t.GneissNormal, 0.54f, 0.05f, 1.00f, new Vector2(0.80f, 0.80f));
                    break;
                case CaseSurfaceKind.WetMortarRoadbed:
                    ConfigurePbr(mat, new Color(0.28f, 0.27f, 0.27f), t.SiltAlbedo, t.SiltNormal, 0.38f, 0.02f, 0.88f, new Vector2(6f, 9f));
                    break;
                case CaseSurfaceKind.KaifengOfficialBrick:
                    ConfigurePbr(mat, new Color(0.43f, 0.47f, 0.50f), t.BrickAlbedo, t.BrickNormal, 0.24f, 0.02f, 1.05f, new Vector2(2.4f, 2.0f));
                    break;
                case CaseSurfaceKind.DampLimePlaster:
                    ConfigurePbr(mat, new Color(0.71f, 0.66f, 0.57f), t.PlasterAlbedo, t.PlasterNormal, 0.20f, 0f, 0.78f, new Vector2(1.8f, 1.6f));
                    break;
                case CaseSurfaceKind.DampClayWall:
                    ConfigurePbr(mat, new Color(0.53f, 0.44f, 0.39f), t.BrickAlbedo, t.BrickNormal, 0.19f, 0f, 0.94f, new Vector2(2.0f, 1.8f));
                    break;
                case CaseSurfaceKind.MossyStonePlinth:
                    ConfigurePbr(mat, new Color(0.41f, 0.45f, 0.43f), t.DadoAlbedo, t.DadoNormal, 0.36f, 0.02f, 1.08f, new Vector2(2.2f, 1.2f));
                    break;
                case CaseSurfaceKind.RainWetBarrelTile:
                    ConfigurePbr(mat, new Color(0.21f, 0.25f, 0.28f), t.TileAlbedo, t.TileNormal, 0.52f, 0.05f, 1.15f, new Vector2(3.2f, 2.4f));
                    break;
                case CaseSurfaceKind.AgedElmTimber:
                    ConfigurePbr(mat, new Color(0.35f, 0.24f, 0.18f), t.TimberAlbedo, t.TimberNormal, 0.24f, 0f, 0.90f, new Vector2(1.4f, 2.2f));
                    break;
                case CaseSurfaceKind.SealedDoorPlank:
                    ConfigurePbr(mat, new Color(0.44f, 0.34f, 0.25f), t.TimberAlbedo, t.TimberNormal, 0.15f, 0f, 1.05f, new Vector2(1.2f, 2.4f));
                    break;
                case CaseSurfaceKind.VermilionPillarLacquer:
                    ConfigurePbr(mat, new Color(0.62f, 0.18f, 0.12f), t.TimberAlbedo, t.TimberNormal, 0.40f, 0.03f, 0.50f, new Vector2(1.2f, 2.2f));
                    break;
                case CaseSurfaceKind.IndigoTeaCloth:
                    ConfigurePbr(mat, new Color(0.24f, 0.37f, 0.41f), t.ClothAlbedo, t.ClothNormal, 0.15f, 0f, 0.68f, new Vector2(2.2f, 2.4f));
                    break;
                case CaseSurfaceKind.DampHempCloth:
                    ConfigurePbr(mat, new Color(0.56f, 0.47f, 0.39f), t.ClothAlbedo, t.ClothNormal, 0.14f, 0f, 0.72f, new Vector2(2.2f, 2.4f));
                    break;
                case CaseSurfaceKind.WovenBamboo:
                    ConfigurePbr(mat, new Color(0.64f, 0.50f, 0.32f), t.BambooAlbedo, t.BambooNormal, 0.22f, 0f, 0.96f, new Vector2(2.6f, 2.6f));
                    break;
                case CaseSurfaceKind.DossierPaper:
                    ConfigurePbr(mat, new Color(0.88f, 0.78f, 0.56f), t.PlasterAlbedo, t.ClothNormal, 0.14f, 0f, 0.26f, Vector2.one);
                    break;
                case CaseSurfaceKind.MourningWhitePaper:
                    ConfigurePbr(mat, new Color(0.84f, 0.84f, 0.80f), t.PlasterAlbedo, t.ClothNormal, 0.11f, 0f, 0.30f, Vector2.one);
                    break;
                case CaseSurfaceKind.VermilionSeal:
                    ConfigurePbr(mat, new Color(0.72f, 0.16f, 0.10f), t.PlasterAlbedo, t.PlasterNormal, 0.28f, 0f, 0.25f, Vector2.one,
                        emission: new Color(0.16f, 0.03f, 0.01f));
                    break;
                case CaseSurfaceKind.CoarseStonewareBowl:
                    ConfigurePbr(mat, new Color(0.82f, 0.78f, 0.68f), t.PlasterAlbedo, t.PlasterNormal, 0.52f, 0.02f, 0.24f, Vector2.one);
                    break;
                case CaseSurfaceKind.PurpleClayTeapot:
                    ConfigurePbr(mat, new Color(0.54f, 0.24f, 0.17f), t.PlasterAlbedo, t.PlasterNormal, 0.48f, 0.03f, 0.24f, Vector2.one);
                    break;
                case CaseSurfaceKind.ColdSootHearth:
                    ConfigurePbr(mat, new Color(0.24f, 0.24f, 0.25f), t.BrickAlbedo, t.BrickNormal, 0.18f, 0.02f, 1.12f, new Vector2(2.0f, 1.6f));
                    break;
                case CaseSurfaceKind.ColdWoodAsh:
                    ConfigurePbr(mat, new Color(0.52f, 0.53f, 0.52f), t.AshAlbedo, t.AshNormal, 0.06f, 0f, 1.15f, new Vector2(2.0f, 2.0f));
                    break;
                case CaseSurfaceKind.ColdCastIron:
                    ConfigurePbr(mat, new Color(0.17f, 0.19f, 0.21f), t.GneissAlbedo, t.PlasterNormal, 0.46f, 0.68f, 0.28f, Vector2.one);
                    break;
                case CaseSurfaceKind.WarmWindowGlow:
                    ConfigurePbr(mat, new Color(0.98f, 0.76f, 0.42f), t.PlasterAlbedo, null, 0.25f, 0f, 0f, Vector2.one,
                        emission: new Color(1.55f, 0.96f, 0.36f));
                    break;
                case CaseSurfaceKind.CharacterSkin:
                    ConfigurePbr(mat, new Color(0.71f, 0.51f, 0.38f), t.PlasterAlbedo, null, 0.18f, 0f, 0f, Vector2.one);
                    break;
                default: // CharacterCloth
                    ConfigurePbr(mat, new Color(0.80f, 0.74f, 0.60f), t.ClothAlbedo, t.ClothNormal, 0.14f, 0f, 0.48f, new Vector2(1.8f, 1.8f));
                    break;
            }
            return mat;
        }

        private Material CreateTintedVariant(string name, Color tint, CaseSurfaceKind template, float smoothness)
        {
            var variant = new Material(GetMaterial(template))
            {
                name = name,
                enableInstancing = true
            };
            variant.color = tint;
            if (variant.HasProperty("_BaseColor")) variant.SetColor("_BaseColor", tint);
            if (variant.HasProperty("_Color")) variant.SetColor("_Color", tint);
            if (variant.HasProperty("_Smoothness")) variant.SetFloat("_Smoothness", smoothness);
            if (variant.HasProperty("_Glossiness")) variant.SetFloat("_Glossiness", smoothness);
            _customVariants.Add(variant);
            return variant;
        }

        private static void ConfigurePbr(Material mat, Color baseColor, Texture2D albedo, Texture2D normalMap,
            float smoothness, float metallic, float bumpScale, Vector2 tiling, Color emission = default)
        {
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

        private static void EnsureSharedTextures()
        {
            if (s_sharedTextures != null && s_sharedTextures.FootShadowTex != null)
                return;

            const int size = 96;
            var pack = new SharedTexturePack();

#if UNITY_EDITOR
            const string yangguDir = "Assets/_Project/Models/Yanggu/";
            var nrmImp = AssetImporter.GetAtPath(yangguDir + "GneissNormal.png") as TextureImporter;
            if (nrmImp != null && nrmImp.textureType != TextureImporterType.NormalMap)
            {
                nrmImp.textureType = TextureImporterType.NormalMap;
                nrmImp.SaveAndReimport();
            }
            pack.GneissAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(yangguDir + "Gneiss.png");
            pack.GneissNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(yangguDir + "GneissNormal.png");
            pack.SiltAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(yangguDir + "Silt.png");
#endif

            if (pack.GneissAlbedo == null)
            {
                pack.GneissAlbedo = BuildTex("Case_GneissAlbedo", size, false, (u, v) =>
                {
                    float s = Mathf.Lerp(0.78f, 1.04f, Fbm(u * 8f, v * 8f, 4));
                    return new Color(s * 0.96f, s * 0.99f, s, 1f);
                });
            }
            if (pack.GneissNormal == null)
            {
                pack.GneissNormal = BuildNormal("Case_GneissNormal", size, 2.3f,
                    (u, v) => Fbm(u * 10f, v * 10f, 4));
            }
            if (pack.SiltAlbedo == null)
            {
                pack.SiltAlbedo = BuildTex("Case_SiltAlbedo", size, false, (u, v) =>
                {
                    float s = Mathf.Lerp(0.80f, 1.03f, Fbm(u * 14f, v * 14f, 3));
                    return new Color(s, s * 0.97f, s * 0.93f, 1f);
                });
            }
            pack.SiltNormal = BuildNormal("Case_SiltNormal", size, 1.9f, (u, v) => Fbm(u * 15f, v * 15f, 3));

            pack.BrickAlbedo = BuildTex("Case_BrickAlbedo", size, false, (u, v) =>
            {
                float row = Mathf.Floor(v * 9f);
                float bu = Frac(u * 4.5f + (row % 2f) * 0.5f);
                float bv = Frac(v * 9f);
                float mortar = (bu < 0.07f || bv < 0.11f) ? 0.74f : 1.0f;
                float wear = Mathf.Lerp(0.84f, 1.05f, Fbm(u * 8f, v * 8f, 3));
                float s = mortar * wear;
                return new Color(s * 0.97f, s * 0.99f, s, 1f);
            });
            pack.BrickNormal = BuildNormal("Case_BrickNormal", size, 2.5f, (u, v) =>
            {
                float row = Mathf.Floor(v * 9f);
                float bu = Frac(u * 4.5f + (row % 2f) * 0.5f);
                float bv = Frac(v * 9f);
                return ((bu < 0.07f || bv < 0.11f) ? 0.18f : 0.86f) + Fbm(u * 12f, v * 12f, 2) * 0.25f;
            });

            pack.PlasterAlbedo = BuildTex("Case_PlasterAlbedo", size, false, (u, v) =>
            {
                float s = Mathf.Lerp(0.86f, 1.05f, Fbm(u * 7f, v * 7f, 3));
                return new Color(s, s * 0.99f, s * 0.96f, 1f);
            });
            pack.PlasterNormal = BuildNormal("Case_PlasterNormal", size, 1.3f, (u, v) => Fbm(u * 9f, v * 9f, 3));

            pack.DadoAlbedo = BuildTex("Case_DadoAlbedo", size, false, (u, v) =>
            {
                float m = Fbm(u * 10f, v * 9f, 3);
                bool moss = (m + (1f - v) * 0.35f) > 0.74f;
                float s = Mathf.Lerp(0.80f, 1.04f, m);
                return moss ? new Color(s * 0.78f, s * 0.98f, s * 0.80f, 1f) : new Color(s * 0.95f, s * 0.97f, s, 1f);
            });
            pack.DadoNormal = BuildNormal("Case_DadoNormal", size, 2.3f, (u, v) => Fbm(u * 11f, v * 11f, 3));

            pack.TileAlbedo = BuildTex("Case_TileAlbedo", size, false, (u, v) =>
            {
                float rib = 0.76f + 0.24f * Mathf.Sin(u * Mathf.PI * 16f);
                float lap = 0.88f + 0.12f * Frac(v * 10f);
                float c = rib * lap;
                return new Color(c * 0.95f, c * 0.98f, c, 1f);
            });
            pack.TileNormal = BuildNormal("Case_TileNormal", size, 2.8f,
                (u, v) => 0.5f + 0.42f * Mathf.Sin(u * Mathf.PI * 16f) + 0.1f * Frac(v * 10f));

            pack.TimberAlbedo = BuildTex("Case_TimberAlbedo", size, false, (u, v) =>
            {
                float g = 0.84f + 0.16f * Mathf.Sin((u * 18f + Fbm(u * 4f, v * 3f, 2) * 2.2f) * Mathf.PI);
                return new Color(g, g * 0.95f, g * 0.90f, 1f);
            });
            pack.TimberNormal = BuildNormal("Case_TimberNormal", size, 1.7f,
                (u, v) => 0.5f + 0.35f * Mathf.Sin((u * 18f + Fbm(u * 4f, v * 3f, 2) * 2.2f) * Mathf.PI));

            pack.ClothAlbedo = BuildTex("Case_ClothAlbedo", size, false, (u, v) =>
            {
                float w = (0.93f + 0.07f * Mathf.Sin(u * Mathf.PI * 36f)) * (0.93f + 0.07f * Mathf.Sin(v * Mathf.PI * 36f));
                return new Color(w, w * 0.99f, w * 0.97f, 1f);
            });
            pack.ClothNormal = BuildNormal("Case_ClothNormal", size, 1.2f,
                (u, v) => 0.35f * Mathf.Sin(u * Mathf.PI * 36f) + 0.35f * Mathf.Sin(v * Mathf.PI * 36f));

            pack.BambooAlbedo = BuildTex("Case_BambooAlbedo", size, false, (u, v) =>
            {
                bool over = (((int)Mathf.Floor(u * 10f) + (int)Mathf.Floor(v * 10f)) & 1) == 0;
                float s = over ? 0.84f + 0.18f * Mathf.Sin(Frac(v * 10f) * Mathf.PI) : 0.80f + 0.18f * Mathf.Sin(Frac(u * 10f) * Mathf.PI);
                return new Color(s, s * 0.96f, s * 0.88f, 1f);
            });
            pack.BambooNormal = BuildNormal("Case_BambooNormal", size, 2.2f, (u, v) =>
            {
                bool over = (((int)Mathf.Floor(u * 10f) + (int)Mathf.Floor(v * 10f)) & 1) == 0;
                return over ? Mathf.Sin(Frac(v * 10f) * Mathf.PI) : 0.7f * Mathf.Sin(Frac(u * 10f) * Mathf.PI);
            });

            pack.AshAlbedo = BuildTex("Case_ColdAshAlbedo", size, false, (u, v) =>
            {
                float flake = Fbm(u * 20f, v * 20f, 3);
                float speck = Fbm(u * 38f, v * 38f, 2) < 0.28f ? 0.55f : 1.0f;
                float s = Mathf.Lerp(0.75f, 1.06f, flake) * speck;
                return new Color(s * 0.98f, s * 0.99f, s, 1f);
            });
            pack.AshNormal = BuildNormal("Case_ColdAshNormal", size, 2.1f, (u, v) => Fbm(u * 22f, v * 22f, 3));

            pack.FootShadowTex = BuildClampedTex("Case_FootContactShadow", 64, (u, v) =>
            {
                float dx = (u - 0.5f) * 2f;
                float dy = (v - 0.5f) * 2f;
                float r2 = dx * dx + dy * dy;
                float alpha = 0.58f * Mathf.Pow(Mathf.Clamp01(1f - r2), 2.6f);
                return new Color(0.03f, 0.04f, 0.05f, alpha);
            });

            pack.GroundAnchorTex = BuildClampedTex("Case_GroundAnchorRing", 96, (u, v) =>
            {
                float dx = (u - 0.5f) * 2f;
                float dy = (v - 0.5f) * 2f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx);
                // Restrained outer compass ring + subtle inner dot & 4 cardinal ticks
                float outerRing = Mathf.Exp(-Mathf.Pow((r - 0.80f) / 0.038f, 2f));
                float dashMask = 0.55f + 0.45f * Mathf.Cos(angle * 8f);
                float innerRing = 0.45f * Mathf.Exp(-Mathf.Pow((r - 0.56f) / 0.025f, 2f));
                float centerFill = 0.10f * Mathf.Clamp01(1f - r / 0.80f);
                float alpha = Mathf.Clamp01(outerRing * dashMask * 0.46f + innerRing * 0.34f + centerFill);
                return new Color(0.88f, 0.78f, 0.56f, alpha);
            });

            s_sharedTextures = pack;
        }

        private static Texture2D BuildTex(string name, int size, bool linear, Func<float, float, Color> fn)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, linear)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            var cols = new Color[size * size];
            float inv = 1f / size;
            for (int y = 0; y < size; y++)
            {
                float v = y * inv;
                int row = y * size;
                for (int x = 0; x < size; x++)
                    cols[row + x] = fn(x * inv, v);
            }
            tex.SetPixels(cols);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildClampedTex(string name, int size, Func<float, float, Color> fn)
        {
            var tex = BuildTex(name, size, false, fn);
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        private static Texture2D BuildNormal(string name, int size, float strength, Func<float, float, float> height)
        {
            float step = 1f / size;
            return BuildTex(name, size, true, (u, v) =>
            {
                float hL = height(Mathf.Repeat(u - step, 1f), v);
                float hR = height(Mathf.Repeat(u + step, 1f), v);
                float hD = height(u, Mathf.Repeat(v - step, 1f));
                float hU = height(u, Mathf.Repeat(v + step, 1f));
                var n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            });
        }

        private static Transform NewGroup(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        private static Transform Decor(Transform parent, string name, Material mat, PrimitiveType shape,
            Vector3 localPos, Vector3 localScale)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = name;
            DestroySafe(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        private static Light AddWarmClueLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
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

            for (int i = 0; i < _customVariants.Count; i++)
                if (_customVariants[i] != null) DestroySafe(_customVariants[i]);
            _customVariants.Clear();

            DestroySafe(_contactShadowMat);
            DestroySafe(_groundAnchorMat);
            DestroySafe(_volumeProfile);
            _contactShadowMat = null;
            _groundAnchorMat = null;
            _volumeProfile = null;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}

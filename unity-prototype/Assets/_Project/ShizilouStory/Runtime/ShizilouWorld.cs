using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Xingzhe.ShizilouStory
{
    public struct ShizilouOptionalAssets
    {
        public GameObject StreetModel;
        public GameObject WuSongModel;
        public GameObject ShortDaoModel;
        public GameObject BracerModel;
        public GameObject BowlModel;
    }

    /// <summary>
    /// URP-compatible two-story Lion Tower (狮子楼) + Yanggu Crossroad + distant Zishi Street bamboo-curtain landmark.
    /// Guarantees zero magenta missing shaders across both procedural primitives and any reused read-only FBX meshes.
    /// </summary>
    public sealed class ShizilouWorld : IDisposable
    {
        public static readonly string[] PreferredShaderOrder =
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Simple Lit",
            "Standard",
            "Unlit/Color"
        };

        static readonly Color Bluestone = new Color32(108, 111, 114, 255);
        static readonly Color MortarGround = new Color32(78, 72, 66, 255);
        static readonly Color PlasterWall = new Color32(194, 173, 140, 255);
        static readonly Color AgedTimber = new Color32(88, 57, 39, 255);
        static readonly Color DarkTimber = new Color32(54, 36, 26, 255);
        static readonly Color GrayTile = new Color32(56, 62, 66, 255);
        static readonly Color BambooMat = new Color32(174, 148, 96, 255);
        static readonly Color WineBannerRed = new Color32(158, 49, 36, 255);
        static readonly Color PorcelainWhite = new Color32(226, 221, 208, 255);
        static readonly Color PetitionPaperTint = new Color32(232, 214, 172, 255);
        static readonly Color HeroCoat = new Color32(54, 66, 78, 255);
        static readonly Color BossSilk = new Color32(118, 44, 48, 255);
        static readonly Color ShoemakerCloth = new Color32(92, 84, 72, 255);
        static readonly Color YungeCloth = new Color32(138, 108, 76, 255);
        static readonly Color WaiterCloth = new Color32(84, 106, 112, 255);
        static readonly Color BailiffCloth = new Color32(48, 52, 58, 255);
        static readonly Color SkinTone = new Color32(182, 134, 100, 255);
        static readonly Color SteelBlade = new Color32(192, 198, 204, 255);
        static readonly Color CrimsonDanger = new Color32(218, 38, 32, 255);
        static readonly Color BrassBadge = new Color32(196, 158, 82, 255);

        readonly Transform root;
        readonly Shader activeLitShader;
        readonly Dictionary<Color32, Material> colorMaterials = new Dictionary<Color32, Material>();
        readonly List<Material> convertedMaterials = new List<Material>();
        readonly Light sunLight;
        readonly Light parlorFillLight;
        readonly Camera camera;

        // Actors & Rig parts
        public Transform HeroRoot { get; private set; }
        public Transform HeroRightArm { get; private set; }
        public Transform HeroLeftArm { get; private set; }
        public Transform HeroShortBladeHand { get; private set; }
        public Transform HeroShortBladeSheath { get; private set; }
        public Transform HeroCangue { get; private set; }
        readonly Transform[] heroLegs = new Transform[2];

        public Transform BossRoot { get; private set; }
        public Transform BossRightArm { get; private set; }
        public Transform BossLeftArm { get; private set; }
        public Transform BossTwinBladeRight { get; private set; }
        public Transform BossTwinBladeLeft { get; private set; }
        public Transform BossFinisherRedDot { get; private set; }
        public Transform BossDroppedStreetBlade { get; private set; }
        readonly Transform[] bossLegs = new Transform[2];

        public Transform ShoemakerRoot { get; private set; }
        public Transform YungeRoot { get; private set; }
        public Transform WaiterRoot { get; private set; }
        public Transform ParlorGuestsRoot { get; private set; }
        public Transform BailiffsRoot { get; private set; }

        // Dynamic props & collision gates
        public Transform StairGateOpenVisual { get; private set; }
        public Transform StairGateClosedVisual { get; private set; }
        public BoxCollider StairReturnSealCollider { get; private set; }
        public BoxCollider UpperFloorCeilingSealCollider { get; private set; }

        public Transform MainTableIntactRoot { get; private set; }
        public Transform MainTableOverturnedRoot { get; private set; }
        public Transform ScreenLeftIntact { get; private set; }
        public Transform ScreenLeftSmashed { get; private set; }
        public Transform ScreenRightIntact { get; private set; }
        public Transform ScreenRightSmashed { get; private set; }
        public Transform SideTableIntact { get; private set; }
        public Transform SideTableSmashed { get; private set; }

        public Transform Window2FIntactRoot { get; private set; }
        public Transform Window2FShatteredRoot { get; private set; }
        public Transform BrokenWindowCurtain { get; private set; }
        public Transform WineBannerCloth { get; private set; }

        public Transform AwningIntactRoot { get; private set; }
        public Transform AwningCollapsedRoot { get; private set; }
        public Transform OuterStairIntactLower { get; private set; }
        public Transform OuterStairBrokenLower { get; private set; }

        public Transform StreetBarriersOpenRoot { get; private set; }
        public Transform StreetBarriersClosedRoot { get; private set; }

        public Transform PetitionPaperProp { get; private set; }
        public Transform ConstableBadgeOnBench { get; private set; }
        public Transform ZishiBambooCurtain { get; private set; }
        public Transform ProjectileVisual { get; private set; }

        public Camera Camera => camera;
        public Shader ActiveShader => activeLitShader;
        public int ReusedOptionalAssetsCount { get; private set; }

        float heroWalkPhase;
        float windTime;

        public ShizilouWorld(Transform parent, ShizilouOptionalAssets optionalAssets = default)
        {
            root = parent;
            activeLitShader = ResolvePipelineShader();

            // Afternoon market lighting: hot west sun pressing down on gray-tile eaves + cool street shadow contrast
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.74f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.45f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.27f, 0.25f, 0.24f);

            sunLight = Child(root, "午后西晒主光", Vector3.zero).gameObject.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.color = new Color(1.00f, 0.91f, 0.76f);
            sunLight.intensity = 1.25f;
            sunLight.shadows = LightShadows.Soft;
            sunLight.transform.rotation = Quaternion.Euler(42f, 36f, 0f);

            parlorFillLight = Child(root, "二楼窗边漫射补光", new Vector3(0f, 5.4f, 6.2f)).gameObject.AddComponent<Light>();
            parlorFillLight.type = LightType.Point;
            parlorFillLight.range = 11.5f;
            parlorFillLight.intensity = 0.85f;
            parlorFillLight.color = new Color(1.00f, 0.88f, 0.72f);

            camera = Child(root, "狮子楼实机主镜头", new Vector3(-8.5f, 2.1f, -3.5f)).gameObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(168, 178, 186, 255);
            camera.orthographic = false;
            camera.fieldOfView = 62f;
            camera.nearClipPlane = 0.06f;
            camera.farClipPlane = 140f;

            BuildCrossroadAndStalls(optionalAssets);
            BuildLionTowerTwoStories(optionalAssets);
            BuildZishiStreetLandmark();
            BuildActorsAndProps(optionalAssets);

            // Final pass ensuring every renderer under root uses a valid pipeline shader (0 magenta guarantee)
            UpgradeRenderersInHierarchy(root);
        }

        public static Shader ResolvePipelineShader()
        {
            bool hasSrp = GraphicsSettings.currentRenderPipeline != null;
            if (hasSrp)
            {
                for (int i = 0; i < PreferredShaderOrder.Length; i++)
                {
                    var candidate = Shader.Find(PreferredShaderOrder[i]);
                    if (IsValidShader(candidate))
                        return candidate;
                }
            }
            else
            {
                var standard = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Color");
                if (IsValidShader(standard))
                    return standard;
            }
            return Shader.Find("Sprites/Default");
        }

        public static bool IsValidShader(Shader shader) =>
            shader != null &&
            shader.isSupported &&
            !string.Equals(shader.name, "Hidden/InternalErrorShader", StringComparison.Ordinal);

        Material GetMaterial(Color32 color, float smoothness = 0.14f, float metallic = 0.0f)
        {
            if (colorMaterials.TryGetValue(color, out var existing) && existing != null)
                return existing;

            var mat = new Material(activeLitShader)
            {
                name = $"Shizilou_{color.r:X2}{color.g:X2}{color.b:X2}",
                enableInstancing = true,
                color = color
            };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            colorMaterials[color] = mat;
            return mat;
        }

        public int UpgradeRenderersInHierarchy(Transform targetRoot)
        {
            if (!targetRoot || !IsValidShader(activeLitShader)) return 0;
            bool srpActive = GraphicsSettings.currentRenderPipeline != null;
            var cache = new Dictionary<Material, Material>();
            int upgraded = 0;

            foreach (var renderer in targetRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer) continue;
                var mats = renderer.sharedMaterials;
                bool modified = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null)
                    {
                        mats[i] = GetMaterial(PlasterWall);
                        modified = true;
                        upgraded++;
                        continue;
                    }

                    string sName = src.shader != null ? src.shader.name : string.Empty;
                    bool badShader = !IsValidShader(src.shader);
                    bool legacyInUrp = srpActive && !badShader &&
                        !sName.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal) &&
                        !sName.StartsWith("Unlit/", StringComparison.Ordinal) &&
                        !sName.StartsWith("Sprites/", StringComparison.Ordinal);

                    if (!badShader && !legacyInUrp) continue;

                    if (!cache.TryGetValue(src, out var replacement))
                    {
                        Color tint = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                                   : src.HasProperty("_Color") ? src.GetColor("_Color")
                                   : Color.white;
                        Texture tex = src.HasProperty("_BaseMap") && src.GetTexture("_BaseMap") != null
                            ? src.GetTexture("_BaseMap")
                            : (src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null);

                        replacement = new Material(activeLitShader)
                        {
                            name = src.name + "_ShizilouURP",
                            enableInstancing = true,
                            color = tint
                        };
                        if (replacement.HasProperty("_BaseColor")) replacement.SetColor("_BaseColor", tint);
                        if (replacement.HasProperty("_Color")) replacement.SetColor("_Color", tint);
                        if (tex != null)
                        {
                            replacement.mainTexture = tex;
                            if (replacement.HasProperty("_BaseMap")) replacement.SetTexture("_BaseMap", tex);
                            if (replacement.HasProperty("_MainTex")) replacement.SetTexture("_MainTex", tex);
                        }
                        if (replacement.HasProperty("_Smoothness")) replacement.SetFloat("_Smoothness", 0.16f);
                        if (replacement.HasProperty("_Glossiness")) replacement.SetFloat("_Glossiness", 0.16f);
                        convertedMaterials.Add(replacement);
                        cache[src] = replacement;
                    }

                    mats[i] = replacement;
                    modified = true;
                    upgraded++;
                }

                if (modified)
                    renderer.sharedMaterials = mats;
            }
            return upgraded;
        }

        void BuildCrossroadAndStalls(ShizilouOptionalAssets optionalAssets)
        {
            var streetGroup = Child(root, "阳谷十字街口 · SZ01_SZ04_SZ05", Vector3.zero);
            Block(streetGroup, "街区路基", MortarGround, new Vector3(0f, -0.18f, -1.5f), new Vector3(36f, 0.30f, 36f), withCollider: true);

            // Bluestone paving across the 14.0m x 9.5m crossroad arena and approach alleys
            for (int z = -7; z <= 5; z++)
            {
                for (int x = -9; x <= 9; x++)
                {
                    byte offset = (byte)(((x * 17 + z * 31) & 7) * 2);
                    var slabTint = new Color32((byte)(102 + offset), (byte)(105 + offset), (byte)(109 + offset), 255);
                    Block(streetGroup, "青石板", slabTint, new Vector3(x * 1.02f, -0.02f, z * 0.96f), new Vector3(0.98f, 0.05f, 0.92f));
                }
            }

            // Empty pancake stall across street (echoing Chapter 1 & Wu Da)
            var emptyCakeStall = Child(streetGroup, "空炊饼摊", new Vector3(-2.6f, 0f, -5.6f));
            Block(emptyCakeStall, "空担挑杆", AgedTimber, new Vector3(0f, 0.55f, 0f), new Vector3(1.55f, 0.07f, 0.08f));
            Block(emptyCakeStall, "空蒸笼座", BambooMat, new Vector3(-0.48f, 0.34f, 0f), new Vector3(0.56f, 0.52f, 0.56f), PrimitiveType.Cylinder);
            Block(emptyCakeStall, "空蒸笼盖", BambooMat, new Vector3(0.48f, 0.24f, 0f), new Vector3(0.56f, 0.36f, 0.56f), PrimitiveType.Cylinder);

            // SZ01A: East end shoemaker stall under eaves
            var shoeStall = Child(streetGroup, "东头补鞋摊 · SZ01A", new Vector3(7.15f, 0f, 2.05f));
            Block(shoeStall, "檐柱左", AgedTimber, new Vector3(-0.9f, 1.15f, -0.45f), new Vector3(0.11f, 2.3f, 0.11f));
            Block(shoeStall, "檐柱右", AgedTimber, new Vector3(0.9f, 1.15f, -0.45f), new Vector3(0.11f, 2.3f, 0.11f));
            Block(shoeStall, "遮阳布檐", ShoemakerCloth, new Vector3(0f, 2.28f, 0f), new Vector3(2.15f, 0.08f, 1.35f))
                .localRotation = Quaternion.Euler(8f, 0f, 0f);
            Block(shoeStall, "补鞋矮案", AgedTimber, new Vector3(-0.15f, 0.36f, -0.15f), new Vector3(1.25f, 0.08f, 0.54f));
            Block(shoeStall, "针线筐", BambooMat, new Vector3(0.32f, 0.46f, -0.12f), new Vector3(0.32f, 0.12f, 0.32f), PrimitiveType.Cylinder);
            Block(shoeStall, "鞋底", PlasterWall, new Vector3(-0.28f, 0.42f, -0.14f), new Vector3(0.24f, 0.03f, 0.11f));

            // SZ01B: Diagonal corner fruit basket where Yun Ge looks up at 2F window
            var yungeCorner = Child(streetGroup, "斜对角果篮 · SZ01B", new Vector3(4.15f, 0f, -3.70f));
            Block(yungeCorner, "竹果篮", BambooMat, new Vector3(-0.35f, 0.22f, 0.20f), new Vector3(0.46f, 0.38f, 0.46f), PrimitiveType.Cylinder);
            Block(yungeCorner, "街角箩筐", AgedTimber, new Vector3(0.38f, 0.28f, 0.32f), new Vector3(0.54f, 0.52f, 0.54f), PrimitiveType.Cylinder);

            // Background flanking market storefronts
            BuildStorefrontBackdrop(streetGroup, new Vector3(9.8f, 0f, -1.8f), new Vector3(4.2f, 3.3f, 8.6f), -90f);
            BuildStorefrontBackdrop(streetGroup, new Vector3(-10.6f, 0f, 2.2f), new Vector3(4.0f, 3.2f, 7.2f), 90f);

            // Optional Street.fbx visual detail enrichment (strictly read-only)
            if (optionalAssets.StreetModel != null)
            {
                if (TryAttachOptionalModel(streetGroup, optionalAssets.StreetModel, "阳谷街坊背景模型",
                    new Vector3(12.5f, 0f, -8.5f), new Vector3(8.5f, 5.2f, 8.5f), -90f))
                {
                    ReusedOptionalAssetsCount++;
                }
            }

            // SZ04 Street perimeter barriers: open during SZ01, closed at t=9s of Cutscene 2
            StreetBarriersOpenRoot = Child(streetGroup, "街边常态货担", Vector3.zero);
            Block(StreetBarriersOpenRoot, "路侧货担", AgedTimber, new Vector3(-7.4f, 0.52f, -3.2f), new Vector3(1.4f, 0.95f, 0.75f));
            Block(StreetBarriersOpenRoot, "路侧条凳", AgedTimber, new Vector3(6.9f, 0.28f, -2.8f), new Vector3(1.45f, 0.52f, 0.38f));

            StreetBarriersClosedRoot = Child(streetGroup, "决战合围货担条凳 · 高1.05m", Vector3.zero);
            Block(StreetBarriersClosedRoot, "翻倒货担西", AgedTimber, new Vector3(-7.05f, 0.53f, 0.4f), new Vector3(0.85f, 1.05f, 4.4f), withCollider: true);
            Block(StreetBarriersClosedRoot, "翻倒酒篓东", BambooMat, new Vector3(7.05f, 0.53f, 0.2f), new Vector3(0.85f, 1.05f, 4.4f), withCollider: true);
            Block(StreetBarriersClosedRoot, "合围条凳南", DarkTimber, new Vector3(0.0f, 0.52f, -4.85f), new Vector3(9.6f, 1.05f, 0.65f), withCollider: true);
            StreetBarriersClosedRoot.gameObject.SetActive(false);

            // SZ05 Overturned wooden bench for Wu Song's Constable Badge
            var badgeBench = Block(streetGroup, "街口翻倒条凳 · 置牌处", AgedTimber,
                ShizilouMap.BadgeBenchPos + new Vector3(0f, 0.28f, 0f), new Vector3(1.32f, 0.56f, 0.42f));
            badgeBench.localRotation = Quaternion.Euler(0f, 14f, 0f);
            ConstableBadgeOnBench = Block(streetGroup, "阳谷县都头腰牌", BrassBadge,
                ShizilouMap.BadgeBenchPos + new Vector3(0f, 0.58f, 0f), new Vector3(0.16f, 0.03f, 0.24f));
            ConstableBadgeOnBench.gameObject.SetActive(false);
        }

        void BuildLionTowerTwoStories(ShizilouOptionalAssets optionalAssets)
        {
            // Lion Tower footprint: width 10.0m (x in [-5.0, +5.0]), depth 8.5m (z in [4.75, 13.25])
            // 1F clear height 3.60m + slab 0.30m => 2F floor at +3.90m; 2F height 3.20m => top eaves at +7.10m
            var tower = Child(root, "狮子楼双层主楼 · SZ02_SZ03", Vector3.zero);

            // 1F Walls & Pillars
            Block(tower, "一楼后墙", PlasterWall, new Vector3(0f, 1.80f, 13.25f), new Vector3(10.0f, 3.60f, 0.24f), withCollider: true);
            Block(tower, "一楼西山墙", PlasterWall, new Vector3(-5.0f, 1.80f, 9.0f), new Vector3(0.24f, 3.60f, 8.50f), withCollider: true);
            Block(tower, "一楼东山墙", PlasterWall, new Vector3(5.0f, 1.80f, 9.0f), new Vector3(0.24f, 3.60f, 8.50f), withCollider: true);
            // 1F Front wall leaving 3.20m central doorway (x in [-1.60, +1.60])
            Block(tower, "一楼前墙西段", PlasterWall, new Vector3(-3.30f, 1.80f, 4.75f), new Vector3(3.40f, 3.60f, 0.22f), withCollider: true);
            Block(tower, "一楼前墙东段", PlasterWall, new Vector3(3.30f, 1.80f, 4.75f), new Vector3(3.40f, 3.60f, 0.22f), withCollider: true);
            Block(tower, "狮子楼门匾", DarkTimber, new Vector3(0f, 3.18f, 4.60f), new Vector3(2.40f, 0.56f, 0.14f));

            // 1F Lobby Counter & set-aside tables (3.20m clear central aisle)
            Block(tower, "一楼掌柜酒柜", AgedTimber, new Vector3(-3.20f, 0.52f, 8.40f), new Vector3(2.10f, 1.04f, 0.78f));
            Block(tower, "一楼酒坛堆", DarkTimber, new Vector3(-4.15f, 0.42f, 11.20f), new Vector3(0.70f, 0.84f, 0.70f), PrimitiveType.Cylinder);
            Block(tower, "一楼避让散桌", AgedTimber, new Vector3(-3.10f, 0.40f, 6.10f), new Vector3(1.10f, 0.78f, 1.10f));

            // 14-Step Wall Wooden Staircase along East wall (width 1.35m, x in [3.05, 4.40], z from 5.80 to 11.60, y from 0 to 3.90m)
            var stairs = Child(tower, "十四级靠墙窄木梯", Vector3.zero);
            const int stepCount = 14;
            for (int i = 0; i < stepCount; i++)
            {
                float frac = (i + 1) / (float)stepCount;
                float stepY = frac * ShizilouMap.UpperFloorY;
                float stepZ = Mathf.Lerp(ShizilouMap.StairFootZ, ShizilouMap.StairTopZ, (i + 0.5f) / stepCount);
                Block(stairs, $"木梯踏步_{i + 1:00}", AgedTimber,
                    new Vector3(3.72f, stepY - 0.08f, stepZ), new Vector3(1.35f, 0.16f, 0.44f));
            }
            Block(stairs, "半梯转台 · 1.4m", AgedTimber, new Vector3(3.72f, ShizilouMap.StairMidY - 0.08f, ShizilouMap.StairMidZ), new Vector3(1.40f, 0.16f, 1.40f));
            Block(stairs, "木梯扶手栏杆", DarkTimber, new Vector3(3.02f, 2.15f, 8.70f), new Vector3(0.09f, 0.12f, 6.10f))
                .localRotation = Quaternion.Euler(-34f, 0f, 0f);

            // 2F Floor Slab (thickness 0.30m => top at +3.90m, leaving stairwell cutout on East rear)
            Block(tower, "二楼主体楼板", AgedTimber, new Vector3(-0.95f, 3.75f, 9.00f), new Vector3(8.10f, 0.30f, 8.50f), withCollider: true);
            Block(tower, "二楼东前楼板", AgedTimber, new Vector3(4.05f, 3.75f, 5.40f), new Vector3(1.90f, 0.30f, 1.30f), withCollider: true);
            Block(tower, "二楼楼梯口落脚板", AgedTimber, new Vector3(4.05f, 3.75f, 12.35f), new Vector3(1.90f, 0.30f, 1.80f), withCollider: true);

            // Physical seal colliders activated when Phase 2 locks 2F
            var stairSealObj = new GameObject("一楼回梯封锁碰撞体");
            stairSealObj.transform.SetParent(tower, false);
            stairSealObj.transform.localPosition = new Vector3(0f, 1.80f, 4.75f);
            StairReturnSealCollider = stairSealObj.AddComponent<BoxCollider>();
            StairReturnSealCollider.size = new Vector3(3.40f, 3.60f, 0.45f);
            StairReturnSealCollider.enabled = false;

            var ceilingSealObj = new GameObject("二楼封顶防逆回碰撞层");
            ceilingSealObj.transform.SetParent(tower, false);
            ceilingSealObj.transform.localPosition = new Vector3(0f, 3.75f, 9.00f);
            UpperFloorCeilingSealCollider = ceilingSealObj.AddComponent<BoxCollider>();
            UpperFloorCeilingSealCollider.size = new Vector3(10.2f, 0.35f, 8.6f);
            UpperFloorCeilingSealCollider.enabled = false;

            // 2F Walls, Pillars & Two-Story Gray-Tile Overhanging Eaves (外挑 1.40m)
            Block(tower, "二楼后墙", PlasterWall, new Vector3(0f, 5.50f, 13.25f), new Vector3(10.0f, 3.20f, 0.22f), withCollider: true);
            Block(tower, "二楼西墙", PlasterWall, new Vector3(-5.0f, 5.50f, 9.00f), new Vector3(0.22f, 3.20f, 8.50f), withCollider: true);
            Block(tower, "二楼东墙", PlasterWall, new Vector3(5.0f, 5.50f, 9.00f), new Vector3(0.22f, 3.20f, 8.50f), withCollider: true);
            Block(tower, "二楼后巷死闩木门", DarkTimber, new Vector3(-3.60f, 5.05f, 13.12f), new Vector3(1.05f, 2.25f, 0.12f));

            // 2F Street-facing front wall with 3.20m wide Great Wooden Window (x in [-1.60, +1.60], sill height 0.85m)
            Block(tower, "二楼临街左壁", PlasterWall, new Vector3(-3.30f, 5.50f, 4.75f), new Vector3(3.40f, 3.20f, 0.20f), withCollider: true);
            Block(tower, "二楼临街右壁", PlasterWall, new Vector3(3.30f, 5.50f, 4.75f), new Vector3(3.40f, 3.20f, 0.20f), withCollider: true);
            Block(tower, "二楼临街窗槛 · 高0.85m", DarkTimber, new Vector3(0f, 4.325f, 4.75f), new Vector3(3.24f, 0.85f, 0.22f), withCollider: true);
            Block(tower, "二楼临街窗楣", DarkTimber, new Vector3(0f, 6.72f, 4.75f), new Vector3(3.30f, 0.76f, 0.22f));

            // Interior wooden columns framing the 7.5m x 6.5m parlor duel zone
            foreach (float px in new[] { -3.65f, 3.65f })
            foreach (float pz in new[] { 5.45f, 11.45f })
                Block(tower, "雅座立柱", DarkTimber, new Vector3(px, 5.50f, pz), new Vector3(0.24f, 3.20f, 0.24f));

            // Overhanging Gray-Tile Eaves (外挑 1.40m) + Wine Banner
            var waistEave = Block(tower, "一层灰瓦腰檐 · 外挑1.4m", GrayTile, new Vector3(0f, 3.92f, 4.00f), new Vector3(10.8f, 0.16f, 1.50f));
            waistEave.localRotation = Quaternion.Euler(14f, 0f, 0f);
            var topEave = Block(tower, "二层灰瓦挑檐 · 外挑1.4m", GrayTile, new Vector3(0f, 7.18f, 3.95f), new Vector3(11.2f, 0.20f, 1.65f));
            topEave.localRotation = Quaternion.Euler(16f, 0f, 0f);
            Block(tower, "二层正脊屋顶", GrayTile, new Vector3(0f, 7.55f, 9.00f), new Vector3(10.8f, 0.45f, 8.90f));

            Block(tower, "挑檐酒旗横竿", DarkTimber, new Vector3(-2.15f, 6.35f, 3.75f), new Vector3(0.08f, 0.08f, 1.85f));
            WineBannerCloth = Block(tower, "狮子楼挑檐酒旗", WineBannerRed, new Vector3(-2.15f, 5.55f, 3.05f), new Vector3(0.68f, 1.45f, 0.05f));

            // 2F Window Shutters: Intact (two open, two latched, blocking fall in P1) vs Shattered (broken lattice + swaying broken curtain)
            Window2FIntactRoot = Child(tower, "二楼支摘木窗 · 完好态", Vector3.zero);
            Block(Window2FIntactRoot, "左外扇", AgedTimber, new Vector3(-1.22f, 5.55f, 4.75f), new Vector3(0.76f, 1.60f, 0.08f));
            Block(Window2FIntactRoot, "右外扇", AgedTimber, new Vector3(1.22f, 5.55f, 4.75f), new Vector3(0.76f, 1.60f, 0.08f));
            Block(Window2FIntactRoot, "中支起窗扇左", AgedTimber, new Vector3(-0.42f, 6.18f, 4.22f), new Vector3(0.78f, 0.07f, 1.05f))
                .localRotation = Quaternion.Euler(-22f, 0f, 0f);
            Block(Window2FIntactRoot, "中支起窗扇右", AgedTimber, new Vector3(0.42f, 6.18f, 4.22f), new Vector3(0.78f, 0.07f, 1.05f))
                .localRotation = Quaternion.Euler(-22f, 0f, 0f);

            Window2FShatteredRoot = Child(tower, "二楼支摘木窗 · 撞裂破损态", Vector3.zero);
            Block(Window2FShatteredRoot, "残破左窗框", AgedTimber, new Vector3(-1.38f, 5.45f, 4.72f), new Vector3(0.38f, 1.35f, 0.08f))
                .localRotation = Quaternion.Euler(0f, 0f, 11f);
            Block(Window2FShatteredRoot, "崩断右窗棂", AgedTimber, new Vector3(1.32f, 5.20f, 4.66f), new Vector3(0.42f, 0.95f, 0.08f))
                .localRotation = Quaternion.Euler(14f, -18f, -16f);
            Block(Window2FShatteredRoot, "散落碎木屑", AgedTimber, new Vector3(0.18f, 0.04f, 2.95f), new Vector3(0.65f, 0.05f, 0.22f));
            BrokenWindowCurtain = Block(Window2FShatteredRoot, "破窗半截断竹帘", BambooMat,
                new Vector3(-0.55f, 5.82f, 4.68f), new Vector3(0.88f, 1.12f, 0.04f));
            Window2FShatteredRoot.gameObject.SetActive(false);

            // Staircase 2F Wooden Gate (高 1.20m): Open before 22s of Cutscene 1, Closed & Locked after 22s
            StairGateOpenVisual = Child(tower, "楼梯口木栅 · 敞开态", ShizilouMap.StairGate2FPos);
            Block(StairGateOpenVisual, "敞开木栅扇", AgedTimber, new Vector3(0.62f, 0.60f, 0.45f), new Vector3(0.10f, 1.20f, 1.25f));

            StairGateClosedVisual = Child(tower, "楼梯口木栅 · 闭合封路态", ShizilouMap.StairGate2FPos);
            Block(StairGateClosedVisual, "闭合木栅门 · 高1.2m", DarkTimber, new Vector3(0f, 0.60f, 0f), new Vector3(1.38f, 1.20f, 0.12f), withCollider: true);
            StairGateClosedVisual.gameObject.SetActive(false);

            // 2F Main Wine Table (1.8m x 0.9m x 0.78m) + Hot Wine Pot & Two White Porcelain Cups
            MainTableIntactRoot = Child(tower, "二楼临街主酒案 · 完好态", ShizilouMap.MainTableIntactPos);
            Block(MainTableIntactRoot, "主酒案桌面", AgedTimber, new Vector3(0f, 0.75f, 0f), new Vector3(1.80f, 0.08f, 0.90f));
            Block(MainTableIntactRoot, "左桌腿", DarkTimber, new Vector3(-0.74f, 0.36f, 0f), new Vector3(0.12f, 0.72f, 0.76f));
            Block(MainTableIntactRoot, "右桌腿", DarkTimber, new Vector3(0.74f, 0.36f, 0f), new Vector3(0.12f, 0.72f, 0.76f));
            Block(MainTableIntactRoot, "热酒瓷壶", PorcelainWhite, new Vector3(0.12f, 0.89f, -0.06f), new Vector3(0.18f, 0.20f, 0.18f), PrimitiveType.Cylinder);
            Block(MainTableIntactRoot, "白瓷酒盏一", PorcelainWhite, new Vector3(-0.24f, 0.83f, -0.18f), new Vector3(0.11f, 0.07f, 0.11f), PrimitiveType.Cylinder);
            Block(MainTableIntactRoot, "白瓷酒盏二", PorcelainWhite, new Vector3(0.36f, 0.83f, 0.16f), new Vector3(0.11f, 0.07f, 0.11f), PrimitiveType.Cylinder);
            if (optionalAssets.BowlModel != null &&
                TryAttachOptionalModel(MainTableIntactRoot, optionalAssets.BowlModel, "席间瓷碗模型",
                    new Vector3(-0.48f, 0.79f, 0.12f), new Vector3(0.22f, 0.11f, 0.22f), 0f))
            {
                ReusedOptionalAssetsCount++;
            }

            MainTableOverturnedRoot = Child(tower, "二楼临街主酒案 · 掀翻态", ShizilouMap.MainTableOverturnedPos);
            var flippedTop = Block(MainTableOverturnedRoot, "掀翻酒案面", AgedTimber, Vector3.zero, new Vector3(1.80f, 0.09f, 0.90f), withCollider: true);
            flippedTop.localRotation = Quaternion.Euler(78f, 24f, -12f);
            Block(MainTableOverturnedRoot, "碎裂酒壶残片", PorcelainWhite, new Vector3(0.45f, -0.38f, -0.35f), new Vector3(0.15f, 0.06f, 0.15f));
            Block(MainTableOverturnedRoot, "滚落酒盏", PorcelainWhite, new Vector3(0.72f, -0.39f, 0.22f), new Vector3(0.10f, 0.06f, 0.10f), PrimitiveType.Cylinder);
            MainTableOverturnedRoot.gameObject.SetActive(false);

            // 2F Two Wooden Screens (1.8m x 1.9m) & Side Wine Table (1.4m x 0.8m) + Stools/Jars
            BuildDestructibleScreen(tower, "左木屏风", ShizilouMap.ScreenLeft2FPos, 16f, out var slIntact, out var slSmashed);
            ScreenLeftIntact = slIntact;
            ScreenLeftSmashed = slSmashed;

            BuildDestructibleScreen(tower, "右木屏风", ShizilouMap.ScreenRight2FPos, -18f, out var srIntact, out var srSmashed);
            ScreenRightIntact = srIntact;
            ScreenRightSmashed = srSmashed;

            SideTableIntact = Child(tower, "二楼副酒案 · 完好", ShizilouMap.SideTable2FPos);
            Block(SideTableIntact, "副案面", AgedTimber, new Vector3(0f, 0.74f, 0f), new Vector3(1.40f, 0.08f, 0.80f));
            Block(SideTableIntact, "副案脚", DarkTimber, new Vector3(0f, 0.36f, 0f), new Vector3(1.18f, 0.72f, 0.62f));

            SideTableSmashed = Child(tower, "二楼副酒案 · 碎裂", ShizilouMap.SideTable2FPos);
            Block(SideTableSmashed, "碎案板左", AgedTimber, new Vector3(-0.32f, 0.12f, 0.05f), new Vector3(0.72f, 0.07f, 0.55f))
                .localRotation = Quaternion.Euler(12f, 18f, -16f);
            Block(SideTableSmashed, "碎案板右", DarkTimber, new Vector3(0.35f, 0.09f, -0.08f), new Vector3(0.68f, 0.07f, 0.48f))
                .localRotation = Quaternion.Euler(-8f, -22f, 14f);
            SideTableSmashed.gameObject.SetActive(false);

            Block(tower, "雅座圆坐墩", AgedTimber, new Vector3(1.45f, 4.12f, 6.85f), new Vector3(0.38f, 0.44f, 0.38f), PrimitiveType.Cylinder);
            Block(tower, "墙角小酒坛", DarkTimber, new Vector3(-3.15f, 4.18f, 9.60f), new Vector3(0.42f, 0.56f, 0.42f), PrimitiveType.Cylinder);

            // Downstairs Bamboo-Wood Awning (+2.10m, overhang 1.60m) & Outer Stair Landing (+1.80m)
            AwningIntactRoot = Child(tower, "楼下竹木雨棚 · 完好态(+2.10m)", new Vector3(0.15f, ShizilouMap.AwningY, 3.95f));
            Block(AwningIntactRoot, "雨棚竹席面", BambooMat, Vector3.zero, new Vector3(3.60f, 0.08f, 1.60f))
                .localRotation = Quaternion.Euler(10f, 0f, 0f);
            Block(AwningIntactRoot, "雨棚斜撑左", AgedTimber, new Vector3(-1.55f, -0.45f, 0.35f), new Vector3(0.10f, 1.10f, 0.10f));
            Block(AwningIntactRoot, "雨棚斜撑右", AgedTimber, new Vector3(1.55f, -0.45f, 0.35f), new Vector3(0.10f, 1.10f, 0.10f));

            AwningCollapsedRoot = Child(tower, "楼下竹木雨棚 · 压塌缓冲态", new Vector3(0.15f, ShizilouMap.AwningY, 3.95f));
            Block(AwningCollapsedRoot, "半塌竹席左", BambooMat, new Vector3(-0.75f, -0.32f, -0.15f), new Vector3(1.75f, 0.07f, 1.45f))
                .localRotation = Quaternion.Euler(36f, -8f, -18f);
            Block(AwningCollapsedRoot, "残存半幅竹席", BambooMat, new Vector3(0.95f, -0.05f, 0.05f), new Vector3(1.45f, 0.07f, 1.40f))
                .localRotation = Quaternion.Euler(14f, 0f, 6f);
            AwningCollapsedRoot.gameObject.SetActive(false);

            // Outer stair landing (+1.80m) & lower flight (broken after P2 transition so unclimbable)
            Block(tower, "外梯缓冲转台(+1.80m)", AgedTimber, ShizilouMap.OuterStairBufferPos, new Vector3(1.30f, 0.12f, 1.15f));
            OuterStairIntactLower = Block(tower, "外梯下段木梯 · 原态", AgedTimber, new Vector3(2.45f, 0.90f, 3.35f), new Vector3(0.85f, 0.14f, 2.20f));
            OuterStairIntactLower.localRotation = Quaternion.Euler(38f, 90f, 0f);
            OuterStairBrokenLower = Block(tower, "外梯下段木梯 · 折损禁爬态", DarkTimber, new Vector3(2.55f, 0.16f, 3.35f), new Vector3(1.35f, 0.14f, 0.75f));
            OuterStairBrokenLower.localRotation = Quaternion.Euler(8f, 16f, -12f);
            OuterStairBrokenLower.gameObject.SetActive(false);
        }

        void BuildDestructibleScreen(Transform parent, string label, Vector3 pos, float yaw,
            out Transform intact, out Transform smashed)
        {
            intact = Child(parent, label + "_完好", pos);
            intact.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Block(intact, "屏风木框", DarkTimber, new Vector3(0f, 0.95f, 0f), new Vector3(1.80f, 1.90f, 0.10f));
            Block(intact, "屏风绢芯", PetitionPaperTint, new Vector3(0f, 1.02f, 0f), new Vector3(1.56f, 1.52f, 0.12f));

            smashed = Child(parent, label + "_击碎", pos);
            smashed.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Block(smashed, "屏风断框左", DarkTimber, new Vector3(-0.48f, 0.14f, 0.12f), new Vector3(0.85f, 0.10f, 0.65f))
                .localRotation = Quaternion.Euler(6f, 24f, -10f);
            Block(smashed, "屏风裂绢右", PetitionPaperTint, new Vector3(0.38f, 0.08f, -0.15f), new Vector3(0.75f, 0.05f, 0.58f));
            smashed.gameObject.SetActive(false);
        }

        void BuildStorefrontBackdrop(Transform parent, Vector3 pos, Vector3 size, float yaw)
        {
            var house = Child(parent, "市井邻铺灰瓦楼", pos);
            house.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Block(house, "铺面墙体", PlasterWall, new Vector3(0f, size.y * 0.5f, 0f), size);
            var eave = Block(house, "灰瓦屋檐", GrayTile, new Vector3(0f, size.y + 0.18f, -size.z * 0.1f),
                new Vector3(size.x + 0.6f, 0.22f, size.z + 0.7f));
            eave.localRotation = Quaternion.Euler(12f, 0f, 0f);
        }

        void BuildZishiStreetLandmark()
        {
            // Sightline corridor down the lower-right diagonal from Lion Tower 2F open window:
            // Wu house 2F gray-tile & old bamboo curtain + 1F empty doorframe with high & low old nail marks
            var zishi = Child(root, "远景紫石街弯口 · 武家二楼旧竹帘地标", new Vector3(-11.50f, 0f, -13.50f));
            zishi.localRotation = Quaternion.Euler(0f, 34f, 0f);

            Block(zishi, "武家小楼墙身", PlasterWall, new Vector3(0f, 2.65f, 0f), new Vector3(4.60f, 5.30f, 3.80f));
            var roof = Block(zishi, "武家灰瓦屋檐", GrayTile, new Vector3(0f, 5.45f, 0.25f), new Vector3(5.20f, 0.22f, 4.40f));
            roof.localRotation = Quaternion.Euler(15f, 0f, 0f);

            // 2F Old Bamboo Curtain
            Block(zishi, "二楼木窗框", DarkTimber, new Vector3(0f, 3.95f, 1.92f), new Vector3(1.55f, 1.35f, 0.12f));
            ZishiBambooCurtain = Block(zishi, "武家二楼旧竹帘", BambooMat, new Vector3(0f, 3.95f, 1.98f), new Vector3(1.36f, 1.18f, 0.05f));

            // 1F Doorframe with high & low old nail marks (echoing 《留门》)
            Block(zishi, "一楼旧门框左", DarkTimber, new Vector3(-0.58f, 1.15f, 1.93f), new Vector3(0.14f, 2.30f, 0.14f));
            Block(zishi, "一楼旧门框右", DarkTimber, new Vector3(0.58f, 1.15f, 1.93f), new Vector3(0.14f, 2.30f, 0.14f));
            Block(zishi, "一楼门楣", DarkTimber, new Vector3(0f, 2.32f, 1.93f), new Vector3(1.32f, 0.14f, 0.16f));
            Block(zishi, "高处旧钉眼", BailiffCloth, new Vector3(0.56f, 1.72f, 2.01f), new Vector3(0.05f, 0.05f, 0.03f));
            Block(zishi, "低处旧钉眼", BailiffCloth, new Vector3(0.56f, 1.32f, 2.01f), new Vector3(0.05f, 0.05f, 0.03f));
        }

        void BuildActorsAndProps(ShizilouOptionalAssets optionalAssets)
        {
            // Wu Song (Hero)
            HeroRoot = BuildHumanoid(root, "武松", ShizilouMap.SpawnCrossroad, HeroCoat, 1.06f,
                out var hRightArm, out var hLeftArm, heroLegs);
            HeroRightArm = hRightArm;
            HeroLeftArm = hLeftArm;

            if (optionalAssets.WuSongModel != null &&
                TryAttachOptionalModel(HeroRoot, optionalAssets.WuSongModel, "武松视觉网格",
                    Vector3.zero, new Vector3(0.95f, 1.78f, 0.95f), 0f))
            {
                ReusedOptionalAssetsCount++;
            }

            // Wu Song Short Blade (drawn in right hand vs sheathed on waist) + Old Bracers + Cangue
            HeroShortBladeHand = Block(HeroRightArm, "武松手持短刀", SteelBlade, new Vector3(0.04f, -0.34f, 0.34f), new Vector3(0.05f, 0.08f, 0.62f));
            if (optionalAssets.ShortDaoModel != null &&
                TryAttachOptionalModel(HeroShortBladeHand, optionalAssets.ShortDaoModel, "短刀模型",
                    Vector3.zero, new Vector3(0.18f, 0.22f, 0.68f), 0f))
            {
                ReusedOptionalAssetsCount++;
            }
            HeroShortBladeHand.gameObject.SetActive(false);

            HeroShortBladeSheath = Block(HeroRoot, "腰间短刀鞘", DarkTimber, new Vector3(-0.28f, 0.96f, -0.04f), new Vector3(0.07f, 0.10f, 0.58f));
            HeroShortBladeSheath.localRotation = Quaternion.Euler(18f, 0f, 0f);

            Block(HeroRightArm, "旧护腕右", DarkTimber, new Vector3(0f, -0.18f, 0.04f), new Vector3(0.16f, 0.18f, 0.16f));
            Block(HeroLeftArm, "旧护腕左", DarkTimber, new Vector3(0f, -0.18f, 0.04f), new Vector3(0.16f, 0.18f, 0.16f));
            if (optionalAssets.BracerModel != null &&
                TryAttachOptionalModel(HeroRightArm, optionalAssets.BracerModel, "护腕模型",
                    new Vector3(0f, -0.18f, 0.04f), new Vector3(0.20f, 0.20f, 0.20f), 0f))
            {
                ReusedOptionalAssetsCount++;
            }

            HeroCangue = Child(HeroRoot, "阳谷县衙木枷", new Vector3(0f, 1.24f, 0.22f));
            Block(HeroCangue, "木枷左扇", AgedTimber, new Vector3(-0.20f, 0f, 0f), new Vector3(0.38f, 0.09f, 0.68f));
            Block(HeroCangue, "木枷右扇", AgedTimber, new Vector3(0.20f, 0f, 0f), new Vector3(0.38f, 0.09f, 0.68f));
            Block(HeroCangue, "木枷铁销", SteelBlade, new Vector3(0f, 0.06f, 0.24f), new Vector3(0.06f, 0.12f, 0.06f));
            HeroCangue.gameObject.SetActive(false);

            // Ximen Qing (Boss)
            BossRoot = BuildHumanoid(root, "西门庆", ShizilouMap.Boss2FDuelStart, BossSilk, 1.04f,
                out var bRightArm, out var bLeftArm, bossLegs);
            BossRightArm = bRightArm;
            BossLeftArm = bLeftArm;

            BossTwinBladeRight = Block(BossRightArm, "护手双刃右", SteelBlade, new Vector3(0.03f, -0.32f, 0.32f), new Vector3(0.05f, 0.08f, 0.56f));
            BossTwinBladeLeft = Block(BossLeftArm, "护手双刃左", SteelBlade, new Vector3(-0.03f, -0.32f, 0.32f), new Vector3(0.05f, 0.08f, 0.56f));
            BossTwinBladeRight.gameObject.SetActive(false);
            BossTwinBladeLeft.gameObject.SetActive(false);

            BossFinisherRedDot = Block(BossRoot, "破防处决红点", CrimsonDanger, new Vector3(0f, 1.22f, 0.26f),
                new Vector3(0.24f, 0.24f, 0.24f), PrimitiveType.Sphere);
            BossFinisherRedDot.gameObject.SetActive(false);

            BossDroppedStreetBlade = Block(root, "街面崩口短双刃", SteelBlade,
                ShizilouMap.BossStreetDuelStart + new Vector3(0.45f, 0.03f, 0.35f), new Vector3(0.06f, 0.03f, 0.56f));
            BossDroppedStreetBlade.localRotation = Quaternion.Euler(0f, 37f, 0f);
            BossDroppedStreetBlade.gameObject.SetActive(false);

            // Supporting NPCs
            ShoemakerRoot = BuildHumanoid(root, "补鞋匠", ShizilouMap.ShoemakerNpcPos, ShoemakerCloth, 0.96f, out _, out _, null);
            ShoemakerRoot.rotation = Quaternion.Euler(0f, -110f, 0f);

            YungeRoot = BuildHumanoid(root, "郓哥", ShizilouMap.YungeNpcPos, YungeCloth, 0.86f, out _, out _, null);
            YungeRoot.rotation = Quaternion.Euler(-12f, -28f, 0f);

            WaiterRoot = BuildHumanoid(root, "狮子楼酒保", ShizilouMap.WaiterNpcPos, WaiterCloth, 0.98f, out _, out _, null);
            WaiterRoot.rotation = Quaternion.Euler(0f, 145f, 0f);

            ParlorGuestsRoot = Child(root, "二楼同席酒客", Vector3.zero);
            var guestA = BuildHumanoid(ParlorGuestsRoot, "同席酒客甲", new Vector3(-1.15f, ShizilouMap.UpperFloorY, 6.45f), ShoemakerCloth, 0.96f, out _, out _, null);
            guestA.rotation = Quaternion.Euler(0f, 90f, 0f);
            var guestB = BuildHumanoid(ParlorGuestsRoot, "同席酒客乙", new Vector3(1.15f, ShizilouMap.UpperFloorY, 6.45f), WaiterCloth, 0.96f, out _, out _, null);
            guestB.rotation = Quaternion.Euler(0f, -90f, 0f);

            BailiffsRoot = Child(root, "县衙持枷差役组 · SZ05", ShizilouMap.BailiffGroupPos);
            for (int i = 0; i < 3; i++)
            {
                var bailiff = BuildHumanoid(BailiffsRoot, $"县衙差役_{i + 1}",
                    new Vector3(-0.35f * i, 0f, (i - 1) * 0.72f), BailiffCloth, 1.0f, out _, out _, null);
                bailiff.localRotation = Quaternion.Euler(0f, 90f, 0f);
            }
            BailiffsRoot.gameObject.SetActive(false);

            // Petition Paper Prop (退回的状纸)
            PetitionPaperProp = Block(root, "退回状纸", PetitionPaperTint,
                ShizilouMap.MainTableIntactPos + new Vector3(0.45f, 0.80f, 0.25f), new Vector3(0.28f, 0.015f, 0.21f));
            PetitionPaperProp.gameObject.SetActive(false);

            // Active sleeve-dart / thrown wine cup visual
            ProjectileVisual = Block(root, "袖箭或酒盏暗器", PorcelainWhite, Vector3.zero, new Vector3(0.14f, 0.08f, 0.26f));
            ProjectileVisual.gameObject.SetActive(false);
        }

        Transform BuildHumanoid(Transform parent, string actorName, Vector3 position, Color32 coatColor, float scale,
            out Transform rightArmPivot, out Transform leftArmPivot, Transform[] legPivots)
        {
            var actor = Child(parent, actorName, position);
            actor.localScale = Vector3.one * scale;

            Block(actor, "下摆", coatColor, new Vector3(0f, 0.68f, 0f), new Vector3(0.48f, 0.42f, 0.34f), PrimitiveType.Cylinder);
            Block(actor, "躯干", coatColor, new Vector3(0f, 1.14f, 0f), new Vector3(0.54f, 0.58f, 0.36f));
            Block(actor, "腰封", DarkTimber, new Vector3(0f, 0.96f, 0f), new Vector3(0.50f, 0.07f, 0.38f));
            Block(actor, "头颅", SkinTone, new Vector3(0f, 1.58f, 0.02f), new Vector3(0.30f, 0.34f, 0.30f), PrimitiveType.Sphere);
            Block(actor, "发髻", BailiffCloth, new Vector3(0f, 1.78f, -0.05f), new Vector3(0.16f, 0.15f, 0.16f), PrimitiveType.Sphere);

            leftArmPivot = Child(actor, "左臂轴", new Vector3(-0.32f, 1.32f, 0f));
            Block(leftArmPivot, "左袖臂", coatColor, new Vector3(0f, -0.22f, 0.04f), new Vector3(0.17f, 0.46f, 0.17f));

            rightArmPivot = Child(actor, "右臂轴", new Vector3(0.32f, 1.32f, 0f));
            Block(rightArmPivot, "右袖臂", coatColor, new Vector3(0f, -0.22f, 0.04f), new Vector3(0.17f, 0.46f, 0.17f));

            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                var leg = Child(actor, side < 0 ? "左腿轴" : "右腿轴", new Vector3(0.13f * side, 0.52f, 0f));
                Block(leg, "小腿", BailiffCloth, new Vector3(0f, -0.22f, 0f), new Vector3(0.16f, 0.42f, 0.16f));
                Block(leg, "皂靴", DarkTimber, new Vector3(0f, -0.46f, 0.05f), new Vector3(0.18f, 0.11f, 0.28f));
                if (legPivots != null && i < legPivots.Length)
                    legPivots[i] = leg;
            }
            return actor;
        }

        bool TryAttachOptionalModel(Transform parent, GameObject sourcePrefab, string name, Vector3 localPos, Vector3 targetSize, float yaw)
        {
            if (!sourcePrefab) return false;
            var holder = Child(parent, name, Vector3.zero);
            var instance = UnityEngine.Object.Instantiate(sourcePrefab, holder, false);
            instance.transform.localPosition = Vector3.zero;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);

            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                DestroySafe(holder.gameObject);
                return false;
            }

            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            float scale = Mathf.Min(
                targetSize.x / Mathf.Max(0.01f, bounds.size.x),
                targetSize.y / Mathf.Max(0.01f, bounds.size.y),
                targetSize.z / Mathf.Max(0.01f, bounds.size.z));

            holder.localScale = Vector3.one * scale;
            holder.localPosition = localPos;
            UpgradeRenderersInHierarchy(holder);
            return true;
        }

        /// <summary>
        /// Deterministically syncs all 3D world props, collision gates, weapons, and actor stances
        /// to the session's authoritative state (guaranteeing 100% identical world state after play or skip).
        /// </summary>
        public void ApplySessionState(ShizilouSession session, ShizilouGrayboxCombat grayboxCombat = null)
        {
            if (session == null) return;

            // Shoemaker only hails/stands out prominently on delivered-cake branch, still visibly working at bench
            if (WaiterRoot)
            {
                bool waiterSteppedBack = session.HasFlag("flag.lobby_entered");
                WaiterRoot.position = ShizilouMap.WaiterNpcPos + (waiterSteppedBack ? new Vector3(-0.65f, 0f, 0.35f) : Vector3.zero);
            }

            bool tableOverturned = session.MainTableState == "overturned";
            if (MainTableIntactRoot) MainTableIntactRoot.gameObject.SetActive(!tableOverturned);
            if (MainTableOverturnedRoot) MainTableOverturnedRoot.gameObject.SetActive(tableOverturned);
            if (ParlorGuestsRoot) ParlorGuestsRoot.gameObject.SetActive(!tableOverturned);

            bool gateClosed = session.StairGateState == "closed_locked" || session.UpperFloorLocked;
            if (StairGateOpenVisual) StairGateOpenVisual.gameObject.SetActive(!gateClosed);
            if (StairGateClosedVisual) StairGateClosedVisual.gameObject.SetActive(gateClosed);

            bool windowShattered = session.WindowFrameState == "shattered";
            if (Window2FIntactRoot) Window2FIntactRoot.gameObject.SetActive(!windowShattered);
            if (Window2FShatteredRoot) Window2FShatteredRoot.gameObject.SetActive(windowShattered);

            bool awningCollapsed = session.AwningMatState == "collapsed";
            if (AwningIntactRoot) AwningIntactRoot.gameObject.SetActive(!awningCollapsed);
            if (AwningCollapsedRoot) AwningCollapsedRoot.gameObject.SetActive(awningCollapsed);

            bool upperSealed = session.UpperFloorLocked;
            if (StairReturnSealCollider) StairReturnSealCollider.enabled = upperSealed;
            if (UpperFloorCeilingSealCollider) UpperFloorCeilingSealCollider.enabled = upperSealed;
            if (OuterStairIntactLower) OuterStairIntactLower.gameObject.SetActive(!upperSealed);
            if (OuterStairBrokenLower) OuterStairBrokenLower.gameObject.SetActive(upperSealed);

            bool barriersClosed = session.StreetBarriersState == "closed";
            if (StreetBarriersOpenRoot) StreetBarriersOpenRoot.gameObject.SetActive(!barriersClosed);
            if (StreetBarriersClosedRoot) StreetBarriersClosedRoot.gameObject.SetActive(barriersClosed);

            // Destructible 2F screens & side table
            bool leftIntact = grayboxCombat == null || grayboxCombat.IsLeftScreenIntact;
            bool rightIntact = grayboxCombat == null || grayboxCombat.IsRightScreenIntact;
            bool sideIntact = grayboxCombat == null || grayboxCombat.IsSideTableIntact;
            if (ScreenLeftIntact) ScreenLeftIntact.gameObject.SetActive(leftIntact);
            if (ScreenLeftSmashed) ScreenLeftSmashed.gameObject.SetActive(!leftIntact);
            if (ScreenRightIntact) ScreenRightIntact.gameObject.SetActive(rightIntact);
            if (ScreenRightSmashed) ScreenRightSmashed.gameObject.SetActive(!rightIntact);
            if (SideTableIntact) SideTableIntact.gameObject.SetActive(sideIntact);
            if (SideTableSmashed) SideTableSmashed.gameObject.SetActive(!sideIntact);

            // Weapons, petition paper, badge & cangue
            bool heroDrawn = session.HeroWeaponState == "short_blade_drawn";
            if (HeroShortBladeHand) HeroShortBladeHand.gameObject.SetActive(heroDrawn);
            if (HeroCangue) HeroCangue.gameObject.SetActive(session.CangueLocked);

            bool bossArmed = (session.BossWeaponState == "twin_blades_drawn" || session.BossWeaponState == "twin_blades_true_stance")
                             && !session.HasFlag("flag.cutscene_ending_done");
            if (BossTwinBladeRight) BossTwinBladeRight.gameObject.SetActive(bossArmed);
            if (BossTwinBladeLeft) BossTwinBladeLeft.gameObject.SetActive(bossArmed);

            if (PetitionPaperProp)
            {
                if (session.PetitionPaperState == "on_2f_floor")
                {
                    PetitionPaperProp.gameObject.SetActive(true);
                    PetitionPaperProp.position = new Vector3(0.42f, ShizilouMap.UpperFloorY + 0.02f, 5.25f);
                }
                else
                {
                    PetitionPaperProp.gameObject.SetActive(false);
                }
            }

            if (ConstableBadgeOnBench)
                ConstableBadgeOnBench.gameObject.SetActive(session.OfficerBadgeState == "placed_on_bench");

            bool endingDone = session.HasFlag("flag.cutscene_ending_done");
            if (BailiffsRoot) BailiffsRoot.gameObject.SetActive(endingDone);
            if (BossDroppedStreetBlade) BossDroppedStreetBlade.gameObject.SetActive(endingDone);

            if (endingDone)
            {
                HeroRoot.SetPositionAndRotation(ShizilouMap.HeroCangueEndPos, Quaternion.Euler(0f, -90f, 0f));
                BossRoot.SetPositionAndRotation(ShizilouMap.BossStreetDuelStart, Quaternion.Euler(86f, 0f, 0f));
                if (BossFinisherRedDot) BossFinisherRedDot.gameObject.SetActive(false);
                if (ProjectileVisual) ProjectileVisual.gameObject.SetActive(false);
            }
        }

        public void TrackExploration(Vector3 heroPos, Vector3 planarVelocity, float deltaTime, bool snapCamera)
        {
            TickAmbientMicroDynamics(deltaTime);

            HeroRoot.position = heroPos;
            if (planarVelocity.sqrMagnitude > 0.001f)
            {
                var look = new Vector3(planarVelocity.x, 0f, planarVelocity.z);
                HeroRoot.rotation = Quaternion.Slerp(HeroRoot.rotation, Quaternion.LookRotation(look.normalized, Vector3.up),
                    Mathf.Clamp01(deltaTime * 14f));
                heroWalkPhase += planarVelocity.magnitude * deltaTime * 2.4f;
            }

            float swing = planarVelocity.sqrMagnitude > 0.001f ? Mathf.Sin(heroWalkPhase) * 24f : 0f;
            if (heroLegs[0]) heroLegs[0].localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (heroLegs[1]) heroLegs[1].localRotation = Quaternion.Euler(-swing, 0f, 0f);
            HeroRightArm.localRotation = Quaternion.Euler(-swing * 0.5f, 0f, 0f);
            HeroLeftArm.localRotation = Quaternion.Euler(swing * 0.5f, 0f, 0f);

            // Third-person follow camera; narrows FOV 62 -> 56 as Wu Song climbs the 14-step narrow staircase
            float targetFov = ShizilouMap.SampleExplorationFov(heroPos);
            camera.fieldOfView = snapCamera ? targetFov : Mathf.Lerp(camera.fieldOfView, targetFov, Mathf.Clamp01(deltaTime * 8f));

            Vector3 camOffset = ShizilouMap.IsOnStairRamp(heroPos)
                ? new Vector3(-1.35f, 2.05f, -2.65f)
                : new Vector3(0.45f, 2.35f, -3.85f);
            Vector3 desiredEye = heroPos + camOffset;
            Vector3 lookTarget = heroPos + new Vector3(0f, 1.38f, 0.85f);

            camera.transform.position = snapCamera
                ? desiredEye
                : Vector3.Lerp(camera.transform.position, desiredEye, 1f - Mathf.Exp(-deltaTime * 10f));
            var desiredRot = Quaternion.LookRotation((lookTarget - camera.transform.position).normalized, Vector3.up);
            camera.transform.rotation = snapCamera
                ? desiredRot
                : Quaternion.Slerp(camera.transform.rotation, desiredRot, 1f - Mathf.Exp(-deltaTime * 12f));
        }

        public void TrackCombat(in ShizilouCombatHudSnapshot snap, float deltaTime, bool snapCamera)
        {
            TickAmbientMicroDynamics(deltaTime);

            HeroRoot.SetPositionAndRotation(snap.HeroPosition, snap.HeroRotation);
            bool heroHasBlade = snap.WeaponStance == ShizilouWeaponStance.ShortBlade;
            if (HeroShortBladeHand) HeroShortBladeHand.gameObject.SetActive(heroHasBlade);

            HeroRightArm.localRotation = Quaternion.Euler(heroHasBlade ? -34f : -52f, 0f, 0f);
            HeroLeftArm.localRotation = Quaternion.Euler(snap.ParryCounterReady ? -68f : -28f, 0f, 0f);

            if (snap.Stage == ShizilouCombatStage.FinisherWindow)
            {
                // Ximen Qing drops to one knee with exposed red finisher point
                BossRoot.SetPositionAndRotation(snap.BossPosition + Vector3.down * 0.28f, snap.BossRotation * Quaternion.Euler(16f, 0f, 0f));
                if (BossFinisherRedDot) BossFinisherRedDot.gameObject.SetActive(true);
            }
            else
            {
                BossRoot.SetPositionAndRotation(snap.BossPosition, snap.BossRotation);
                if (BossFinisherRedDot) BossFinisherRedDot.gameObject.SetActive(false);
            }

            if (BossTwinBladeRight) BossTwinBladeRight.gameObject.SetActive(true);
            if (BossTwinBladeLeft) BossTwinBladeLeft.gameObject.SetActive(true);
            float bossArmPitch = snap.BossCue == ShizilouBossCue.ParryGoldWindow ? -75f
                               : snap.BossCue == ShizilouBossCue.UnblockableDangerThrust ? -88f
                               : -36f;
            BossRightArm.localRotation = Quaternion.Euler(bossArmPitch, 0f, -12f);
            BossLeftArm.localRotation = Quaternion.Euler(bossArmPitch, 0f, 12f);

            if (ProjectileVisual)
            {
                ProjectileVisual.gameObject.SetActive(snap.ActiveProjectileInFlight);
                if (snap.ActiveProjectileInFlight)
                    ProjectileVisual.position = snap.ActiveProjectilePosition;
            }

            ApplyOverShoulderLockCamera(snap.HeroPosition, snap.BossPosition,
                upperFloor: snap.Stage == ShizilouCombatStage.Phase1UpperFloor, deltaTime, snapCamera);
        }

        public void ApplyOverShoulderLockCamera(Vector3 heroPos, Vector3 bossPos, bool upperFloor, float deltaTime, bool snapImmediate)
        {
            Vector3 toBoss = bossPos - heroPos;
            toBoss.y = 0f;
            Vector3 forward = toBoss.sqrMagnitude > 0.001f ? toBoss.normalized : -Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            float backDist = upperFloor ? 2.55f : 3.45f;
            float height = upperFloor ? 1.82f : 1.98f;
            Vector3 desiredEye = heroPos - forward * backDist + right * 0.68f + Vector3.up * height;
            if (upperFloor)
            {
                desiredEye.x = Mathf.Clamp(desiredEye.x, -4.45f, 4.45f);
                desiredEye.z = Mathf.Clamp(desiredEye.z, 5.05f, 12.85f);
            }

            Vector3 focus = Vector3.Lerp(heroPos + Vector3.up * 1.28f, bossPos + Vector3.up * 1.18f, 0.64f);
            Quaternion desiredRot = Quaternion.LookRotation((focus - desiredEye).normalized, Vector3.up);
            float targetFov = upperFloor ? 58f : 60f;

            if (snapImmediate || deltaTime <= 0f)
            {
                camera.transform.SetPositionAndRotation(desiredEye, desiredRot);
                camera.fieldOfView = targetFov;
            }
            else
            {
                camera.transform.position = Vector3.Lerp(camera.transform.position, desiredEye, 1f - Mathf.Exp(-deltaTime * 11f));
                camera.transform.rotation = Quaternion.Slerp(camera.transform.rotation, desiredRot, 1f - Mathf.Exp(-deltaTime * 13f));
                camera.fieldOfView = Mathf.Lerp(camera.fieldOfView, targetFov, 1f - Mathf.Exp(-deltaTime * 9f));
            }
        }

        public void ResetActorLimbPoses()
        {
            if (HeroRightArm) HeroRightArm.localRotation = Quaternion.identity;
            if (HeroLeftArm) HeroLeftArm.localRotation = Quaternion.identity;
            if (BossRightArm) BossRightArm.localRotation = Quaternion.identity;
            if (BossLeftArm) BossLeftArm.localRotation = Quaternion.identity;
            if (heroLegs[0]) heroLegs[0].localRotation = Quaternion.identity;
            if (heroLegs[1]) heroLegs[1].localRotation = Quaternion.identity;
            if (bossLegs[0]) bossLegs[0].localRotation = Quaternion.identity;
            if (bossLegs[1]) bossLegs[1].localRotation = Quaternion.identity;
        }

        public void TickAmbientMicroDynamics(float deltaTime)
        {
            windTime += Mathf.Max(0f, deltaTime);
            float gentleSway = Mathf.Sin(windTime * 1.8f) * 3.2f;
            if (WineBannerCloth) WineBannerCloth.localRotation = Quaternion.Euler(gentleSway, 0f, gentleSway * 0.6f);
            if (BrokenWindowCurtain && BrokenWindowCurtain.gameObject.activeInHierarchy)
                BrokenWindowCurtain.localRotation = Quaternion.Euler(gentleSway * 1.4f, 0f, 4f + gentleSway * 0.8f);
            if (ZishiBambooCurtain)
                ZishiBambooCurtain.localRotation = Quaternion.Euler(gentleSway * 0.7f, 0f, 0f);
        }

        static Transform Child(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name).transform;
            go.SetParent(parent, false);
            go.localPosition = localPos;
            return go;
        }

        Transform Block(Transform parent, string name, Color32 color, Vector3 localPos, Vector3 localScale,
            PrimitiveType primitive = PrimitiveType.Cube, bool withCollider = false)
        {
            var go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var collider = go.GetComponent<Collider>();
            if (collider && !withCollider)
                collider.enabled = false;
            var renderer = go.GetComponent<Renderer>();
            if (renderer)
                renderer.sharedMaterial = GetMaterial(color);
            return go.transform;
        }

        static void DestroySafe(UnityEngine.Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        public void Dispose()
        {
            foreach (var mat in colorMaterials.Values)
                DestroySafe(mat);
            colorMaterials.Clear();

            for (int i = 0; i < convertedMaterials.Count; i++)
                DestroySafe(convertedMaterials[i]);
            convertedMaterials.Clear();
        }
    }
}

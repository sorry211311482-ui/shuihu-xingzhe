using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Xingzhe.Shizilou
{
    [Serializable]
    public sealed class ShizilouSceneRefs
    {
        public Transform WorldRoot;
        public Camera MainCamera;
        public Light SunLight;
        public Light IndoorFillLight;

        // Architecture & Colliders
        public Transform StreetRoot;
        public Transform Tavern1FRoot;
        public Transform Tavern2FRoot;
        public Transform ZishiWuHouseAnchor;
        public Transform WuHouseBambooCurtain;

        public BoxCollider Floor1FCollider;
        public BoxCollider Floor2FCollider;
        public BoxCollider UpperFloorSealCollider;
        public BoxCollider StairRampCollider;
        public BoxCollider OuterStairLowerCollider;
        public BoxCollider WindowBarrierCollider;
        public BoxCollider StairGateCollider;
        public GameObject StreetBarriersGroup;

        // Dynamic Cutscene & Combat Props
        public Transform MainTableIntact;
        public Transform MainTableOverturned;
        public Transform StairGateMesh;
        public Transform GuestsGroup;
        public Transform WindowIntactGroup;
        public Transform WindowShatteredGroup;
        public Transform BrokenWindowCurtain;
        public Transform AwningIntactGroup;
        public Transform AwningCollapsedGroup;
        public Transform PetitionPaperProp;
        public Transform OfficerBadgeOnBench;
        public Transform OverturnedBenchSz05;
        public Transform BailiffsGroup;

        // Actors & Weapons
        public Transform HeroRoot;
        public Transform HeroTorso;
        public Transform HeroRightArm;
        public Transform HeroLeftArm;
        public Transform HeroBladeInHand;
        public Transform HeroBladeSheathed;
        public Transform HeroStowedStaff;
        public Transform HeroBracers;
        public Transform HeroWaistBadge;
        public Transform HeroWoodenCangue;
        public Transform HeroParrySparkRing;
        public Transform HeroElbowFlash;

        public Transform BossRoot;
        public Transform BossTorso;
        public Transform BossRightBlade;
        public Transform BossLeftBlade;
        public Transform BossCueIndicator;
        public Transform BossFinisherRedDot;

        public Transform ShoemakerNpc;
        public Transform YungeNpc;
        public Transform WaiterNpc;

        public Transform DynamicProjectilesRoot;
        public Transform SplinterEffectsRoot;
    }

    /// <summary>
    /// Procedural two-story Shizilou tavern + crossroad + Zishi Street Wu house bamboo-curtain anchor builder
    /// with URP -> Simple Lit -> Standard zero-magenta material fallback and afternoon west-sun lighting.
    /// </summary>
    public sealed class ShizilouWorldBuilder
    {
        private static readonly Color SlateStone = new Color32(110, 112, 116, 255);
        private static readonly Color CoolShadowStone = new Color32(84, 88, 94, 255);
        private static readonly Color GreyTile = new Color32(58, 64, 68, 255);
        private static readonly Color VermilionPillar = new Color32(146, 46, 34, 255);
        private static readonly Color DarkTimber = new Color32(78, 52, 36, 255);
        private static readonly Color WarmPlank = new Color32(116, 82, 54, 255);
        private static readonly Color LimePlaster = new Color32(198, 178, 146, 255);
        private static readonly Color BambooTan = new Color32(174, 144, 92, 255);
        private static readonly Color OldCurtain = new Color32(152, 128, 86, 255);
        private static readonly Color PaperWhite = new Color32(232, 218, 186, 255);
        private static readonly Color PorcelainWhite = new Color32(226, 230, 228, 255);
        private static readonly Color SteelBlade = new Color32(186, 194, 202, 255);
        private static readonly Color InkDark = new Color32(36, 38, 42, 255);
        private static readonly Color WuSongCoat = new Color32(52, 66, 78, 255);
        private static readonly Color XimenBrocade = new Color32(118, 42, 52, 255);
        private static readonly Color CitizenCloth = new Color32(88, 96, 94, 255);
        private static readonly Color SkinTone = new Color32(184, 136, 102, 255);
        private static readonly Color GoldFlash = new Color32(250, 204, 72, 255);
        private static readonly Color CrimsonDanger = new Color32(228, 42, 36, 255);

        private readonly Dictionary<Color32, Material> _materials = new Dictionary<Color32, Material>();
        private readonly Dictionary<string, Transform> _propVisuals = new Dictionary<string, Transform>(StringComparer.Ordinal);
        private readonly Dictionary<string, Transform> _projectileVisuals = new Dictionary<string, Transform>(StringComparer.Ordinal);
        private readonly List<(Transform tr, Vector3 vel, float life)> _splinters = new List<(Transform, Vector3, float)>();
        private Shader _resolvedShader;

        public Shader ResolvedShader => _resolvedShader != null ? _resolvedShader : (_resolvedShader = ResolveSafeShader());

        public static Shader ResolveSafeShader()
        {
            bool hasSrp = GraphicsSettings.currentRenderPipeline != null;
            if (hasSrp)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
                if (urpLit != null && urpLit.isSupported) return urpLit;
                Shader urpSimple = Shader.Find("Universal Render Pipeline/Simple Lit");
                if (urpSimple != null && urpSimple.isSupported) return urpSimple;
            }

            Shader standard = Shader.Find("Standard");
            if (standard != null && standard.isSupported) return standard;

            Shader fallbackUrp = Shader.Find("Universal Render Pipeline/Lit") ??
                                 Shader.Find("Universal Render Pipeline/Simple Lit") ??
                                 Shader.Find("Unlit/Color") ??
                                 Shader.Find("Sprites/Default");
            return fallbackUrp;
        }

        public static bool IsValidNonMagentaMaterial(Material mat)
        {
            if (mat == null || mat.shader == null)
                return false;
            string shaderName = mat.shader.name ?? string.Empty;
            return !shaderName.Contains("InternalErrorShader", StringComparison.OrdinalIgnoreCase) &&
                   !shaderName.Contains("Error", StringComparison.OrdinalIgnoreCase);
        }

        public ShizilouSceneRefs BuildOrBind(Transform parent, ShizilouSceneRefs existing = null)
        {
            if (existing != null && existing.WorldRoot != null && existing.HeroRoot != null && existing.BossRoot != null)
            {
                EnsureAllRenderersHaveValidMaterials(existing.WorldRoot);
                RebindPropDictionary(existing.WorldRoot);
                return existing;
            }

            var refs = new ShizilouSceneRefs();
            refs.WorldRoot = CreateNode(parent, "狮子楼_双层立体箱庭", Vector3.zero);

            ConfigureAfternoonLighting(refs);
            ConfigureCamera(refs);
            BuildStreetAndAnchors(refs);
            BuildShizilouFirstFloorAndStairs(refs);
            BuildShizilouSecondFloorVipRoom(refs);
            BuildActors(refs);

            refs.DynamicProjectilesRoot = CreateNode(refs.WorldRoot, "飞行暗器层", Vector3.zero);
            refs.SplinterEffectsRoot = CreateNode(refs.WorldRoot, "木屑打击特效层", Vector3.zero);

            Physics.SyncTransforms();
            return refs;
        }

        public void EnsureAllRenderersHaveValidMaterials(Transform root)
        {
            if (root == null) return;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in renderers)
            {
                if (!(r is MeshRenderer)) continue;
                Material shared = r.sharedMaterial;
                if (!IsValidNonMagentaMaterial(shared))
                {
                    Color32 col = shared != null ? (Color32)shared.color : SlateStone;
                    r.sharedMaterial = GetOrCreateMaterial(col);
                }
            }
        }

        private void RebindPropDictionary(Transform worldRoot)
        {
            _propVisuals.Clear();
            Transform f2 = worldRoot.Find("狮子楼_二楼临街雅座_SZ03");
            if (f2 == null) return;
            foreach (string id in new[]
                     {
                         "prop.screen_west", "prop.screen_east", "prop.side_table",
                         "prop.stool_1", "prop.stool_2", "prop.wine_jar_1", "prop.wine_jar_2"
                     })
            {
                Transform found = f2.Find(id);
                if (found != null) _propVisuals[id] = found;
            }
        }

        private void ConfigureAfternoonLighting(ShizilouSceneRefs refs)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.72f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.48f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.25f, 0.28f);

            Transform sunNode = CreateNode(refs.WorldRoot, "午后西晒斜阳", new Vector3(-8f, 14f, -6f));
            sunNode.rotation = Quaternion.Euler(36f, 42f, 0f);
            var sun = sunNode.gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.00f, 0.88f, 0.72f);
            sun.intensity = 1.28f;
            sun.shadows = LightShadows.Soft;
            refs.SunLight = sun;

            Transform indoorLightNode = CreateNode(refs.WorldRoot, "二楼室内逆光漫射", new Vector3(0f, 6.2f, 4.6f));
            var fill = indoorLightNode.gameObject.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.color = new Color(1.00f, 0.84f, 0.62f);
            fill.range = 12f;
            fill.intensity = 1.15f;
            refs.IndoorFillLight = fill;
        }

        private void ConfigureCamera(ShizilouSceneRefs refs)
        {
            Transform camNode = CreateNode(refs.WorldRoot, "狮子楼实时主相机", new Vector3(0f, 2.4f, -13.2f));
            var cam = camNode.gameObject.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(166, 178, 186, 255);
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.12f;
            cam.farClipPlane = 140f;
            cam.tag = "MainCamera";
            refs.MainCamera = cam;
        }

        private void BuildStreetAndAnchors(ShizilouSceneRefs refs)
        {
            refs.StreetRoot = CreateNode(refs.WorldRoot, "十字长街与街角锚点_SZ01_SZ04_SZ05", Vector3.zero);

            // 1F Primary Street Floor Collider (y = 0.00m top surface)
            Transform streetGround = Primitive(refs.StreetRoot, "十字街青石基座", SlateStone,
                new Vector3(0f, -0.20f, -2.0f), new Vector3(36f, 0.40f, 34f), keepCollider: true);
            refs.Floor1FCollider = streetGround.GetComponent<BoxCollider>();

            // Cool shadow strips along street eaves for afternoon light/shadow contrast
            for (int row = -5; row <= 0; row++)
            {
                for (int col = -6; col <= 6; col++)
                {
                    Color32 stoneTint = ((row + col) & 1) == 0 ? SlateStone : CoolShadowStone;
                    Primitive(refs.StreetRoot, "青石板", stoneTint,
                        new Vector3(col * 1.25f, 0.005f, row * 1.45f - 0.8f), new Vector3(1.18f, 0.02f, 1.38f));
                }
            }

            // Empty steamed-cake stall reference opposite street
            Transform cakeStall = CreateNode(refs.StreetRoot, "空炊饼摊锚点", new Vector3(-6.4f, 0f, -7.8f));
            Primitive(cakeStall, "空竹筐", BambooTan, new Vector3(0f, 0.22f, 0f), new Vector3(0.55f, 0.22f, 0.55f), PrimitiveType.Cylinder);
            Primitive(cakeStall, "旧扁担", DarkTimber, new Vector3(0.2f, 0.08f, 0.3f), new Vector3(1.75f, 0.06f, 0.09f));

            // SZ01A East Shoemaker Stall
            Transform shoeStall = CreateNode(refs.StreetRoot, "东头补鞋摊_SZ01A", ShizilouCombatSimulation.SpotShoemakerPos);
            Primitive(shoeStall, "鞋摊布檐", CitizenCloth, new Vector3(0.4f, 2.15f, 0f), new Vector3(2.1f, 0.08f, 1.5f));
            Primitive(shoeStall, "补鞋矮案", DarkTimber, new Vector3(0.35f, 0.38f, 0f), new Vector3(1.10f, 0.76f, 0.55f));
            Primitive(shoeStall, "鞋底针线筐", BambooTan, new Vector3(0.25f, 0.82f, 0.12f), new Vector3(0.36f, 0.12f, 0.36f), PrimitiveType.Cylinder);
            refs.ShoemakerNpc = BuildHumanoidSimple(shoeStall, "补鞋匠", new Vector3(0.75f, 0f, 0.15f), CitizenCloth, -105f, 0.94f);

            // SZ01B Basket Corner (Yunge pointing up to 2F window)
            Transform yungeCorner = CreateNode(refs.StreetRoot, "街角箩筐_SZ01B", ShizilouCombatSimulation.SpotYungePos);
            Primitive(yungeCorner, "果篮箩筐", BambooTan, new Vector3(-0.35f, 0.28f, -0.15f), new Vector3(0.54f, 0.28f, 0.54f), PrimitiveType.Cylinder);
            refs.YungeNpc = BuildHumanoidSimple(yungeCorner, "郓哥", new Vector3(0f, 0f, 0f), WarmPlank, 32f, 0.86f);

            // Distant Visual Anchor: Zishi Street Bend -> Wu House 2F Grey-Tile Eaves & Old Bamboo Curtain (unobstructed sightline from 2F window!)
            refs.ZishiWuHouseAnchor = CreateNode(refs.StreetRoot, "紫石街口武家二楼视觉锚点", new Vector3(11.8f, 0f, -12.6f));
            refs.ZishiWuHouseAnchor.rotation = Quaternion.Euler(0f, -32f, 0f);
            Primitive(refs.ZishiWuHouseAnchor, "武家一层墙身", LimePlaster, new Vector3(0f, 1.55f, 0f), new Vector3(4.8f, 3.1f, 4.2f));
            Primitive(refs.ZishiWuHouseAnchor, "武家二层墙身", LimePlaster, new Vector3(0f, 4.35f, 0f), new Vector3(4.8f, 2.5f, 4.2f));
            Primitive(refs.ZishiWuHouseAnchor, "武家灰瓦挑檐", GreyTile, new Vector3(0f, 5.75f, -0.3f), new Vector3(5.4f, 0.24f, 5.0f));
            Primitive(refs.ZishiWuHouseAnchor, "武家旧门框", DarkTimber, new Vector3(0f, 1.15f, -2.12f), new Vector3(1.18f, 2.30f, 0.14f));
            Primitive(refs.ZishiWuHouseAnchor, "高旧钉眼", InkDark, new Vector3(0.48f, 1.72f, -2.20f), new Vector3(0.05f, 0.06f, 0.03f));
            Primitive(refs.ZishiWuHouseAnchor, "低旧钉眼", InkDark, new Vector3(0.48f, 1.32f, -2.20f), new Vector3(0.05f, 0.06f, 0.03f));
            refs.WuHouseBambooCurtain = Primitive(refs.ZishiWuHouseAnchor, "武家二楼旧竹帘", OldCurtain,
                new Vector3(0f, 4.45f, -2.16f), new Vector3(1.55f, 1.35f, 0.06f));

            // SZ04 Street Duel Perimeter Barriers (14.0m x 9.5m, h = 1.05m, closed at Cutscene 2 9s)
            refs.StreetBarriersGroup = CreateNode(refs.StreetRoot, "街面决战货担条凳围栏_14x9.5", Vector3.zero).gameObject;
            Transform bRoot = refs.StreetBarriersGroup.transform;
            Primitive(bRoot, "西侧翻倒货担围栏", WarmPlank, new Vector3(-7.25f, 0.525f, -3.5f), new Vector3(0.50f, 1.05f, 9.6f), keepCollider: true);
            Primitive(bRoot, "东侧酒篓条凳围栏", WarmPlank, new Vector3(7.25f, 0.525f, -3.5f), new Vector3(0.50f, 1.05f, 9.6f), keepCollider: true);
            Primitive(bRoot, "南侧市井条凳围栏", DarkTimber, new Vector3(0f, 0.525f, -8.50f), new Vector3(14.5f, 1.05f, 0.50f), keepCollider: true);
            refs.StreetBarriersGroup.SetActive(false);

            // SZ05 Yamen Exit Bench, Officer Badge drop spot, and 3 County Bailiffs holding wooden cangue
            Transform sz05Node = CreateNode(refs.StreetRoot, "县衙方向街口领枷区_SZ05", new Vector3(-5.3f, 0f, -6.2f));
            refs.OverturnedBenchSz05 = Primitive(sz05Node, "翻倒长条凳", DarkTimber, new Vector3(0.95f, 0.28f, 0.45f), new Vector3(1.35f, 0.56f, 0.38f));
            refs.OfficerBadgeOnBench = Primitive(sz05Node, "条凳上都头腰牌", BambooTan, new Vector3(0.95f, 0.58f, 0.45f), new Vector3(0.18f, 0.04f, 0.26f));
            refs.OfficerBadgeOnBench.gameObject.SetActive(false);

            refs.BailiffsGroup = CreateNode(sz05Node, "县衙持枷差役组", new Vector3(-1.85f, 0f, -0.2f));
            BuildHumanoidSimple(refs.BailiffsGroup, "领头差役", new Vector3(0f, 0f, 0f), InkDark, 85f, 1.0f);
            BuildHumanoidSimple(refs.BailiffsGroup, "随行差役甲", new Vector3(-0.65f, 0f, 0.75f), InkDark, 92f, 0.98f);
            BuildHumanoidSimple(refs.BailiffsGroup, "随行差役乙", new Vector3(-0.65f, 0f, -0.75f), InkDark, 78f, 0.98f);
            Primitive(refs.BailiffsGroup, "差役手中木枷", WarmPlank, new Vector3(0.42f, 1.05f, 0f), new Vector3(0.12f, 0.58f, 0.72f));
            refs.BailiffsGroup.gameObject.SetActive(false);
        }

        private void BuildShizilouFirstFloorAndStairs(ShizilouSceneRefs refs)
        {
            // Building footprint: width 10.0m (x: -5..+5), depth 8.5m (z: +1.75..+10.25), 1F net height 3.60m + 0.30m slab = +3.90m 2F
            refs.Tavern1FRoot = CreateNode(refs.WorldRoot, "狮子楼_一楼堂口与窄梯_SZ02", Vector3.zero);

            // Vermilion pillars & exterior walls
            foreach (float px in new[] { -4.85f, -1.85f, 1.85f, 4.85f })
            {
                Primitive(refs.Tavern1FRoot, "一楼朱漆木柱", VermilionPillar, new Vector3(px, 1.80f, 1.85f), new Vector3(0.32f, 3.60f, 0.32f));
                Primitive(refs.Tavern1FRoot, "一楼后檐木柱", VermilionPillar, new Vector3(px, 1.80f, 10.15f), new Vector3(0.32f, 3.60f, 0.32f));
            }
            Primitive(refs.Tavern1FRoot, "一楼堂口地面", WarmPlank, new Vector3(0f, 0.02f, 6.0f), new Vector3(10.0f, 0.04f, 8.5f));
            Primitive(refs.Tavern1FRoot, "一楼后墙", LimePlaster, new Vector3(0f, 1.80f, 10.20f), new Vector3(10.0f, 3.60f, 0.22f));
            Primitive(refs.Tavern1FRoot, "一楼西墙", LimePlaster, new Vector3(-4.95f, 1.80f, 6.0f), new Vector3(0.22f, 3.60f, 8.5f));
            Primitive(refs.Tavern1FRoot, "一楼东墙", LimePlaster, new Vector3(4.95f, 1.80f, 6.0f), new Vector3(0.22f, 3.60f, 8.5f));
            Primitive(refs.Tavern1FRoot, "狮子楼门匾", InkDark, new Vector3(0f, 3.32f, 1.72f), new Vector3(2.40f, 0.62f, 0.12f));
            Primitive(refs.Tavern1FRoot, "一楼灰瓦腰檐", GreyTile, new Vector3(0f, 3.78f, 1.05f), new Vector3(11.2f, 0.22f, 1.45f));

            // Lobby counter, fixed diner tables (3.20m clear aisle), and Waiter NPC
            Primitive(refs.Tavern1FRoot, "堂口酒柜", DarkTimber, new Vector3(3.15f, 0.55f, 4.2f), new Vector3(2.2f, 1.10f, 0.85f));
            Primitive(refs.Tavern1FRoot, "散座方桌", WarmPlank, new Vector3(2.65f, 0.42f, 7.2f), new Vector3(1.25f, 0.84f, 1.25f));
            refs.WaiterNpc = BuildHumanoidSimple(refs.Tavern1FRoot, "酒保", new Vector3(1.45f, 0f, 3.35f), CitizenCloth, -145f, 0.96f);

            // 14-step wall-hugging narrow wooden staircase (width 1.35m, 0.00m -> +3.90m, mid-landing 1.4x1.4m)
            Transform stairsRoot = CreateNode(refs.Tavern1FRoot, "十四级靠墙窄木梯", Vector3.zero);
            for (int step = 0; step < 14; step++)
            {
                float t = (step + 1) / 14f;
                float sy = t * 3.90f;
                float sz = Mathf.Lerp(ShizilouCombatSimulation.StairStartZ, ShizilouCombatSimulation.StairTopZ, t);
                Primitive(stairsRoot, $"木梯踏步_{step + 1:D2}", DarkTimber,
                    new Vector3(-3.65f, sy - 0.12f, sz), new Vector3(1.35f, 0.24f, 0.42f));
            }
            Primitive(stairsRoot, "半梯木转台", WarmPlank, new Vector3(-3.65f, 1.92f, 5.60f), new Vector3(1.40f, 0.16f, 1.40f));

            Transform ramp = Primitive(stairsRoot, "窄梯斜坡碰撞层", DarkTimber,
                new Vector3(-3.65f, 1.95f, 5.60f), new Vector3(1.35f, 0.12f, 6.50f), keepCollider: true);
            ramp.localRotation = Quaternion.Euler(-36.8f, 0f, 0f);
            ramp.GetComponent<Renderer>().enabled = false;
            refs.StairRampCollider = ramp.GetComponent<BoxCollider>();

            // +2.10m Street Bamboo Awning (overhang 1.60m) & +1.80m Outer Stair Landing buffer for Cutscene 2
            refs.AwningIntactGroup = CreateNode(refs.Tavern1FRoot, "临街竹木雨棚_完整_+2.10m", new Vector3(0f, 2.10f, 0.95f));
            Primitive(refs.AwningIntactGroup, "竹席雨棚面", BambooTan, Vector3.zero, new Vector3(4.20f, 0.10f, 1.60f));
            Primitive(refs.AwningIntactGroup, "外梯转台_+1.80m", DarkTimber, new Vector3(2.35f, -0.30f, 0.15f), new Vector3(1.45f, 0.14f, 1.35f));
            Transform outerLower = Primitive(refs.AwningIntactGroup, "外梯下段木阶", DarkTimber,
                new Vector3(3.15f, -1.05f, 0.15f), new Vector3(1.10f, 1.80f, 0.95f), keepCollider: true);
            refs.OuterStairLowerCollider = outerLower.GetComponent<BoxCollider>();

            refs.AwningCollapsedGroup = CreateNode(refs.Tavern1FRoot, "临街竹木雨棚_砸塌破损态", new Vector3(0f, 2.10f, 0.95f));
            Transform tornLeft = Primitive(refs.AwningCollapsedGroup, "塌裂半幅竹席", BambooTan, new Vector3(-1.05f, -0.38f, -0.15f), new Vector3(2.10f, 0.08f, 1.45f));
            tornLeft.localRotation = Quaternion.Euler(28f, 6f, -22f);
            Primitive(refs.AwningCollapsedGroup, "折损外梯转台", DarkTimber, new Vector3(2.35f, -0.34f, 0.15f), new Vector3(1.40f, 0.14f, 1.30f));
            Primitive(refs.AwningCollapsedGroup, "散落竹片", BambooTan, new Vector3(0.45f, -2.02f, -0.65f), new Vector3(0.95f, 0.05f, 0.45f));
            refs.AwningCollapsedGroup.gameObject.SetActive(false);
        }

        private void BuildShizilouSecondFloorVipRoom(ShizilouSceneRefs refs)
        {
            // 2F floor top at y = +3.90m (0.30m slab), room 10.0m x 8.5m, net combat zone 7.5m x 6.5m, ceiling +7.10m (net 3.20m)
            refs.Tavern2FRoot = CreateNode(refs.WorldRoot, "狮子楼_二楼临街雅座_SZ03", Vector3.zero);

            Transform slab = Primitive(refs.Tavern2FRoot, "二楼木楼板_厚0.30m", WarmPlank,
                new Vector3(0f, 3.75f, 6.0f), new Vector3(10.0f, 0.30f, 8.5f), keepCollider: true);
            refs.Floor2FCollider = slab.GetComponent<BoxCollider>();

            // Permanent 2F Seal Collider (disabled until Cutscene 2 12s / P2 street lock!)
            Transform seal = Primitive(refs.Tavern2FRoot, "二楼封顶封锁碰撞层", InkDark,
                new Vector3(0f, 4.55f, 6.0f), new Vector3(10.4f, 1.60f, 8.8f), keepCollider: true);
            seal.GetComponent<Renderer>().enabled = false;
            refs.UpperFloorSealCollider = seal.GetComponent<BoxCollider>();
            refs.UpperFloorSealCollider.enabled = false;

            // Pillars, walls, and overhanging grey-tile roof (1.40m overhang)
            foreach (float px in new[] { -4.25f, 4.25f })
            {
                foreach (float pz in new[] { 2.20f, 5.50f, 8.80f })
                {
                    Primitive(refs.Tavern2FRoot, "二楼雅座立柱", VermilionPillar,
                        new Vector3(px, 5.50f, pz), new Vector3(0.28f, 3.20f, 0.28f));
                }
            }
            Primitive(refs.Tavern2FRoot, "二楼北后墙", LimePlaster, new Vector3(0f, 5.50f, 10.15f), new Vector3(10.0f, 3.20f, 0.20f));
            Primitive(refs.Tavern2FRoot, "二楼西墙", LimePlaster, new Vector3(-4.95f, 5.50f, 6.0f), new Vector3(0.20f, 3.20f, 8.5f));
            Primitive(refs.Tavern2FRoot, "二楼东墙", LimePlaster, new Vector3(4.95f, 5.50f, 6.0f), new Vector3(0.20f, 3.20f, 8.5f));
            Primitive(refs.Tavern2FRoot, "二楼飞檐灰瓦顶_外挑1.4m", GreyTile,
                new Vector3(0f, 7.25f, 5.35f), new Vector3(11.6f, 0.32f, 11.3f));

            // South street-facing wall flanking the 3.20m wide central wooden window
            Primitive(refs.Tavern2FRoot, "南临街左槛墙", DarkTimber, new Vector3(-3.30f, 5.50f, 1.85f), new Vector3(3.40f, 3.20f, 0.18f));
            Primitive(refs.Tavern2FRoot, "南临街右槛墙", DarkTimber, new Vector3(3.30f, 5.50f, 1.85f), new Vector3(3.40f, 3.20f, 0.18f));
            Primitive(refs.Tavern2FRoot, "临街大木窗下槛_0.85m", DarkTimber, new Vector3(0f, 4.325f, 1.85f), new Vector3(3.20f, 0.85f, 0.18f));

            // P1 Window hard-collision anti-fall barrier (width 3.20m)
            Transform winBarrier = Primitive(refs.Tavern2FRoot, "二楼临街木窗硬碰撞防坠层", DarkTimber,
                new Vector3(0f, 5.35f, 2.05f), new Vector3(3.40f, 2.90f, 0.25f), keepCollider: true);
            winBarrier.GetComponent<Renderer>().enabled = false;
            refs.WindowBarrierCollider = winBarrier.GetComponent<BoxCollider>();

            // Intact 4-panel casement window (2 propped open, 2 closed)
            refs.WindowIntactGroup = CreateNode(refs.Tavern2FRoot, "二楼临街支摘窗_完整态", new Vector3(0f, 5.45f, 1.85f));
            Primitive(refs.WindowIntactGroup, "左闭窗扇", WarmPlank, new Vector3(-1.20f, 0f, 0f), new Vector3(0.76f, 1.45f, 0.06f));
            Primitive(refs.WindowIntactGroup, "右闭窗扇", WarmPlank, new Vector3(1.20f, 0f, 0f), new Vector3(0.76f, 1.45f, 0.06f));
            Transform proppedL = Primitive(refs.WindowIntactGroup, "中左支起窗扇", WarmPlank, new Vector3(-0.40f, 0.55f, -0.42f), new Vector3(0.76f, 1.15f, 0.05f));
            proppedL.localRotation = Quaternion.Euler(-58f, 0f, 0f);
            Transform proppedR = Primitive(refs.WindowIntactGroup, "中右支起窗扇", WarmPlank, new Vector3(0.40f, 0.55f, -0.42f), new Vector3(0.76f, 1.15f, 0.05f));
            proppedR.localRotation = Quaternion.Euler(-58f, 0f, 0f);

            // Shattered window state (after Cutscene 2 2s)
            refs.WindowShatteredGroup = CreateNode(refs.Tavern2FRoot, "二楼临街支摘窗_撞裂破损态", new Vector3(0f, 5.45f, 1.85f));
            Primitive(refs.WindowShatteredGroup, "断残左窗框", DarkTimber, new Vector3(-1.35f, -0.25f, 0f), new Vector3(0.35f, 0.90f, 0.07f));
            Primitive(refs.WindowShatteredGroup, "断残右窗框", DarkTimber, new Vector3(1.38f, -0.15f, 0f), new Vector3(0.32f, 1.05f, 0.07f));
            refs.BrokenWindowCurtain = Primitive(refs.WindowShatteredGroup, "半截断竹帘", OldCurtain,
                new Vector3(0.75f, 0.15f, -0.06f), new Vector3(0.88f, 1.10f, 0.04f));
            refs.WindowShatteredGroup.gameObject.SetActive(false);

            // Stairwell 1.20m Wooden Gate (open initially, slammed shut & locked at Cutscene 1 22s)
            Transform gateAnchor = CreateNode(refs.Tavern2FRoot, "楼梯口木栅门轴_1.20m", new Vector3(-3.65f, 3.90f, 8.35f));
            refs.StairGateMesh = Primitive(gateAnchor, "楼梯口木栅门_高1.20m", DarkTimber,
                new Vector3(0f, 0.60f, 0f), new Vector3(1.45f, 1.20f, 0.14f), keepCollider: true);
            refs.StairGateCollider = refs.StairGateMesh.GetComponent<BoxCollider>();
            refs.StairGateCollider.enabled = false;
            refs.StairGateMesh.localRotation = Quaternion.Euler(0f, -85f, 0f);

            // Main Banquet Table (1.8m x 0.9m x 0.78m): intact near window -> overturned to inner side at Cutscene 1 22s
            refs.MainTableIntact = CreateNode(refs.Tavern2FRoot, "主酒案_完整态", new Vector3(0f, 3.90f, 3.55f));
            Primitive(refs.MainTableIntact, "主酒案桌面", DarkTimber, new Vector3(0f, 0.74f, 0f), new Vector3(1.80f, 0.08f, 0.90f));
            Primitive(refs.MainTableIntact, "桌腿左", DarkTimber, new Vector3(-0.75f, 0.37f, 0f), new Vector3(0.10f, 0.74f, 0.78f));
            Primitive(refs.MainTableIntact, "桌腿右", DarkTimber, new Vector3(0.75f, 0.37f, 0f), new Vector3(0.10f, 0.74f, 0.78f));
            Primitive(refs.MainTableIntact, "白瓷酒壶", PorcelainWhite, new Vector3(0.25f, 0.88f, -0.10f), new Vector3(0.16f, 0.12f, 0.16f), PrimitiveType.Cylinder);
            Primitive(refs.MainTableIntact, "白瓷酒盏", PorcelainWhite, new Vector3(-0.22f, 0.82f, -0.15f), new Vector3(0.10f, 0.04f, 0.10f), PrimitiveType.Cylinder);

            refs.MainTableOverturned = CreateNode(refs.Tavern2FRoot, "主酒案_掀翻落定态", new Vector3(0.35f, 3.90f, 7.95f));
            Transform flippedTop = Primitive(refs.MainTableOverturned, "掀翻桌面", DarkTimber, new Vector3(0f, 0.48f, 0f), new Vector3(1.80f, 0.08f, 0.90f));
            flippedTop.localRotation = Quaternion.Euler(78f, 12f, 0f);
            Primitive(refs.MainTableOverturned, "碎裂白瓷片", PorcelainWhite, new Vector3(-0.45f, 0.03f, -0.55f), new Vector3(0.22f, 0.02f, 0.18f));
            refs.MainTableOverturned.gameObject.SetActive(false);

            // 2 Drinking Guests (flee at Cutscene 1 22s)
            refs.GuestsGroup = CreateNode(refs.Tavern2FRoot, "同席酒客组", new Vector3(0f, 3.90f, 3.55f));
            BuildHumanoidSimple(refs.GuestsGroup, "同席酒客甲", new Vector3(-1.15f, 0f, 0.10f), CitizenCloth, 90f, 0.95f);
            BuildHumanoidSimple(refs.GuestsGroup, "同席酒客乙", new Vector3(1.15f, 0f, 0.10f), WarmPlank, -90f, 0.95f);

            // Petition Paper Prop (状纸)
            refs.PetitionPaperProp = Primitive(refs.Tavern2FRoot, "退回状纸道具", PaperWhite,
                new Vector3(0.45f, 4.70f, 3.85f), new Vector3(0.30f, 0.02f, 0.22f));
            refs.PetitionPaperProp.gameObject.SetActive(false);

            // 2 Destructible Wooden Folding Screens (1.8m x 1.9m) + Side Table (1.4m x 0.8m) + Stools + Wine Jars
            BuildArenaPropVisual(refs.Tavern2FRoot, "prop.screen_west", ShizilouPropKind.FoldingScreen, new Vector3(-1.55f, 3.90f, 5.10f));
            BuildArenaPropVisual(refs.Tavern2FRoot, "prop.screen_east", ShizilouPropKind.FoldingScreen, new Vector3(1.65f, 3.90f, 5.45f));
            BuildArenaPropVisual(refs.Tavern2FRoot, "prop.side_table", ShizilouPropKind.SideTable, new Vector3(-2.15f, 3.90f, 3.65f));
            BuildArenaPropVisual(refs.Tavern2FRoot, "prop.stool_1", ShizilouPropKind.WoodenStool, new Vector3(2.20f, 3.90f, 6.60f));
            BuildArenaPropVisual(refs.Tavern2FRoot, "prop.stool_2", ShizilouPropKind.WoodenStool, new Vector3(-2.45f, 3.90f, 6.80f));
            BuildArenaPropVisual(refs.Tavern2FRoot, "prop.wine_jar_1", ShizilouPropKind.WineJar, new Vector3(1.25f, 3.90f, 7.35f));
            BuildArenaPropVisual(refs.Tavern2FRoot, "prop.wine_jar_2", ShizilouPropKind.WineJar, new Vector3(-0.95f, 3.90f, 7.50f));
        }

        private void BuildArenaPropVisual(Transform parent, string id, ShizilouPropKind kind, Vector3 pos)
        {
            Transform node = CreateNode(parent, id, pos);
            switch (kind)
            {
                case ShizilouPropKind.FoldingScreen:
                    Primitive(node, "屏风木框", DarkTimber, new Vector3(0f, 0.95f, 0f), new Vector3(1.80f, 1.90f, 0.10f));
                    Primitive(node, "屏风画心", PaperWhite, new Vector3(0f, 1.02f, 0f), new Vector3(1.62f, 1.52f, 0.12f));
                    break;
                case ShizilouPropKind.SideTable:
                    Primitive(node, "副酒案面", DarkTimber, new Vector3(0f, 0.72f, 0f), new Vector3(1.40f, 0.08f, 0.80f));
                    Primitive(node, "副案立脚", DarkTimber, new Vector3(0f, 0.36f, 0f), new Vector3(1.22f, 0.72f, 0.62f));
                    break;
                case ShizilouPropKind.WoodenStool:
                    Primitive(node, "木坐墩", WarmPlank, new Vector3(0f, 0.24f, 0f), new Vector3(0.46f, 0.24f, 0.46f), PrimitiveType.Cylinder);
                    break;
                case ShizilouPropKind.WineJar:
                    Primitive(node, "酒坛身", PorcelainWhite, new Vector3(0f, 0.26f, 0f), new Vector3(0.38f, 0.34f, 0.38f), PrimitiveType.Sphere);
                    Primitive(node, "泥封红布", VermilionPillar, new Vector3(0f, 0.44f, 0f), new Vector3(0.18f, 0.05f, 0.18f), PrimitiveType.Cylinder);
                    break;
            }
            _propVisuals[id] = node;
        }

        private void BuildActors(ShizilouSceneRefs refs)
        {
            // Wu Song Rig
            refs.HeroRoot = CreateNode(refs.WorldRoot, "武松_行者", ShizilouQuestState.SpawnSz01Street);
            refs.HeroTorso = CreateNode(refs.HeroRoot, "躯干", Vector3.zero);
            Primitive(refs.HeroTorso, "下袍", WuSongCoat, new Vector3(0f, 0.56f, 0f), new Vector3(0.48f, 0.52f, 0.36f), PrimitiveType.Cylinder);
            Primitive(refs.HeroTorso, "上衣", WuSongCoat, new Vector3(0f, 1.15f, 0f), new Vector3(0.54f, 0.62f, 0.38f));
            Primitive(refs.HeroTorso, "腰封", VermilionPillar, new Vector3(0f, 0.94f, 0f), new Vector3(0.56f, 0.09f, 0.40f));
            Primitive(refs.HeroTorso, "头颅", SkinTone, new Vector3(0f, 1.63f, 0.02f), new Vector3(0.30f, 0.35f, 0.30f), PrimitiveType.Sphere);
            Primitive(refs.HeroTorso, "发髻", InkDark, new Vector3(0f, 1.82f, -0.04f), new Vector3(0.16f, 0.15f, 0.16f), PrimitiveType.Sphere);
            Primitive(refs.HeroTorso, "腰间酒葫芦", BambooTan, new Vector3(-0.30f, 0.88f, -0.10f), new Vector3(0.16f, 0.24f, 0.16f), PrimitiveType.Sphere);

            refs.HeroRightArm = CreateNode(refs.HeroTorso, "右臂", new Vector3(0.33f, 1.28f, 0.06f));
            Primitive(refs.HeroRightArm, "右袖", WuSongCoat, new Vector3(0f, -0.22f, 0.12f), new Vector3(0.16f, 0.44f, 0.18f));
            refs.HeroLeftArm = CreateNode(refs.HeroTorso, "左臂", new Vector3(-0.33f, 1.28f, 0.06f));
            Primitive(refs.HeroLeftArm, "左袖", WuSongCoat, new Vector3(0f, -0.22f, 0.12f), new Vector3(0.16f, 0.44f, 0.18f));

            refs.HeroBracers = CreateNode(refs.HeroTorso, "旧护腕", Vector3.zero);
            Primitive(refs.HeroBracers, "右旧护腕", DarkTimber, new Vector3(0.34f, 0.98f, 0.20f), new Vector3(0.18f, 0.18f, 0.18f));
            Primitive(refs.HeroBracers, "左旧护腕", DarkTimber, new Vector3(-0.34f, 0.98f, 0.20f), new Vector3(0.18f, 0.18f, 0.18f));

            refs.HeroBladeInHand = Primitive(refs.HeroRightArm, "手持短刀", SteelBlade,
                new Vector3(0.02f, -0.34f, 0.46f), new Vector3(0.05f, 0.09f, 0.72f));
            refs.HeroBladeSheathed = Primitive(refs.HeroTorso, "腰鞘短刀", DarkTimber,
                new Vector3(-0.29f, 0.90f, 0.08f), new Vector3(0.06f, 0.10f, 0.68f));
            refs.HeroStowedStaff = Primitive(refs.HeroTorso, "背挂哨棒_暂隐", BambooTan,
                new Vector3(0.05f, 1.28f, -0.23f), new Vector3(0.06f, 0.95f, 0.06f), PrimitiveType.Cylinder);
            refs.HeroStowedStaff.localRotation = Quaternion.Euler(0f, 0f, 28f);
            refs.HeroStowedStaff.gameObject.SetActive(false);

            refs.HeroWaistBadge = Primitive(refs.HeroTorso, "腰间都头腰牌", BambooTan,
                new Vector3(0.28f, 0.89f, 0.12f), new Vector3(0.12f, 0.20f, 0.04f));
            refs.HeroWoodenCangue = Primitive(refs.HeroTorso, "腕颈木枷", WarmPlank,
                new Vector3(0f, 1.18f, 0.28f), new Vector3(0.76f, 0.12f, 0.56f));
            refs.HeroWoodenCangue.gameObject.SetActive(false);

            refs.HeroParrySparkRing = Primitive(refs.HeroRoot, "红转金弹反火花环", GoldFlash,
                new Vector3(0f, 1.22f, 0.55f), new Vector3(0.75f, 0.75f, 0.06f), PrimitiveType.Cylinder);
            refs.HeroParrySparkRing.localRotation = Quaternion.Euler(90f, 0f, 0f);
            refs.HeroParrySparkRing.gameObject.SetActive(false);

            refs.HeroElbowFlash = Primitive(refs.HeroRoot, "铁肘破架劲风", GoldFlash,
                new Vector3(0.15f, 1.25f, 0.72f), new Vector3(0.45f, 0.25f, 0.65f), PrimitiveType.Sphere);
            refs.HeroElbowFlash.gameObject.SetActive(false);

            // Ximen Qing Rig
            refs.BossRoot = CreateNode(refs.WorldRoot, "西门庆_护手双刃", ShizilouQuestState.P1BossStart);
            refs.BossTorso = CreateNode(refs.BossRoot, "躯干", Vector3.zero);
            Primitive(refs.BossTorso, "锦袍下摆", XimenBrocade, new Vector3(0f, 0.58f, 0f), new Vector3(0.50f, 0.54f, 0.38f), PrimitiveType.Cylinder);
            Primitive(refs.BossTorso, "锦袍上身", XimenBrocade, new Vector3(0f, 1.17f, 0f), new Vector3(0.56f, 0.64f, 0.40f));
            Primitive(refs.BossTorso, "玉带", PorcelainWhite, new Vector3(0f, 0.96f, 0f), new Vector3(0.58f, 0.08f, 0.42f));
            Primitive(refs.BossTorso, "头颅", SkinTone, new Vector3(0f, 1.65f, 0.02f), new Vector3(0.30f, 0.35f, 0.30f), PrimitiveType.Sphere);
            Primitive(refs.BossTorso, "束冠", GoldFlash, new Vector3(0f, 1.86f, -0.02f), new Vector3(0.14f, 0.16f, 0.14f), PrimitiveType.Cylinder);

            refs.BossRightBlade = Primitive(refs.BossTorso, "右手护手短刃", SteelBlade,
                new Vector3(0.36f, 1.06f, 0.42f), new Vector3(0.05f, 0.08f, 0.64f));
            refs.BossLeftBlade = Primitive(refs.BossTorso, "左手护手短刃_藏袖箭", SteelBlade,
                new Vector3(-0.36f, 1.06f, 0.42f), new Vector3(0.05f, 0.08f, 0.64f));

            refs.BossCueIndicator = Primitive(refs.BossRoot, "读招红转金提示环", CrimsonDanger,
                new Vector3(0f, 2.08f, 0f), new Vector3(0.42f, 0.42f, 0.42f), PrimitiveType.Sphere);
            refs.BossCueIndicator.gameObject.SetActive(false);

            refs.BossFinisherRedDot = Primitive(refs.BossRoot, "胸口破防处决红点", CrimsonDanger,
                new Vector3(0f, 1.12f, 0.26f), new Vector3(0.28f, 0.28f, 0.28f), PrimitiveType.Sphere);
            refs.BossFinisherRedDot.gameObject.SetActive(false);
        }

        public void SyncVisualState(ShizilouSceneRefs refs, ShizilouCombatSimulation sim, float dt)
        {
            if (refs == null || sim == null) return;
            ShizilouQuestState quest = sim.Quest;

            // 1. Cutscene & Checkpoint Structural Props + Floor Collider Seal
            bool tableOverturned = quest.MainTableState == "overturned";
            SetActiveSafe(refs.MainTableIntact, !tableOverturned);
            SetActiveSafe(refs.MainTableOverturned, tableOverturned);
            SetActiveSafe(refs.GuestsGroup, !quest.GuestsFled);

            bool gateClosed = quest.StairGateState == "closed_locked";
            if (refs.StairGateMesh != null)
                refs.StairGateMesh.localRotation = Quaternion.Euler(0f, gateClosed ? 0f : -85f, 0f);
            if (refs.StairGateCollider != null)
                refs.StairGateCollider.enabled = gateClosed;

            bool winShattered = quest.WindowFrameState == "shattered";
            SetActiveSafe(refs.WindowIntactGroup, !winShattered);
            SetActiveSafe(refs.WindowShatteredGroup, winShattered);
            if (refs.WindowBarrierCollider != null)
                refs.WindowBarrierCollider.enabled = !winShattered;

            bool awningCollapsed = quest.AwningMatState == "collapsed";
            SetActiveSafe(refs.AwningIntactGroup, !awningCollapsed);
            SetActiveSafe(refs.AwningCollapsedGroup, awningCollapsed);

            if (refs.StreetBarriersGroup != null)
                refs.StreetBarriersGroup.SetActive(quest.StreetBarriersState == "closed");

            // Upper floor permanent lock after Cutscene 2 (12s / P2)
            if (refs.UpperFloorSealCollider != null)
                refs.UpperFloorSealCollider.enabled = quest.UpperFloorLocked;
            if (refs.StairRampCollider != null)
                refs.StairRampCollider.enabled = !quest.UpperFloorLocked;
            if (refs.OuterStairLowerCollider != null)
                refs.OuterStairLowerCollider.enabled = !quest.UpperFloorLocked && !awningCollapsed;

            // Shoemaker visibility/activity & SZ05 Bailiffs / Badge / Petition Paper
            bool badgeOnBench = quest.OfficerBadgeState == "placed_on_bench";
            SetActiveSafe(refs.OfficerBadgeOnBench, badgeOnBench);
            SetActiveSafe(refs.HeroWaistBadge, !badgeOnBench);
            SetActiveSafe(refs.BailiffsGroup, quest.BailiffsArrived);
            SetActiveSafe(refs.HeroWoodenCangue, quest.CangueLocked);

            if (refs.PetitionPaperProp != null)
            {
                bool showPaperOnFloor = quest.PetitionPaperState == "dropped_by_window";
                refs.PetitionPaperProp.gameObject.SetActive(showPaperOnFloor);
                if (showPaperOnFloor)
                    refs.PetitionPaperProp.position = quest.UpperFloorLocked
                        ? new Vector3(-0.35f, 0.02f, -1.15f)
                        : new Vector3(0.42f, 3.92f, 2.55f);
            }

            // Gentle street wind sway on Wu House 2F old bamboo curtain & broken Shizilou curtain
            float windAngle = Mathf.Sin(Time.time * 1.8f) * 3.5f;
            if (refs.WuHouseBambooCurtain != null)
                refs.WuHouseBambooCurtain.localRotation = Quaternion.Euler(windAngle, 0f, 0f);
            if (refs.BrokenWindowCurtain != null && winShattered)
                refs.BrokenWindowCurtain.localRotation = Quaternion.Euler(windAngle * 1.6f, 0f, 6f);

            // 2. Sync 2F Destructible Screens, Side Table, Stools & Wine Jars
            for (int i = 0; i < sim.P1Props.Count; i++)
            {
                ShizilouArenaProp prop = sim.P1Props[i];
                if (!_propVisuals.TryGetValue(prop.Id, out Transform visual) || visual == null)
                    continue;

                bool visible = prop.Durability > 0;
                visual.gameObject.SetActive(visible);
                if (visible)
                {
                    visual.position = prop.Position;
                    float tilt = (prop.MaxDurability == 2 && prop.Durability == 1) ? 7.5f : 0f;
                    visual.localRotation = Quaternion.Euler(tilt, 0f, 0f);
                }
            }

            // 3. Sync Actors (during gameplay; CutsceneDirector overrides transforms while a cutscene is playing)
            if (!quest.IsCutscenePlaying)
            {
                if (refs.HeroRoot != null)
                {
                    refs.HeroRoot.position = sim.HeroPosition;
                    if (sim.HeroForward.sqrMagnitude > 0.001f)
                        refs.HeroRoot.rotation = Quaternion.LookRotation(sim.HeroForward, Vector3.up);
                }

                if (refs.BossRoot != null)
                {
                    bool showBoss = sim.IsBossInP1 || sim.IsBossInP2 || quest.HasFlag("flag.cutscene_ending_done");
                    refs.BossRoot.gameObject.SetActive(showBoss);
                    refs.BossRoot.position = sim.BossPosition;
                    if (sim.BossForward.sqrMagnitude > 0.001f)
                        refs.BossRoot.rotation = Quaternion.LookRotation(sim.BossForward, Vector3.up);
                }
            }

            // Hero weapons, bracers, stowed staff, attack poses
            bool bladeInHand = !quest.CangueLocked &&
                               quest.HeroWeaponState != "sheathed" &&
                               quest.HeroWeaponState != "sheathed_sealed" &&
                               (quest.IsCutscenePlaying
                                   ? quest.HeroWeaponState == "short_blade_drawn"
                                   : (sim.IsCombatActive && sim.Stance == WuSongWeaponStance.ShortBlade && sim.HeldProp == null));
            SetActiveSafe(refs.HeroBladeInHand, bladeInHand);
            SetActiveSafe(refs.HeroBladeSheathed, !bladeInHand && !quest.CangueLocked);
            SetActiveSafe(refs.HeroStowedStaff, quest.LongWeaponStowed && !quest.CangueLocked);
            SetActiveSafe(refs.HeroBracers, quest.Loadout.HasOldBracers);

            if (refs.HeroRightArm != null)
            {
                float swingPitch = sim.IsHeroAttacking ? -58f : (sim.IsHeroBlocking ? -35f : 0f);
                refs.HeroRightArm.localRotation = Quaternion.Euler(swingPitch, 0f, 0f);
            }

            // Boss blades, kneel/fallen posture, Red-to-Gold parry orb, Danger orb, Finisher Red Dot
            bool bossArmed = quest.BossWeaponState == "twin_blades_drawn" || quest.BossWeaponState == "twin_blades_true_stance";
            SetActiveSafe(refs.BossRightBlade, bossArmed);
            SetActiveSafe(refs.BossLeftBlade, bossArmed);
            if (refs.BossLeftBlade != null)
            {
                bool reverseGrip = quest.BossWeaponState == "twin_blades_true_stance";
                refs.BossLeftBlade.localRotation = Quaternion.Euler(reverseGrip ? 180f : 0f, 0f, 0f);
            }

            if (refs.BossTorso != null)
            {
                if (quest.HasFlag("flag.p2_finisher_confirmed") || quest.HasFlag("flag.cutscene_ending_done"))
                    refs.BossTorso.localRotation = Quaternion.Euler(86f, 0f, 12f);
                else if (sim.IsFinisherWindowOpen)
                {
                    refs.BossTorso.localPosition = new Vector3(0f, -0.36f, 0f);
                    refs.BossTorso.localRotation = Quaternion.Euler(26f, 0f, 0f);
                }
                else
                {
                    refs.BossTorso.localPosition = Vector3.zero;
                    refs.BossTorso.localRotation = Quaternion.identity;
                }
            }

            if (refs.BossCueIndicator != null)
            {
                BossParryCue cue = sim.CurrentBossParryCue;
                refs.BossCueIndicator.gameObject.SetActive(cue != BossParryCue.None);
                if (cue != BossParryCue.None)
                {
                    Color32 cueColor = cue == BossParryCue.GoldWindow ? GoldFlash : CrimsonDanger;
                    refs.BossCueIndicator.GetComponent<Renderer>().sharedMaterial = GetOrCreateMaterial(cueColor);
                    float pulse = cue == BossParryCue.GoldWindow ? 0.54f : 0.38f;
                    refs.BossCueIndicator.localScale = Vector3.one * pulse;
                }
            }

            if (refs.BossFinisherRedDot != null)
            {
                refs.BossFinisherRedDot.gameObject.SetActive(sim.IsFinisherWindowOpen);
                if (sim.IsFinisherWindowOpen)
                {
                    float s = 0.28f + Mathf.Sin(Time.time * 12f) * 0.05f;
                    refs.BossFinisherRedDot.localScale = Vector3.one * s;
                }
            }

            // Combat hit VFX & wood splinters
            bool showParrySpark = false;
            bool showElbowFlash = false;
            for (int i = 0; i < sim.FrameEvents.Count; i++)
            {
                ShizilouCombatFeedbackEvent ev = sim.FrameEvents[i];
                if (ev.Kind == ShizilouCombatEventKind.PerfectParry) showParrySpark = true;
                if (ev.Kind == ShizilouCombatEventKind.IronElbowCounter) showElbowFlash = true;
                if (ev.Kind == ShizilouCombatEventKind.PropSmashed || ev.Kind == ShizilouCombatEventKind.ProjectileBlockedByProp)
                    SpawnWoodSplinters(refs.SplinterEffectsRoot, ev.WorldPosition);
            }
            if (refs.HeroParrySparkRing != null)
                refs.HeroParrySparkRing.gameObject.SetActive(showParrySpark || sim.RiposteWindowTicks > 38);
            if (refs.HeroElbowFlash != null)
                refs.HeroElbowFlash.gameObject.SetActive(showElbowFlash);

            SyncProjectilesVisuals(refs.DynamicProjectilesRoot, sim.Projectiles);
            StepWoodSplinters(dt);
            Physics.SyncTransforms();
        }

        private void SyncProjectilesVisuals(Transform container, IReadOnlyList<ShizilouProjectile> projectiles)
        {
            if (container == null) return;
            var activeIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < projectiles.Count; i++)
            {
                ShizilouProjectile p = projectiles[i];
                activeIds.Add(p.Id);
                if (!_projectileVisuals.TryGetValue(p.Id, out Transform tr) || tr == null)
                {
                    tr = Primitive(container, p.IsWineCup ? "甩出白瓷酒盏" : "左袖冷箭",
                        p.IsWineCup ? PorcelainWhite : SteelBlade,
                        p.Position,
                        p.IsWineCup ? new Vector3(0.14f, 0.08f, 0.14f) : new Vector3(0.04f, 0.04f, 0.36f),
                        p.IsWineCup ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                    _projectileVisuals[p.Id] = tr;
                }
                tr.position = p.Position;
                if (p.Velocity.sqrMagnitude > 0.001f)
                    tr.rotation = Quaternion.LookRotation(p.Velocity.normalized, Vector3.up);
            }

            var stale = new List<string>();
            foreach (KeyValuePair<string, Transform> kv in _projectileVisuals)
            {
                if (!activeIds.Contains(kv.Key))
                {
                    if (kv.Value != null) DestroySafe(kv.Value.gameObject);
                    stale.Add(kv.Key);
                }
            }
            foreach (string id in stale)
                _projectileVisuals.Remove(id);
        }

        private void SpawnWoodSplinters(Transform container, Vector3 center)
        {
            if (container == null) return;
            for (int i = 0; i < 6; i++)
            {
                float angle = i * (Mathf.PI * 2f / 6f);
                Vector3 vel = new Vector3(Mathf.Cos(angle) * 2.2f, 2.6f + (i % 3) * 0.5f, Mathf.Sin(angle) * 2.2f);
                Transform chip = Primitive(container, "碎木屑", WarmPlank,
                    center + Vector3.up * 0.6f, new Vector3(0.16f, 0.04f, 0.08f));
                _splinters.Add((chip, vel, 0.55f));
            }
        }

        private void StepWoodSplinters(float dt)
        {
            if (dt <= 0f || _splinters.Count == 0) return;
            for (int i = _splinters.Count - 1; i >= 0; i--)
            {
                (Transform tr, Vector3 vel, float life) item = _splinters[i];
                if (item.tr == null)
                {
                    _splinters.RemoveAt(i);
                    continue;
                }
                item.life -= dt;
                if (item.life <= 0f)
                {
                    DestroySafe(item.tr.gameObject);
                    _splinters.RemoveAt(i);
                    continue;
                }
                item.vel += Vector3.down * (9.8f * dt);
                item.tr.position += item.vel * dt;
                item.tr.Rotate(240f * dt, 180f * dt, 0f);
                _splinters[i] = item;
            }
        }

        private Transform BuildHumanoidSimple(Transform parent, string name, Vector3 localPos, Color32 coat, float yaw, float scale)
        {
            Transform node = CreateNode(parent, name, localPos);
            node.localRotation = Quaternion.Euler(0f, yaw, 0f);
            node.localScale = Vector3.one * scale;
            Primitive(node, "下摆", coat, new Vector3(0f, 0.54f, 0f), new Vector3(0.46f, 0.50f, 0.34f), PrimitiveType.Cylinder);
            Primitive(node, "上身", coat, new Vector3(0f, 1.12f, 0f), new Vector3(0.50f, 0.58f, 0.36f));
            Primitive(node, "头部", SkinTone, new Vector3(0f, 1.58f, 0.02f), new Vector3(0.28f, 0.32f, 0.28f), PrimitiveType.Sphere);
            Primitive(node, "发髻", InkDark, new Vector3(0f, 1.76f, -0.04f), new Vector3(0.14f, 0.14f, 0.14f), PrimitiveType.Sphere);
            return node;
        }

        private Transform Primitive(
            Transform parent,
            string name,
            Color32 color,
            Vector3 localPosition,
            Vector3 localScale,
            PrimitiveType shape = PrimitiveType.Cube,
            bool keepCollider = false)
        {
            GameObject go = GameObject.CreatePrimitive(shape);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null && !keepCollider)
                col.enabled = false;

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null)
                renderer.sharedMaterial = GetOrCreateMaterial(color);

            return go.transform;
        }

        private Material GetOrCreateMaterial(Color32 color)
        {
            if (_materials.TryGetValue(color, out Material existing) && IsValidNonMagentaMaterial(existing))
                return existing;

            var mat = new Material(ResolvedShader)
            {
                name = $"Shizilou_Mat_{color.r:X2}{color.g:X2}{color.b:X2}",
                color = color
            };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.16f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.16f);
            _materials[color] = mat;
            return mat;
        }

        private static Transform CreateNode(Transform parent, string name, Vector3 localPosition)
        {
            Transform tr = new GameObject(name).transform;
            if (parent != null)
                tr.SetParent(parent, false);
            tr.localPosition = localPosition;
            return tr;
        }

        private static void SetActiveSafe(Transform tr, bool active)
        {
            if (tr != null && tr.gameObject.activeSelf != active)
                tr.gameObject.SetActive(active);
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        public void Dispose()
        {
            foreach (Material mat in _materials.Values)
            {
                if (mat != null)
                    DestroySafe(mat);
            }
            _materials.Clear();
            _projectileVisuals.Clear();
            _splinters.Clear();
        }
    }
}

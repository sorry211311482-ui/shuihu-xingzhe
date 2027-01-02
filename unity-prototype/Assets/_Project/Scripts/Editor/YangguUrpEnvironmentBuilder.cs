#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Xingzhe.Arena;

namespace Xingzhe.Editor
{
    public sealed partial class JingyanggangSceneBuilder
    {
        private YangguUrpMaterialLibrary _yangguMaterials;
        private YangguMicroDynamics _yangguDynamics;
        private YangguUrpAtmosphere _yangguAtmosphere;

        private void EnhanceYangguStreetPaving(Transform street, Transform pavingTransform)
        {
            EnsureYangguMaterialLibrary();
            if (pavingTransform != null)
            {
                var mr = pavingTransform.GetComponent<MeshRenderer>();
                if (mr != null)
                    _yangguMaterials.UpgradeStreetPavingMaterials(mr);
            }
        }

        private void EnhanceYangguUrpEnvironment(JingyanggangDriver driver)
        {
            if (town == null || driver == null) return;
            EnsureProjectUrpPipelineAsset(assignGraphicsSettings: true);
            EnsureYangguMaterialLibrary();

            // 1. Upgrade existing primitives & imported FBX models (Street.fbx, Carry.fbx, Bowl0-2.fbx, Silver.fbx) to URP PBR.
            var paving = town.Find("紫石街 · 旧石错缝");
            if (paving != null)
                _yangguMaterials.UpgradeStreetPavingMaterials(paving.GetComponent<MeshRenderer>());
            _yangguMaterials.UpgradeYangguTownHierarchy(town);

            // 2. Attach Yanggu civic micro-dynamics & smooth outdoor/indoor URP atmosphere controller.
            _yangguDynamics = driver.gameObject.GetComponent<YangguMicroDynamics>();
            if (_yangguDynamics == null)
                _yangguDynamics = driver.gameObject.AddComponent<YangguMicroDynamics>();

            _yangguAtmosphere = driver.gameObject.GetComponent<YangguUrpAtmosphere>();
            if (_yangguAtmosphere == null)
                _yangguAtmosphere = driver.gameObject.AddComponent<YangguUrpAtmosphere>();

            Camera mainCam = driver.View != null ? driver.View.GetComponent<Camera>() : Camera.main;
            Light mainSun = FindDirectionalSun();
            _yangguDynamics.BindTargets(driver.Hero, mainCam);

            // 3. Assemble Northern-Song architectural facade details, road shoulders, distant city horizon & Wu House indoor details.
            var civicRoot = new GameObject("阳谷县 · URP市井风貌").transform;
            civicRoot.SetParent(town, false);

            BuildCountyYamenAndSouthStreet(civicRoot);
            BuildZishiStreetMarketDetails(civicRoot);
            BuildStreetHorizonSilhouettes(civicRoot);
            BuildWuHouseIndoorDetails(civicRoot, driver);

            // 4. Guarantee zero decorative colliders anywhere in Yanggu Town & Wu House.
            StripDecorativeColliders(town);

            _yangguAtmosphere.Configure(driver, mainSun, mainCam, _yangguDynamics);
        }

        private void EnsureYangguMaterialLibrary()
        {
            if (_yangguMaterials != null) return;

            const string texDir = "Assets/_Project/Models/Yanggu/";
            var normalImp = AssetImporter.GetAtPath(texDir + "GneissNormal.png") as TextureImporter;
            if (normalImp != null && normalImp.textureType != TextureImporterType.NormalMap)
            {
                normalImp.textureType = TextureImporterType.NormalMap;
                normalImp.SaveAndReimport();
            }

            var ext = new YangguExternalTextures
            {
                GneissAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "Gneiss.png"),
                GneissNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "GneissNormal.png"),
                SiltAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "Silt.png")
            };
            _yangguMaterials = new YangguUrpMaterialLibrary(ext);
        }

        private static Light FindDirectionalSun()
        {
            foreach (var l in Object.FindObjectsByType<Light>())
                if (l != null && l.type == LightType.Directional) return l;
            return RenderSettings.sun;
        }

        // ==================== 1. COUNTY YAMEN & SOUTH STREET (z = -2 .. 38) ====================

        private void BuildCountyYamenAndSouthStreet(Transform parent)
        {
            var southRoot = new GameObject("县衙南街 · 建筑与路面过渡").transform;
            southRoot.SetParent(parent, false);

            Material stoneSlab = _yangguMaterials.Get(YangguSurfaceKind.BluestoneSlab);
            Material stoneCurb = _yangguMaterials.Get(YangguSurfaceKind.BluestoneCurb);
            Material siltMat = _yangguMaterials.Get(YangguSurfaceKind.RoadShoulderSilt);
            Material brickMat = _yangguMaterials.Get(YangguSurfaceKind.CityGrayBrick);
            Material dadoMat = _yangguMaterials.Get(YangguSurfaceKind.MossyDampDado);
            Material tileMat = _yangguMaterials.Get(YangguSurfaceKind.BlueBlackRoofTile);
            Material timberMat = _yangguMaterials.Get(YangguSurfaceKind.AgedElmTimber);
            Material latticeMat = _yangguMaterials.Get(YangguSurfaceKind.LatticeWindowWood);
            Material vermilionMat = _yangguMaterials.Get(YangguSurfaceKind.VermilionLacquer);
            Material paperMat = _yangguMaterials.Get(YangguSurfaceKind.TranslucentWindowPaper);

            // Continuous bluestone civic avenue & compacted earth shoulders from County Yamen (z=-2) to Zishi Street (z=38.5)
            YangguDecor(southRoot, "南街中轴御路石板", stoneSlab, PrimitiveType.Cube,
                new Vector3(0f, -0.022f, 18.0f), new Vector3(4.36f, 0.024f, 40.5f));
            foreach (int side in new[] { -1, 1 })
            {
                YangguDecor(southRoot, "南街路缘条石", stoneCurb, PrimitiveType.Cube,
                    new Vector3(side * 2.30f, -0.014f, 18.0f), new Vector3(0.24f, 0.032f, 40.5f));
                YangguDecor(southRoot, "南街路肩夯土", siltMat, PrimitiveType.Cube,
                    new Vector3(side * 6.20f, -0.030f, 18.0f), new Vector3(7.60f, 0.022f, 42.0f));
            }

            // Schoolyard (z = 32) compacted sand arena & bluestone kerb ring (flat y <= -0.008m, zero interference with sparring)
            YangguDecor(southRoot, "校场黄土坪", siltMat, PrimitiveType.Cylinder,
                new Vector3(0f, -0.018f, 32f), new Vector3(13.2f, 0.012f, 13.2f));

            // County Yamen gate vermilion pillars, stone drum plinths, grievance drum & official screen (outside |x| <= 2.3m)
            foreach (int side in new[] { -1, 1 })
            {
                YangguDecor(southRoot, "县衙朱漆门柱", vermilionMat, PrimitiveType.Cylinder,
                    new Vector3(side * 2.75f, 1.85f, 2.85f), new Vector3(0.34f, 1.85f, 0.34f));
                YangguDecor(southRoot, "门前抱鼓石", stoneCurb, PrimitiveType.Cylinder,
                    new Vector3(side * 2.75f, 0.32f, 2.35f), new Vector3(0.52f, 0.32f, 0.52f));
                CreateHangingRedLantern(southRoot, "县衙檐灯",
                    new Vector3(side * 2.42f, 3.18f, 2.65f), phase: side * 0.8f, intensity: 1.05f, range: 5.5f);
            }
            YangguDecor(southRoot, "县衙门楼飞檐", tileMat, PrimitiveType.Cube,
                new Vector3(0f, 4.18f, 2.85f), new Vector3(6.8f, 0.24f, 1.45f));
            YangguDecor(southRoot, "县衙正脊", stoneCurb, PrimitiveType.Cube,
                new Vector3(0f, 4.38f, 2.85f), new Vector3(7.1f, 0.18f, 0.28f));

            // Grievance drum stand (x = 3.35, z = 6.6) & Yamen proclamation screen (x = -3.45, z = 6.6)
            YangguDecor(southRoot, "登闻鼓架", vermilionMat, PrimitiveType.Cube,
                new Vector3(3.35f, 0.72f, 6.6f), new Vector3(0.68f, 1.44f, 0.56f));
            var drum = YangguDecor(southRoot, "登闻鼓", paperMat, PrimitiveType.Cylinder,
                new Vector3(3.35f, 1.32f, 6.6f), new Vector3(0.58f, 0.24f, 0.58f));
            drum.localRotation = Quaternion.Euler(0f, 0f, 90f);

            YangguDecor(southRoot, "榜棚木框", timberMat, PrimitiveType.Cube,
                new Vector3(-3.45f, 1.25f, 6.6f), new Vector3(0.18f, 2.35f, 1.95f));
            YangguDecor(southRoot, "榜棚瓦顶", tileMat, PrimitiveType.Cube,
                new Vector3(-3.45f, 2.48f, 6.6f), new Vector3(0.75f, 0.14f, 2.25f));
            YangguDecor(southRoot, "县衙告示纸", paperMat, PrimitiveType.Cube,
                new Vector3(-3.34f, 1.42f, 6.6f), new Vector3(0.03f, 1.05f, 1.42f));

            // Magistrate desk dossier & seal details (at x = -2.72..-2.15, leaving Silver at (-1.65, 1.09, 11.8) completely untouched)
            YangguDecor(southRoot, "公案卷宗", paperMat, PrimitiveType.Cube,
                new Vector3(-2.68f, 1.10f, 12.15f), new Vector3(0.42f, 0.05f, 0.30f));
            YangguDecor(southRoot, "惊堂木与官印", vermilionMat, PrimitiveType.Cube,
                new Vector3(-2.22f, 1.11f, 12.24f), new Vector3(0.14f, 0.07f, 0.09f));

            // Upgrade South Street 4 houses (x = ±7, z = 11 depth 9; x = ±7, z = 19 depth 6) with mossy dado, eave skirts & corbels
            foreach (int side in new[] { -1, 1 })
            {
                DecorateSouthStreetHouseFacade(southRoot, side * 7f, 11f, 9f, side, dadoMat, tileMat, timberMat, latticeMat, brickMat);
                DecorateSouthStreetHouseFacade(southRoot, side * 7f, 19f, 6f, side, dadoMat, tileMat, timberMat, latticeMat, brickMat);
            }
        }

        private void DecorateSouthStreetHouseFacade(Transform parent, float x, float z, float depth, int side,
            Material dadoMat, Material tileMat, Material timberMat, Material latticeMat, Material brickMat)
        {
            float frontX = x - side * 2.03f;
            // Damp mossy dado band along street-facing base
            YangguDecor(parent, "潮湿墙裙苔痕", dadoMat, PrimitiveType.Cube,
                new Vector3(frontX, 0.42f, z), new Vector3(0.12f, 0.78f, depth + 0.06f));
            // Projecting lower eave canopy & carved bracket corbels
            var canopy = YangguDecor(parent, "门脸滴水披檐", tileMat, PrimitiveType.Cube,
                new Vector3(x - side * 2.48f, 2.74f, z), new Vector3(0.95f, 0.11f, depth + 0.35f));
            canopy.localRotation = Quaternion.Euler(0f, 0f, side * 14f);

            for (int k = -1; k <= 1; k++)
            {
                YangguDecor(parent, "榆木斗拱雀替", timberMat, PrimitiveType.Cube,
                    new Vector3(x - side * 2.20f, 2.52f, z + k * (depth * 0.34f)), new Vector3(0.36f, 0.22f, 0.14f));
            }
            // Recessed lattice window sill & lintel
            YangguDecor(parent, "槛窗上下框", latticeMat, PrimitiveType.Cube,
                new Vector3(x - side * 2.13f, 1.41f, z), new Vector3(0.14f, 0.07f, 1.82f));
            YangguDecor(parent, "槛窗上楣", latticeMat, PrimitiveType.Cube,
                new Vector3(x - side * 2.13f, 2.29f, z), new Vector3(0.14f, 0.07f, 1.82f));
            // Gable end fire-wall coping (马头墙压顶)
            foreach (int end in new[] { -1, 1 })
            {
                YangguDecor(parent, "山墙砖脊", brickMat, PrimitiveType.Cube,
                    new Vector3(x, 3.35f, z + end * (depth * 0.5f + 0.08f)), new Vector3(4.15f, 0.45f, 0.18f));
            }
        }

        // ==================== 2. ZISHI STREET MARKET & HANGINGS (z = 38 .. 84) ====================

        private void BuildZishiStreetMarketDetails(Transform parent)
        {
            var marketRoot = new GameObject("紫石街 · 店招幌子与檐灯").transform;
            marketRoot.SetParent(parent, false);

            Material siltMat = _yangguMaterials.Get(YangguSurfaceKind.RoadShoulderSilt);
            Material dadoMat = _yangguMaterials.Get(YangguSurfaceKind.MossyDampDado);
            Material stoneCurb = _yangguMaterials.Get(YangguSurfaceKind.BluestoneCurb);
            Material timberMat = _yangguMaterials.Get(YangguSurfaceKind.AgedElmTimber);
            Material bambooMat = _yangguMaterials.Get(YangguSurfaceKind.WovenBambooSteamer);
            Material doughMat = _yangguMaterials.Get(YangguSurfaceKind.SteamedCakeDough);
            Material indigoBanner = _yangguMaterials.Get(YangguSurfaceKind.ShopBannerIndigo);
            Material saffronBanner = _yangguMaterials.Get(YangguSurfaceKind.ShopBannerSaffron);
            Material crimsonBanner = _yangguMaterials.Get(YangguSurfaceKind.ShopBannerCrimson);
            Material hempBanner = _yangguMaterials.Get(YangguSurfaceKind.ShopBannerHemp);

            // Smooth road-shoulder compacted earth & damp stone plinth skirting flanking Zishi Street (z = 36..86)
            foreach (int side in new[] { -1, 1 })
            {
                YangguDecor(marketRoot, "紫石街路肩泥土过渡", siltMat, PrimitiveType.Cube,
                    new Vector3(side * 3.55f, -0.020f, 61.0f), new Vector3(2.65f, 0.020f, 50.0f));
                YangguDecor(marketRoot, "沿街青石排水沟缘", stoneCurb, PrimitiveType.Cube,
                    new Vector3(side * 2.34f, -0.013f, 60.0f), new Vector3(0.14f, 0.024f, 46.0f));
                YangguDecor(marketRoot, "沿街潮湿墙裙基座", dadoMat, PrimitiveType.Cube,
                    new Vector3(side * 3.92f, 0.20f, 60.0f), new Vector3(0.24f, 0.42f, 44.0f));
            }

            // Swaying woven fabric shop banners ("餅 / 米 / 茶 / 鞋 / 飯 / 酒") elevated at y = 3.05..3.42m, |x| >= 2.42m,
            // staggered along Z between Street.fbx's wooden plaques so banners punctuate the street rhythm cleanly.
            CreateShopBanner(marketRoot, "炊饼布招", "香餅", saffronBanner, timberMat, new Vector3(-2.46f, 3.16f, 56.2f), -1, phase: 0.3f);
            CreateShopBanner(marketRoot, "米铺布招", "新米", hempBanner, timberMat, new Vector3(2.46f, 3.16f, 56.6f), 1, phase: 1.4f);
            CreateShopBanner(marketRoot, "茶坊茶幌", "香茶", indigoBanner, timberMat, new Vector3(-2.52f, 3.14f, 67.4f), -1, phase: 2.5f);
            CreateShopBanner(marketRoot, "补鞋布招", "修鞋", hempBanner, timberMat, new Vector3(2.52f, 3.14f, 67.0f), 1, phase: 3.6f);
            CreateShopBanner(marketRoot, "饭铺布招", "熱飯", saffronBanner, timberMat, new Vector3(2.46f, 3.20f, 77.2f), 1, phase: 4.7f);
            CreateShopBanner(marketRoot, "狮子楼酒旗", "美酒", crimsonBanner, timberMat, new Vector3(-2.48f, 3.42f, 79.4f), -1, phase: 5.5f, isWinePennant: true);

            // Warm Song red silk lanterns along Zishi Street (including Wu House eave z = 71.35 matching "陪哥哥走到红灯下")
            CreateHangingRedLantern(marketRoot, "饼铺檐灯",
                new Vector3(-2.22f, 2.92f, 56.6f), phase: 0.6f, intensity: 1.25f, range: 6.2f);
            CreateHangingRedLantern(marketRoot, "茶坊补鞋街灯",
                new Vector3(2.24f, 2.92f, 65.0f), phase: 1.9f, intensity: 1.18f, range: 6.0f);
            CreateHangingRedLantern(marketRoot, "武家门首红灯笼",
                new Vector3(-2.06f, 2.94f, 71.35f), phase: 3.1f, intensity: 1.45f, range: 6.8f);
            CreateHangingRedLantern(marketRoot, "狮子楼檐灯",
                new Vector3(2.16f, 3.06f, 80.8f), phase: 4.2f, intensity: 1.30f, range: 6.5f);

            // Side-tucked tactile market props (strictly at |x| >= 2.82m, zero colliders)
            // Flatbread bakery side steamer stack (x = -2.88, z = 56.8)
            YangguDecor(marketRoot, "饼铺木架", timberMat, PrimitiveType.Cube,
                new Vector3(-2.88f, 0.42f, 56.8f), new Vector3(0.68f, 0.84f, 0.92f));
            for (int tier = 0; tier < 3; tier++)
            {
                YangguDecor(marketRoot, "竹编蒸笼屉", bambooMat, PrimitiveType.Cylinder,
                    new Vector3(-2.88f, 0.92f + tier * 0.14f, 56.8f), new Vector3(0.52f, 0.065f, 0.52f));
            }
            YangguDecor(marketRoot, "新出笼炊饼", doughMat, PrimitiveType.Cylinder,
                new Vector3(-2.88f, 0.88f, 57.12f), new Vector3(0.24f, 0.028f, 0.24f));

            // Cobbler sewing basket & wooden shoe-last beside the runtime pastry delivery spot (local (2.99, 0.898, 64.34))
            YangguDecor(marketRoot, "鞋匠针线竹筐", bambooMat, PrimitiveType.Cylinder,
                new Vector3(3.08f, 0.94f, 64.72f), new Vector3(0.36f, 0.08f, 0.36f));
            YangguDecor(marketRoot, "补鞋木楦", timberMat, PrimitiveType.Cube,
                new Vector3(2.94f, 0.92f, 64.02f), new Vector3(0.11f, 0.07f, 0.24f));
        }

        private void CreateShopBanner(Transform parent, string label, string glyph, Material clothMat, Material timberMat,
            Vector3 worldLocalPos, int side, float phase, bool isWinePennant = false)
        {
            var holder = new GameObject(label + "挂臂").transform;
            holder.SetParent(parent, false);
            holder.localPosition = worldLocalPos;

            YangguDecor(holder, "挑杆", timberMat, PrimitiveType.Cube,
                new Vector3(side * 0.32f, 0.18f, 0f), new Vector3(0.82f, 0.06f, 0.06f));

            var pivot = new GameObject(label).transform;
            pivot.SetParent(holder, false);
            pivot.localPosition = new Vector3(-side * 0.04f, 0.15f, 0f);

            float h = isWinePennant ? 1.18f : 0.92f;
            float w = isWinePennant ? 0.50f : 0.44f;
            YangguDecor(pivot, "幌布", clothMat, PrimitiveType.Cube,
                new Vector3(0f, -h * 0.5f, 0f), new Vector3(0.025f, h, w));
            YangguDecor(pivot, "幌坠横木", timberMat, PrimitiveType.Cube,
                new Vector3(0f, -h, 0f), new Vector3(0.04f, 0.04f, w + 0.06f));

            AddBannerGlyph(pivot, glyph, new Vector3(side > 0 ? -0.022f : 0.022f, -h * 0.48f, 0f),
                yaw: side > 0 ? 90f : -90f, size: 0.28f);

            _yangguDynamics?.RegisterSwayNode(
                pivot,
                isWinePennant ? YangguSwayKind.WinePennant : YangguSwayKind.ShopBanner,
                phase: phase,
                amplitudeDegrees: isWinePennant ? 8.5f : 6.2f,
                frequency: isWinePennant ? 1.85f : 1.55f);
        }

        private void CreateHangingRedLantern(Transform parent, string label, Vector3 localPos,
            float phase, float intensity, float range)
        {
            Material timberMat = _yangguMaterials.Get(YangguSurfaceKind.AgedElmTimber);
            Material lanternMat = _yangguMaterials.Get(YangguSurfaceKind.WarmRedLantern);

            var mount = new GameObject(label + "挂座").transform;
            mount.SetParent(parent, false);
            mount.localPosition = localPos;

            float side = localPos.x >= 0f ? 1f : -1f;
            YangguDecor(mount, "灯臂", timberMat, PrimitiveType.Cube,
                new Vector3(side * 0.24f, 0.24f, 0f), new Vector3(0.56f, 0.05f, 0.05f));

            var pivot = new GameObject(label).transform;
            pivot.SetParent(mount, false);
            pivot.localPosition = new Vector3(0f, 0.22f, 0f);

            YangguDecor(pivot, "吊绳", timberMat, PrimitiveType.Cylinder,
                new Vector3(0f, -0.09f, 0f), new Vector3(0.02f, 0.09f, 0.02f));
            var body = YangguDecor(pivot, "红灯笼罩", lanternMat, PrimitiveType.Sphere,
                new Vector3(0f, -0.30f, 0f), new Vector3(0.34f, 0.40f, 0.34f));
            var bodyRenderer = body.GetComponent<Renderer>();
            YangguDecor(pivot, "上灯箍", timberMat, PrimitiveType.Cylinder,
                new Vector3(0f, -0.13f, 0f), new Vector3(0.20f, 0.025f, 0.20f));
            YangguDecor(pivot, "下灯箍", timberMat, PrimitiveType.Cylinder,
                new Vector3(0f, -0.47f, 0f), new Vector3(0.18f, 0.025f, 0.18f));

            var lightGo = new GameObject(label + "点光");
            lightGo.transform.SetParent(pivot, false);
            lightGo.transform.localPosition = new Vector3(0f, -0.32f, 0f);
            var pointLight = lightGo.AddComponent<Light>();
            pointLight.type = LightType.Point;
            pointLight.color = new Color(1.00f, 0.68f, 0.34f);
            pointLight.intensity = intensity;
            pointLight.range = range;
            pointLight.shadows = LightShadows.None;

            _yangguDynamics?.RegisterSwayNode(pivot, YangguSwayKind.HangingLantern, phase, 4.8f, 1.45f);
            _yangguDynamics?.RegisterAccentLight(pointLight, bodyRenderer, intensity, intensity * 0.12f, 2.2f, phase, group: 0);
        }

        // ==================== 3. DISTANT CITY GATEHOUSE & ROOF-RIDGE HORIZON (z = 84 .. 114 & z = -14 .. -4) ====================

        private void BuildStreetHorizonSilhouettes(Transform parent)
        {
            var horizonRoot = new GameObject("街尾远景城楼与薄霭景深").transform;
            horizonRoot.SetParent(parent, false);

            Material stoneSlab = _yangguMaterials.Get(YangguSurfaceKind.BluestoneSlab);
            Material nearSilhouette = _yangguMaterials.Get(YangguSurfaceKind.DistantCitySilhouetteNear);
            Material farSilhouette = _yangguMaterials.Get(YangguSurfaceKind.DistantCitySilhouetteFar);
            Material brickMat = _yangguMaterials.Get(YangguSurfaceKind.CityGrayBrick);
            Material plasterMat = _yangguMaterials.Get(YangguSurfaceKind.WhiteLimePlaster);

            // North street continuation beyond Lion Tower (z = 82..104) so the street never cuts off in mid-air!
            YangguDecor(horizonRoot, "北街延伸石道", stoneSlab, PrimitiveType.Cube,
                new Vector3(0f, -0.025f, 93.0f), new Vector3(5.2f, 0.02f, 22.0f));

            foreach (int side in new[] { -1, 1 })
            {
                for (int b = 0; b < 3; b++)
                {
                    float bz = 87.0f + b * 5.2f;
                    float bh = 4.2f - b * 0.35f;
                    YangguDecor(horizonRoot, "远景街坊墙体", b % 2 == 0 ? plasterMat : brickMat, PrimitiveType.Cube,
                        new Vector3(side * (4.6f + b * 0.25f), bh * 0.5f, bz), new Vector3(3.6f, bh, 4.6f));
                    var roof = YangguDecor(horizonRoot, "远景重檐屋坡", nearSilhouette, PrimitiveType.Cube,
                        new Vector3(side * (4.4f + b * 0.25f), bh + 0.45f, bz), new Vector3(4.2f, 0.24f, 5.1f));
                    roof.localRotation = Quaternion.Euler(0f, 0f, side * 17f);
                }
            }

            // North Horizon Focal Point: Yanggu City Gate Watchtower Silhouette (远景阳谷北城楼剪影 at z = 100.5, rising above Lion Tower!)
            YangguDecor(horizonRoot, "远景城墙台基", brickMat, PrimitiveType.Cube,
                new Vector3(0f, 3.60f, 100.5f), new Vector3(26.0f, 7.2f, 3.4f));
            YangguDecor(horizonRoot, "远景城门券洞", nearSilhouette, PrimitiveType.Cube,
                new Vector3(0f, 1.85f, 98.75f), new Vector3(3.2f, 3.7f, 0.25f));
            // Two-tiered Northern-Song watchtower superstructure rising cleanly into the misty skyline above Lion Tower
            YangguDecor(horizonRoot, "远景城楼下层", nearSilhouette, PrimitiveType.Cube,
                new Vector3(0f, 8.45f, 100.5f), new Vector3(11.2f, 2.6f, 3.4f));
            YangguDecor(horizonRoot, "远景城楼下檐", nearSilhouette, PrimitiveType.Cube,
                new Vector3(0f, 9.90f, 100.5f), new Vector3(14.2f, 0.36f, 4.4f));
            YangguDecor(horizonRoot, "远景城楼上层", farSilhouette, PrimitiveType.Cube,
                new Vector3(0f, 11.25f, 100.5f), new Vector3(8.2f, 2.3f, 2.8f));
            YangguDecor(horizonRoot, "远景城楼飞檐屋脊", farSilhouette, PrimitiveType.Cube,
                new Vector3(0f, 12.55f, 100.5f), new Vector3(11.0f, 0.42f, 3.8f));
            YangguDecor(horizonRoot, "远景城楼正脊鸱吻", farSilhouette, PrimitiveType.Cube,
                new Vector3(0f, 13.02f, 100.5f), new Vector3(11.6f, 0.32f, 0.42f));

            // Far layered skyline roof ridges & distant Song pagoda silhouette (z = 109)
            for (int k = -2; k <= 2; k++)
            {
                if (k == 0) continue;
                YangguDecor(horizonRoot, "远景层叠屋脊剪影", farSilhouette, PrimitiveType.Cube,
                    new Vector3(k * 6.4f, 5.2f + Mathf.Abs(k) * 0.6f, 109.0f), new Vector3(5.6f, 5.4f, 2.6f));
            }

            // Soft translucent atmospheric street-end haze veil (z = 99.5)
            Shader mistShader = Resources.Load<Shader>("Jingyanggang/JingyangForestParticles")
                                ?? Shader.Find("Xingzhe/JingyangForestParticles");
            if (mistShader != null)
            {
                var hazeMat = new Material(mistShader) { name = "Yanggu_StreetHorizonHaze" };
                if (hazeMat.HasProperty("_LeafMode")) hazeMat.SetFloat("_LeafMode", 0f);
                if (hazeMat.HasProperty("_Softness")) hazeMat.SetFloat("_Softness", 1.5f);
                if (hazeMat.HasProperty("_Tint")) hazeMat.SetColor("_Tint", new Color(0.88f, 0.83f, 0.74f, 0.22f));

                var hazeQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                hazeQuad.name = "街尾薄霭景深层";
                Object.DestroyImmediate(hazeQuad.GetComponent<Collider>());
                hazeQuad.transform.SetParent(horizonRoot, false);
                hazeQuad.transform.localPosition = new Vector3(0f, 3.4f, 101.0f);
                hazeQuad.transform.localScale = new Vector3(18.0f, 8.5f, 1f);
                var mr = hazeQuad.GetComponent<MeshRenderer>();
                mr.sharedMaterial = hazeMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // South backdrop behind County Yamen (z = -10) for Street.Morning return walk (-Z sightline)
            YangguDecor(horizonRoot, "南端远景照壁院墙", brickMat, PrimitiveType.Cube,
                new Vector3(0f, 1.95f, -9.5f), new Vector3(16.0f, 3.9f, 0.55f));
            YangguDecor(horizonRoot, "南端照壁瓦脊", nearSilhouette, PrimitiveType.Cube,
                new Vector3(0f, 4.05f, -9.5f), new Vector3(16.6f, 0.28f, 0.88f));
        }

        // ==================== 4. WU HOUSE MAIN HALL INDOOR (local x = 26.5..33.5, world x = 126.5..133.5, z = 0.6..8.0) ====================
        // STRICT CLEARANCE REDLINE:
        // - South side (z <= 0.6) and top ceiling remain completely open for overhead gameplay camera (130, 6.7, -2.2) -> (130, 0.7, 4.0),
        //   TableShotT1 / ChopsticksLook camera around (128.3, 0.93..1.52, 0.72..2.28), and LeaveDoorLook doorway crack camera (130.57, 1.23, 0.12..2.28).
        // - Stove counter region x = 29.2..30.8, y = 1.0, z = 6.4..6.9 stays flat & clear for Bowls[0..2].

        private void BuildWuHouseIndoorDetails(Transform parent, JingyanggangDriver driver)
        {
            var indoorRoot = new GameObject("武家堂屋 · 室内木构与暖光").transform;
            indoorRoot.SetParent(parent, false);

            Material elmMat = _yangguMaterials.Get(YangguSurfaceKind.AgedElmTimber);
            Material latticeMat = _yangguMaterials.Get(YangguSurfaceKind.LatticeWindowWood);
            Material dadoMat = _yangguMaterials.Get(YangguSurfaceKind.MossyDampDado);
            Material hearthBrick = _yangguMaterials.Get(YangguSurfaceKind.KitchenHearthBrick);
            Material emberMat = _yangguMaterials.Get(YangguSurfaceKind.HearthEmberGlow);
            Material ironMat = _yangguMaterials.Get(YangguSurfaceKind.CastIronWok);
            Material bambooMat = _yangguMaterials.Get(YangguSurfaceKind.WovenBambooSteamer);
            Material ceramicMat = _yangguMaterials.Get(YangguSurfaceKind.CoarseCeramicBowl);

            // 1. Refine Square Table ("桌身" under driver.Table) from solid block into authentic Song 4-legged table (exact tabletop y = 0.80m!)
            if (driver.Table != null)
            {
                Transform body = driver.Table.Find("桌身");
                if (body != null)
                {
                    body.localPosition = new Vector3(0f, 0.76f, 0f);
                    body.localScale = new Vector3(1.60f, 0.08f, 1.60f);
                }
                foreach (int sx in new[] { -1, 1 })
                {
                    foreach (int sz in new[] { -1, 1 })
                    {
                        YangguDecor(driver.Table, "方桌立腿", elmMat, PrimitiveType.Cube,
                            new Vector3(sx * 0.68f, 0.37f, sz * 0.68f), new Vector3(0.095f, 0.74f, 0.095f));
                    }
                    YangguDecor(driver.Table, "桌枨横档", latticeMat, PrimitiveType.Cube,
                        new Vector3(0f, 0.65f, sx * 0.68f), new Vector3(1.30f, 0.055f, 0.05f));
                    YangguDecor(driver.Table, "桌枨纵档", latticeMat, PrimitiveType.Cube,
                        new Vector3(sx * 0.68f, 0.65f, 0f), new Vector3(0.05f, 0.055f, 1.30f));
                }
            }

            // 2. Flush wall pilasters, skirting dado & 3-wall tie-beams (protrusion <= 0.12m against x=26.5, x=33.5, z=8.0 walls)
            YangguDecor(indoorRoot, "后墙墙裙", dadoMat, PrimitiveType.Cube,
                new Vector3(30.0f, 0.28f, 7.88f), new Vector3(6.85f, 0.56f, 0.06f));
            YangguDecor(indoorRoot, "后墙额枋横梁", elmMat, PrimitiveType.Cube,
                new Vector3(30.0f, 3.44f, 7.84f), new Vector3(6.90f, 0.20f, 0.16f));

            foreach (int side in new[] { -1, 1 })
            {
                float wx = 30.0f + side * 3.38f;
                YangguDecor(indoorRoot, "侧墙墙裙", dadoMat, PrimitiveType.Cube,
                    new Vector3(wx, 0.28f, 4.2f), new Vector3(0.06f, 0.56f, 7.4f));
                YangguDecor(indoorRoot, "侧墙圈梁", elmMat, PrimitiveType.Cube,
                    new Vector3(wx, 3.44f, 4.2f), new Vector3(0.16f, 0.20f, 7.4f));
                YangguDecor(indoorRoot, "堂屋贴墙角柱", elmMat, PrimitiveType.Cube,
                    new Vector3(wx, 1.80f, 7.82f), new Vector3(0.18f, 3.60f, 0.18f));
                YangguDecor(indoorRoot, "堂屋中段贴墙柱", elmMat, PrimitiveType.Cube,
                    new Vector3(wx, 1.80f, 4.40f), new Vector3(0.15f, 3.60f, 0.15f));
            }

            // 3. West Lattice Mullion Window Frame around driver.WindowPaper (26.63, 1.62, 3.0) + Horizontal Mullions
            YangguDecor(indoorRoot, "槛窗下台板", latticeMat, PrimitiveType.Cube,
                new Vector3(26.66f, 1.15f, 3.0f), new Vector3(0.12f, 0.06f, 1.28f));
            YangguDecor(indoorRoot, "槛窗上楣框", latticeMat, PrimitiveType.Cube,
                new Vector3(26.66f, 2.09f, 3.0f), new Vector3(0.12f, 0.06f, 1.28f));
            for (int r = -1; r <= 1; r++)
            {
                YangguDecor(indoorRoot, "堂屋横窗棂", latticeMat, PrimitiveType.Cube,
                    new Vector3(26.65f, 1.62f + r * 0.26f, 3.0f), new Vector3(0.04f, 0.035f, 1.18f));
            }

            // 4. Kitchen Stove ("后灶" at local (30, 0.5, 7)) Details — keeping x = 29.2..30.8, z = 6.4..6.9 clear for Bowls[0..2]!
            YangguDecor(indoorRoot, "灶台青石台沿", dadoMat, PrimitiveType.Cube,
                new Vector3(30.0f, 0.99f, 7.0f), new Vector3(4.08f, 0.05f, 1.26f));
            YangguDecor(indoorRoot, "铁锅", ironMat, PrimitiveType.Cylinder,
                new Vector3(31.25f, 1.03f, 7.05f), new Vector3(0.68f, 0.06f, 0.68f));
            YangguDecor(indoorRoot, "灶上竹蒸笼", bambooMat, PrimitiveType.Cylinder,
                new Vector3(31.25f, 1.14f, 7.05f), new Vector3(0.54f, 0.085f, 0.54f));
            YangguDecor(indoorRoot, "灶膛暗格", ironMat, PrimitiveType.Cube,
                new Vector3(31.15f, 0.34f, 6.39f), new Vector3(0.52f, 0.44f, 0.06f));
            var ember = YangguDecor(indoorRoot, "灶膛余火", emberMat, PrimitiveType.Sphere,
                new Vector3(31.15f, 0.24f, 6.41f), new Vector3(0.34f, 0.14f, 0.12f));
            var emberRenderer = ember.GetComponent<Renderer>();
            YangguDecor(indoorRoot, "灶墙烟道", hearthBrick, PrimitiveType.Cube,
                new Vector3(31.45f, 2.30f, 7.78f), new Vector3(0.68f, 2.55f, 0.28f));
            for (int f = 0; f < 3; f++)
            {
                var log = YangguDecor(indoorRoot, "灶边柴薪", elmMat, PrimitiveType.Cylinder,
                    new Vector3(28.45f + f * 0.13f, 0.14f, 6.32f), new Vector3(0.09f, 0.26f, 0.09f));
                log.localRotation = Quaternion.Euler(90f, 12f * f, 0f);
            }
            YangguDecor(indoorRoot, "墙挂水瓢架", latticeMat, PrimitiveType.Cube,
                new Vector3(28.6f, 1.92f, 7.86f), new Vector3(0.95f, 0.07f, 0.06f));
            YangguDecor(indoorRoot, "陶水瓮", ceramicMat, PrimitiveType.Cylinder,
                new Vector3(32.65f, 0.38f, 7.35f), new Vector3(0.54f, 0.38f, 0.54f));

            // 5. Indoor Multi-Layered URP Lights:
            // (a) Soft Cool-Daylight Lattice Window Skylight (local (27.15, 1.72, 3.0) -> world (127.15, 1.72, 3.0))
            var winLightGo = new GameObject("堂屋格栅窗天光");
            winLightGo.transform.SetParent(indoorRoot, false);
            winLightGo.transform.localPosition = new Vector3(27.15f, 1.72f, 3.0f);
            var winLight = winLightGo.AddComponent<Light>();
            winLight.type = LightType.Point;
            winLight.color = new Color(0.84f, 0.91f, 1.00f);
            winLight.intensity = 1.15f;
            winLight.range = 6.2f;
            winLight.shadows = LightShadows.None;
            _yangguDynamics?.RegisterAccentLight(winLight, null, 1.15f, 0.04f, 0.9f, 0.2f, group: 1);

            // (b) Warm Stove Hearth Fire Point Light (local (31.05, 0.88, 6.25) -> world (131.05, 0.88, 6.25))
            var hearthLightGo = new GameObject("堂屋灶台暖光");
            hearthLightGo.transform.SetParent(indoorRoot, false);
            hearthLightGo.transform.localPosition = new Vector3(31.05f, 0.88f, 6.25f);
            var hearthLight = hearthLightGo.AddComponent<Light>();
            hearthLight.type = LightType.Point;
            hearthLight.color = new Color(1.00f, 0.66f, 0.30f);
            hearthLight.intensity = 1.48f;
            hearthLight.range = 6.5f;
            hearthLight.shadows = LightShadows.None;
            _yangguDynamics?.RegisterAccentLight(hearthLight, emberRenderer, 1.48f, 0.18f, 3.4f, 1.1f, group: 2);

            // (c) Warm Table Oil-Lamp / Hall Timber Fill Light (local (28.55, 2.25, 3.35) -> world (128.55, 2.25, 3.35))
            var tableLightGo = new GameObject("堂屋案几柔暖光");
            tableLightGo.transform.SetParent(indoorRoot, false);
            tableLightGo.transform.localPosition = new Vector3(28.55f, 2.25f, 3.35f);
            var tableLight = tableLightGo.AddComponent<Light>();
            tableLight.type = LightType.Point;
            tableLight.color = new Color(1.00f, 0.82f, 0.54f);
            tableLight.intensity = 1.22f;
            tableLight.range = 6.4f;
            tableLight.shadows = LightShadows.None;
            _yangguDynamics?.RegisterAccentLight(tableLight, null, 1.22f, 0.08f, 2.1f, 2.4f, group: 2);
        }

        private static Transform YangguDecor(Transform parent, string label, Material mat, PrimitiveType shape,
            Vector3 localPos, Vector3 localScale)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = label;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        private static void AddBannerGlyph(Transform parent, string text, Vector3 localPos, float yaw, float size)
        {
            var label = new GameObject("幌字").AddComponent<TextMesh>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = localPos;
            label.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.font = Font.CreateDynamicFontFromOSFont(
                new[] { "Songti SC", "PingFang SC", "Microsoft YaHei", "Noto Serif CJK SC", "Arial" }, 64);
            var mr = label.GetComponent<MeshRenderer>();
            mr.sharedMaterial = label.font.material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            label.fontSize = 64;
            label.characterSize = size / 6.4f;
            label.text = text;
            label.color = new Color(0.96f, 0.91f, 0.78f);
        }
    }
}
#endif

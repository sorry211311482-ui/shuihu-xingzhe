using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Xingzhe.ZishiCase
{
    internal sealed class CaseWorld
    {
        static readonly Color Stone = new Color32(124, 122, 119, 255);
        static readonly Color Paving = new Color32(115, 107, 101, 255);
        static readonly Color Mortar = new Color32(91, 77, 68, 255);
        static readonly Color Plaster = new Color32(192, 165, 128, 255);
        static readonly Color Clay = new Color32(147, 113, 94, 255);
        static readonly Color Tile = new Color32(62, 68, 68, 255);
        static readonly Color Wood = new Color32(84, 56, 41, 255);
        static readonly Color Ink = new Color32(39, 42, 44, 255);
        static readonly Color Red = new Color32(141, 61, 42, 255);
        static readonly Color Paper = new Color32(226, 194, 125, 255);
        static readonly Color Blue = new Color32(69, 96, 100, 255);
        static readonly Color Skin = new Color32(176, 126, 93, 255);

        readonly Transform root;
        readonly Shader shader;
        readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        readonly Transform tokyo;
        readonly Transform yanggu;
        readonly Transform hero;
        readonly Transform[] legs = new Transform[2];
        readonly Camera lens;
        readonly Transform door;
        readonly Transform pan;
        readonly Transform yunLane;
        readonly Transform yunSteps;
        readonly Transform wang;
        readonly Transform he;
        readonly GameObject streetModel;
        readonly GameObject bowlModel;
        readonly CaseWorldUrpEnhancer urpEnhancer;
        readonly Vector3 cameraOffset = new Vector3(0, 10.9f, -11.1f);
        float stride;

        internal Camera Camera => lens;
        internal int ReusedStreetParts { get; private set; }

        internal CaseWorld(Transform parent, GameObject street, GameObject bowl)
        {
            root = parent;
            streetModel = street;
            bowlModel = bowl;
            shader = Shader.Find(GraphicsSettings.currentRenderPipeline == null ? "Standard" : "Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Unlit/Color");

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.66f, .71f, .75f);
            RenderSettings.ambientEquatorColor = new Color(.42f, .42f, .40f);
            RenderSettings.ambientGroundColor = new Color(.28f, .25f, .23f);
            var light = Child(root, "午后斜照", Vector3.zero).gameObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = new Color(1f, .88f, .73f);
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(48f, -38f, 0f);

            lens = Child(root, "疑案镜头", Vector3.zero).gameObject.AddComponent<Camera>();
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = new Color32(49, 53, 51, 255);
            lens.orthographic = true;
            lens.orthographicSize = 6.7f;
            lens.nearClipPlane = .12f;
            lens.farClipPlane = 95f;
            lens.transform.rotation = Quaternion.LookRotation(-cameraOffset);

            tokyo = Child(root, "东京驿署 · 行程占位", Vector3.zero);
            yanggu = Child(root, "阳谷县 · 紫石街", Vector3.zero);
            BuildTokyo();
            BuildStreet();
            door = BuildWuHouse();
            pan = Person(yanggu, "潘金莲", -2.95f, 18.05f, Red, .95f);
            wang = Person(yanggu, "王婆", -2.57f, 13.48f, Blue, .91f);
            yunLane = Person(yanggu, "郓哥 · 后巷", -6.65f, 14.75f, Clay, .81f);
            yunSteps = Person(yanggu, "郓哥 · 台阶", 4.9f, 4.62f, Clay, .81f);
            he = Person(yanggu, "何九叔", 4.68f, 23.05f, Blue, .99f);
            hero = Person(root, "武松 · 预览替身", 0, 0, new Color32(205, 188, 153, 255), 1.12f, legs);
            urpEnhancer = CaseWorldUrpEnhancer.Attach(this, root, tokyo, yanggu, lens, light, door, hero);
        }

        internal void SetTravel(CaseTravel travel)
        {
            tokyo.gameObject.SetActive(travel != CaseTravel.Yanggu);
            yanggu.gameObject.SetActive(travel == CaseTravel.Yanggu);
            urpEnhancer?.ApplyTravelMood(travel);
        }

        internal void UpdateCharacters(CaseSession session)
        {
            var opened = session.HasFlag(CaseSession.Knocked);
            var reported = session.HasFlag(CaseSession.Reported);
            var blocked = session.HasFlag(CaseSession.Blocked);
            door.localRotation = Quaternion.Euler(0f, opened ? -88f : 0f, 0f);
            pan.gameObject.SetActive(opened);
            wang.gameObject.SetActive(reported);
            he.gameObject.SetActive(reported);
            yunLane.gameObject.SetActive(reported && !blocked);
            yunSteps.gameObject.SetActive(blocked);
        }

        internal void Track(Vector2 position, Vector2 velocity, float seconds, bool snap)
        {
            if (velocity.sqrMagnitude > .001f)
            {
                var direction = new Vector3(velocity.x, 0, velocity.y);
                hero.rotation = Quaternion.Slerp(hero.rotation, Quaternion.LookRotation(direction), Mathf.Clamp01(seconds * 15f));
                stride += velocity.magnitude * seconds * 1.9f;
            }
            var swing = velocity.sqrMagnitude > .001f ? Mathf.Sin(stride) * 24f : 0f;
            legs[0].localRotation = Quaternion.Euler(swing, 0, 0);
            legs[1].localRotation = Quaternion.Euler(-swing, 0, 0);
            hero.position = new Vector3(position.x, 0, position.y);
            var target = hero.position + cameraOffset + new Vector3(0, 0, 1.45f);
            lens.transform.position = snap ? target : Vector3.Lerp(lens.transform.position, target, 1f - Mathf.Exp(-seconds * 9f));
        }

        void BuildTokyo()
        {
            Block(tokyo, "驿署地面", Stone, 0, -.16f, .8f, 18, .25f, 15);
            Pave(tokyo, -5.5f, 5.5f, -3f, 5f);
            House(tokyo, 0, 6.8f, 9.6f, 4.6f, Plaster, -90f);
            Table(tokyo, "交差案", 0, 4.23f, 2.55f, .8f);
            Block(tokyo, "文书", Paper, -.29f, .91f, 4.08f, .4f, .035f, .25f);
            Person(tokyo, "东京差吏", .75f, 4.35f, Blue);
            Block(tokyo, "回程路牌", Wood, 5.05f, 1.1f, 1.1f, .13f, 2.2f, .13f);
            Block(tokyo, "牌面", Paper, 5.05f, 1.8f, 1.03f, .66f, .83f, .08f);
        }

        void BuildStreet()
        {
            Block(yanggu, "巷基", Mortar, 0, -.18f, 12f, streetModel ? 38 : 24, .3f, 36);
            Pave(yanggu, -2.55f, 2.55f, -2f, 26.9f);
            Pave(yanggu, 2.55f, 5.75f, -.45f, 5.3f);
            Pave(yanggu, 2.55f, 5.3f, 7.5f, 10.7f);
            Pave(yanggu, -7.45f, -2.55f, 9.55f, 11.6f);
            Pave(yanggu, -7.45f, -4.95f, 11.6f, 15.85f);
            Pave(yanggu, 2.55f, 5.45f, 20.55f, 24.35f);

            if (!Reuse("Yamen", new Vector3(12f, 0, 1.65f), new Vector3(11.65f, 5.6f, 9.7f)))
                House(yanggu, 9.23f, 1.7f, 5.4f, 6.0f, Plaster, 90f);
            if (!Reuse("Gate", new Vector3(-8.55f, 0, 2.35f), new Vector3(7.75f, 4.8f, 12.3f)))
                House(yanggu, -5.2f, 4.85f, 5.2f, 4.5f, Clay, -90f);
            if (Reuse("Stalls", new Vector3(8f, 0, 13.8f), new Vector3(4.95f, 3.4f, 6.2f)))
                House(yanggu, 11.2f, 13.8f, 4.6f, 3.2f, Plaster, 90f);
            else
                House(yanggu, 7.81f, 13.8f, 4.6f, 4.7f, Plaster, 90f);

            House(yanggu, 7.03f, 6.2f, 4.25f, 2.6f, Clay, 90f);
            House(yanggu, -4.06f, 13.85f, 2.55f, 2.35f, Plaster, -90f);
            House(yanggu, -9.42f, 13.2f, 5.0f, 2.8f, Clay, -90f);
            House(yanggu, 6.05f, 18.45f, 4.4f, 4.2f, Clay, 90f);
            House(yanggu, -4.9f, 23.75f, 4.55f, 4.65f, Plaster, -90f);
            House(yanggu, 4.9f, 27.95f, 5.55f, 4.4f, Clay, 90f);
            House(yanggu, 0, 31f, 6.5f, 4.7f, Clay, -90f);

            Table(yanggu, "县衙外案", 4.55f, .76f, 1.8f, .78f);
            Block(yanggu, "状纸", Paper, 4.4f, .91f, .91f, .36f, .035f, .29f);
            Person(yanggu, "书吏", 4.92f, .35f, Blue);
            for (var i = 0; i < 3; i++) Block(yanggu, "县衙台阶", Stone, 5.85f + i * .24f, .06f + i * .08f, 4.2f, .38f, .13f + i * .16f, 1.5f);

            Awning(yanggu, 4.37f, 9.55f, Blue);
            Table(yanggu, "鞋匠矮案", 4.18f, 10.15f, 1.35f, .54f);
            Person(yanggu, "鞋匠", 4.65f, 10.35f, Blue, .93f);
            Block(yanggu, "掌钉", Stone, 3.94f, .92f, 10.1f, .12f, .022f, .06f);

            Table(yanggu, "茶桌", -2.62f, 12.22f, .68f, 1.25f);
            Vessel(yanggu, "茶壶", -2.64f, 12.06f, .9f, .14f, .15f, Red);
            Vessel(yanggu, "果篮", -6.65f, 14.15f, 0, .4f, .34f, Wood);
            for (var i = 0; i < 3; i++) Block(yanggu, "梨", Paper, -6.82f + i * .12f, .34f, 14.15f, .14f, .16f, .14f, PrimitiveType.Sphere);

            Awning(yanggu, 4.55f, 22.72f, Clay);
            Table(yanggu, "何记案", 4.22f, 23.0f, 1.36f, .63f);
            Block(yanggu, "何记副签", Paper, 3.94f, .91f, 22.87f, .34f, .025f, .21f);
            Block(yanggu, "私印", Red, 4.04f, .93f, 22.86f, .06f, .02f, .06f);
        }

        Transform BuildWuHouse()
        {
            Block(yanggu, "堂屋石脚", Stone, -5.04f, -.027f, 18.7f, 4.8f, .08f, 4.5f);
            for (var i = 0; i < 8; i++)
                Block(yanggu, "堂屋地板", i % 2 == 0 ? Wood : Clay * .67f, -7.1f + i * .6f, .033f, 18.7f, .59f, .05f, 4.5f);
            Block(yanggu, "后灶墙", Plaster, -5.19f, 1.27f, 20.99f, 4.63f, 2.55f, .19f);
            Block(yanggu, "堂屋边墙", Clay, -7.48f, 1.14f, 18.84f, .18f, 2.32f, 4.44f);
            Block(yanggu, "门侧矮墙", Plaster, -2.66f, .75f, 19.51f, .18f, 1.51f, 2.8f);
            Block(yanggu, "门侧矮墙", Plaster, -2.66f, .75f, 16.78f, .18f, 1.51f, .52f);
            foreach (var z in new[] { 17.04f, 18.18f })
                Block(yanggu, "旧门框", Wood, -2.65f, 1.18f, z, .24f, 2.36f, .13f);
            Block(yanggu, "门楣", Wood, -2.65f, 2.36f, 17.61f, .28f, .17f, 1.42f);
            Block(yanggu, "高钉眼", Ink, -2.515f, 1.73f, 18.18f, .018f, .065f, .061f);
            Block(yanggu, "低钉眼", Ink, -2.515f, 1.34f, 18.18f, .018f, .051f, .055f);

            var leaf = Child(yanggu, "木门门轴", new Vector3(-2.65f, 0, 18.13f));
            Block(leaf, "木门", Wood, 0, 1.04f, -.52f, .15f, 2.1f, 1.04f);
            for (var i = 0; i < 4; i++) Block(leaf, "门板缝", Ink, .079f, 1.07f, -.18f - i * .213f, .01f, 1.99f, .019f);
            Block(leaf, "门闩", Ink, .13f, 1.24f, -.72f, .075f, .062f, .4f);

            Table(yanggu, "武家方桌", -5.24f, 19.22f, 1.5f, 1.17f);
            Block(yanggu, "武大空座", Wood, -6.36f, .45f, 18.93f, .64f, .15f, .61f);
            for (var i = 0; i < 2; i++) Block(yanggu, "凳脚", Wood, -6.36f, .21f, 18.73f + i * .4f, .49f, .42f, .12f);
            if (!bowlModel || !PlaceAsset(bowlModel, "武大缺口碗", new Vector3(-5.7f, .9f, 19.04f), new Vector3(.43f, .18f, .44f), 180f))
                ChippedBowl(-5.7f, 19.04f);
            Block(yanggu, "冷灶", Stone, -6.72f, .47f, 20.45f, 1.16f, .94f, .76f);
            return leaf;
        }

        void ChippedBowl(float x, float z)
        {
            // 每小段从碗脚向外张开。靠门一侧少四段，留下朝外的缺口。
            var ceramic = new Color32(206, 193, 166, 255);
            Vessel(yanggu, "旧碗底", x, z, .89f, .33f, .04f, ceramic);
            for (var i = 2; i < 22; i++)
            {
                var angle = i * Mathf.PI / 12f;
                var side = Block(yanggu, "缺口碗沿", ceramic, x + Mathf.Sin(angle) * .188f, .975f,
                    z - Mathf.Cos(angle) * .188f, .059f, .133f, .045f);
                side.localRotation = Quaternion.Euler(-23f, -i * 15f, 0f);
            }
        }

        bool Reuse(string name, Vector3 position, Vector3 size)
        {
            if (!streetModel) return false;
            var section = streetModel.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(node => node.name == name);
            if (!section || !PlaceAsset(section.gameObject, $"阳谷街景 · {name}", position, size, 0f)) return false;
            ReusedStreetParts++;
            return true;
        }

        bool PlaceAsset(GameObject model, string name, Vector3 position, Vector3 size, float yaw)
        {
            var basePoint = Child(yanggu, name, Vector3.zero);
            var part = UnityEngine.Object.Instantiate(model, basePoint, false);
            part.transform.localPosition = Vector3.zero;
            basePoint.localRotation = Quaternion.Euler(0, yaw, 0);
            var pieces = part.GetComponentsInChildren<Renderer>();
            if (pieces.Length == 0)
            {
                UnityEngine.Object.Destroy(basePoint.gameObject);
                return false;
            }
            var bounds = pieces[0].bounds;
            foreach (var piece in pieces) bounds.Encapsulate(piece.bounds);
            var scale = Mathf.Min(size.x / Mathf.Max(.01f, bounds.size.x), size.y / Mathf.Max(.01f, bounds.size.y),
                size.z / Mathf.Max(.01f, bounds.size.z));
            basePoint.localScale = Vector3.one * scale;
            basePoint.localPosition = position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
            return true;
        }

        void Pave(Transform parent, float minX, float maxX, float minZ, float maxZ)
        {
            var across = Mathf.CeilToInt((maxX - minX) / .82f);
            var length = Mathf.CeilToInt((maxZ - minZ) / 1.12f);
            var width = (maxX - minX) / across;
            var depth = (maxZ - minZ) / length;
            for (var z = 0; z < length; z++)
            for (var x = 0; x < across; x++)
            {
                var tint = ((13 * x + 7 * z) % 5 - 2) * .028f;
                var color = Paving + new Color(tint, tint, tint, 0);
                Block(parent, "青石板", color, minX + (x + .5f) * width, -.021f, minZ + (z + .5f) * depth, width - .028f, .062f, depth - .026f);
            }
        }

        void House(Transform parent, float x, float z, float width, float depth, Color color, float turn)
        {
            var f = Child(parent, "街屋", new Vector3(x, 0, z));
            f.localRotation = Quaternion.Euler(0, turn, 0);
            Block(f, "墙身", color, 0, 1.32f, 0, width, 2.64f, depth);
            Block(f, "石脚", Stone, 0, .22f, 0, width + .12f, .44f, depth + .15f);
            for (var side = -1; side <= 1; side += 2)
            {
                var roof = Block(f, "灰瓦屋坡", Tile, side * width * .255f, 2.95f, 0, width * .63f, .18f, depth + .56f);
                roof.localRotation = Quaternion.Euler(0, 0, side * -19f);
                for (var tile = -2; tile <= 2; tile++)
                    Block(roof, "瓦楞", Ink, 0, .62f, .19f * tile, 1.01f, .34f, .027f);
                Block(f, "柱", Wood, side * width * .39f, 1.47f, -depth / 2f - .04f, .16f, 2.5f, .19f);
                Block(f, "窗格", Paper, side * width * .26f, 1.63f, -depth / 2f - .03f, .62f, .72f, .07f);
            }
            Block(f, "屋脊", Ink, 0, 3.32f, 0, .17f, .15f, depth + .76f);
            Block(f, "木门", Wood, 0, 1.02f, -depth / 2f - .05f, .96f, 2.05f, .09f);
        }

        void Awning(Transform parent, float x, float z, Color color)
        {
            for (var side = -1; side <= 1; side += 2)
                Block(parent, "檐柱", Wood, x + .96f * side, 1.15f, z, .1f, 2.3f, .12f);
            var cloth = Block(parent, "布檐", color, x, 2.31f, z + .22f, 2.1f, .105f, 1.23f);
            cloth.localRotation = Quaternion.Euler(-9f, 0f, 0f);
        }

        void Table(Transform parent, string name, float x, float z, float width, float depth)
        {
            Block(parent, name, Wood, x, .835f, z, width, .13f, depth);
            for (var side = -1; side <= 1; side += 2)
                Block(parent, "长案立脚", Wood, x + width * .39f * side, .4f, z, .12f, .8f, depth * .84f);
        }

        void Vessel(Transform parent, string name, float x, float z, float height, float diameter, float depth, Color color) =>
            Block(parent, name, color, x, height + depth * .5f, z, diameter, depth * .5f, diameter, PrimitiveType.Cylinder);

        Transform Person(Transform parent, string name, float x, float z, Color coat, float scale = 1f, Transform[] gait = null)
        {
            var person = Child(parent, name, new Vector3(x, .024f, z));
            person.localScale = Vector3.one * scale;
            Block(person, "下襟", coat, 0, .71f, 0, .52f, .37f, .38f, PrimitiveType.Cylinder);
            Block(person, "上衣", coat, 0, 1.14f, 0, .58f, .64f, .43f, PrimitiveType.Sphere);
            Block(person, "腰带", Red, 0, .99f, 0, .54f, .043f, .43f, PrimitiveType.Cylinder);
            Block(person, "头", Skin, 0, 1.59f, .034f, .32f, .37f, .31f, PrimitiveType.Sphere);
            Block(person, "发髻", Ink, 0, 1.80f, -.065f, .18f, .17f, .17f, PrimitiveType.Sphere);
            Block(person, "鬓发", Ink, 0, 1.68f, -.07f, .33f, .25f, .24f, PrimitiveType.Sphere);
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? -1 : 1;
                var elbow = Block(person, "袖", coat, .29f * side, 1.04f, .045f, .22f, .49f, .23f, PrimitiveType.Sphere);
                elbow.localRotation = Quaternion.Euler(-20f, 0, side * 11f);
                var leg = Child(person, "腿", new Vector3(.132f * side, .51f, 0));
                Block(leg, "裤", Ink, 0, -.15f, 0, .165f, .20f, .16f, PrimitiveType.Cylinder);
                Block(leg, "布鞋", Ink, 0, -.43f, .06f, .19f, .12f, .31f, PrimitiveType.Sphere);
                if (gait != null) gait[i] = leg;
            }
            person.rotation = Quaternion.Euler(0, 155f, 0);
            return person;
        }

        static Transform Child(Transform parent, string name, Vector3 position)
        {
            var item = new GameObject(name).transform;
            item.SetParent(parent, false);
            item.localPosition = position;
            return item;
        }

        Transform Block(Transform parent, string name, Color color, float x, float y, float z, float w, float h, float d,
            PrimitiveType shape = PrimitiveType.Cube)
        {
            var block = GameObject.CreatePrimitive(shape);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = new Vector3(x, y, z);
            block.transform.localScale = new Vector3(w, h, d);
            var collision = block.GetComponent<Collider>();
            if (collision) collision.enabled = false;
            if (!materials.TryGetValue(color, out var material))
            {
                material = new Material(shader) { color = color };
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .1f);
                if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", .1f);
                materials[color] = material;
            }
            block.GetComponent<Renderer>().sharedMaterial = material;
            return block.transform;
        }

        internal void Dispose()
        {
            urpEnhancer?.Dispose();
            foreach (var material in materials.Values)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(material);
                else UnityEngine.Object.DestroyImmediate(material);
            }
        }
    }
}

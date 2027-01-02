using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Xingzhe.RoadEnvironment;
using Object = UnityEngine.Object;

namespace Xingzhe.Environment
{
    sealed class ZishiReturnVisuals : IDisposable
    {
        static readonly int ClockId = Shader.PropertyToID("_Clock");
        static readonly int RoadClockId = Shader.PropertyToID("_RoadClock");

        // The street mesh includes transverse roofs. These strips leave room for rain drift at their edges.
        static readonly Rect[] OpenSky =
        {
            Rect.MinMaxRect(-1.68f, 45.05f, .65f, 47.05f),
            Rect.MinMaxRect(-1.85f, 47.28f, 1.55f, 52.32f),
            Rect.MinMaxRect(-1.38f, 52.32f, .87f, 54.11f),
            Rect.MinMaxRect(-1.22f, 55.58f, 1.10f, 57.55f),
            Rect.MinMaxRect(-1.85f, 57.74f, 1.55f, 65.52f),
            Rect.MinMaxRect(-1.85f, 66.31f, 1.55f, 74.48f),
            Rect.MinMaxRect(-1.23f, 74.68f, .98f, 80.68f)
        };

        readonly List<Mesh> meshes = new List<Mesh>();
        readonly Material rain, water, linen;
        readonly MeshRenderer sky;
        readonly MaterialPropertyBlock skyProperties = new MaterialPropertyBlock();

        public GameObject Root { get; }

        public ZishiReturnVisuals(Transform town, RoadClimate climate)
        {
            rain = NewMaterial("Rain");
            water = NewMaterial("Water");
            linen = NewMaterial("Banner");
            rain.SetVector("_WindRain", new Vector4(climate.Wind.x, climate.Wind.y, climate.Rain, 0f));
            linen.SetFloat("_Wind", climate.Wind.magnitude);

            Root = new GameObject("紫石街 · 返乡环境");
            Root.SetActive(false);
            Root.transform.SetParent(town, false);
            sky = BuildSky();
            BuildRain();
            BuildWater();
            BuildBanners();
        }

        public void SetSky(Material material, Vector2 wind, float clock)
        {
            sky.sharedMaterial = material;
            skyProperties.SetVector("_RoadWind", new Vector4(wind.x, wind.y, 0f, 0f));
            water.SetColor("_Sky", material.GetColor("_Horizon"));
            SetClock(clock);
        }

        public void SetClock(float clock)
        {
            rain.SetFloat(ClockId, clock);
            water.SetFloat(ClockId, clock);
            linen.SetFloat(ClockId, clock);
            skyProperties.SetFloat(RoadClockId, clock);
            sky.SetPropertyBlock(skyProperties);
        }

        static Material NewMaterial(string name)
        {
            var shader = Resources.Load<Shader>("ZishiReturnEnvironment/" + name);
            if (!shader || !shader.isSupported)
                throw new InvalidOperationException("Missing or unsupported Zishi return shader " + name);
            return new Material(shader) { name = "Zishi Return/" + name };
        }

        MeshRenderer AddMesh(string name, Mesh mesh, Material material, bool shadows = false)
        {
            meshes.Add(mesh);
            var item = new GameObject(name).transform;
            item.SetParent(Root.transform, false);
            item.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = shadows;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        MeshRenderer BuildSky()
        {
            var mesh = new Mesh { name = "紫石街 · 松风驿阴天下的天幕" };
            mesh.vertices = new[]
            {
                new Vector3(-1,-1,-1), new Vector3(1,-1,-1), new Vector3(1,1,-1), new Vector3(-1,1,-1),
                new Vector3(-1,-1,1), new Vector3(1,-1,1), new Vector3(1,1,1), new Vector3(-1,1,1)
            };
            mesh.triangles = new[]
            {
                0, 1, 2, 0, 2, 3, 5, 4, 7, 5, 7, 6, 4, 0, 3, 4, 3, 7,
                1, 5, 6, 1, 6, 2, 3, 2, 6, 3, 6, 7, 4, 5, 1, 4, 1, 0
            };
            var renderer = AddMesh("阴云", mesh, null);
            renderer.transform.localPosition = new Vector3(0, 0, 60);
            renderer.transform.localScale = Vector3.one * 150f;
            return renderer;
        }

        void BuildRain()
        {
            var steady = new Quads();
            var random = new System.Random(1701);
            foreach (var band in OpenSky)
            {
                int count = Mathf.RoundToInt(band.width * band.height * 23f);
                for (int i = 0; i < count; i++)
                {
                    var top = new Vector3(Range(random, band.xMin, band.xMax), 7.6f,
                        Range(random, band.yMin, band.yMax));
                    steady.Drop(top, Range(random, 0f, 1f), Range(random, .76f, 1.12f), 7.6f, 0f);
                }
            }

            var eaves = new Quads();
            AddDrips(eaves, random, -2.70f, 47.9f, 51.4f, 2.73f, 2.73f, 26);
            AddDrips(eaves, random, 2.69f, 47.9f, 51.4f, 2.73f, 2.73f, 26);
            AddDrips(eaves, random, -3.20f, 59.8f, 64.9f, 2.73f, 2.73f, 34);
            AddDrips(eaves, random, 3.20f, 59.8f, 64.9f, 2.73f, 2.73f, 34);
            AddDrips(eaves, random, 2.70f, 68.2f, 73.9f, 2.73f, 2.73f, 38);
            AddDrips(eaves, random, -3.55f, 67.0f, 70.0f, 6.63f, 7.23f, 26);
            AddDrips(eaves, random, -3.55f, 70.0f, 72.0f, 7.23f, 7.64f, 18);
            AddDrips(eaves, random, -3.55f, 72.0f, 74.0f, 7.64f, 7.11f, 17);
            AddDrips(eaves, random, -3.55f, 74.0f, 76.4f, 7.11f, 6.67f, 22);
            var rainMesh = steady.Build("雨线");
            var eaveMesh = eaves.Build("屋檐滴水");
            Bounds Expand(Bounds bounds)
            {
                bounds.Encapsulate(new Vector3(-3.8f, 0f, 45f));
                bounds.Encapsulate(new Vector3(3.8f, 8f, 82f));
                return bounds;
            }
            rainMesh.bounds = Expand(rainMesh.bounds);
            eaveMesh.bounds = Expand(eaveMesh.bounds);
            AddMesh("露天雨线", rainMesh, rain);
            AddMesh("屋檐滴水", eaveMesh, rain);
        }

        static void AddDrips(Quads mesh, System.Random random, float x, float start, float end,
            float startHeight, float endHeight, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float sample = Range(random, 0f, 1f);
                var lip = new Vector3(x + Range(random, -.023f, .023f),
                    Mathf.Lerp(startHeight, endHeight, sample) + Range(random, -.05f, .01f),
                    Mathf.Lerp(start, end, sample));
                mesh.Drop(lip, Range(random, 0f, 1f), Range(random, 1.6f, 2.1f), lip.y, 1f);
            }
        }

        void BuildWater()
        {
            var sheets = new Quads();
            var random = new System.Random(441);
            for (float z = 41f; z < 79.8f; z += Range(random, 1.1f, 2.5f))
            {
                var center = new Vector3(Range(random, -1.8f, 1.8f), .0055f, z);
                float width = Range(random, .28f, 1.1f);
                float length = Range(random, .37f, .93f);
                bool exposed = false;
                foreach (Rect band in OpenSky)
                    exposed |= band.Contains(new Vector2(center.x, center.z));

                sheets.Add(center - new Vector3(width, 0, length), center + new Vector3(-width, 0, length),
                    center + new Vector3(width, 0, length), center + new Vector3(width, 0, -length),
                    new Vector4(Range(random, 0, 1), exposed ? 1 : 0, 0, 0));
            }

            for (float z = 68.3f; z < 76f; z += 1.54f)
            {
                var center = new Vector3(-3.49f, .007f, z);
                sheets.Add(center + new Vector3(-.33f, 0, -.58f), center + new Vector3(-.33f, 0, .58f),
                    center + new Vector3(.33f, 0, .58f), center + new Vector3(.33f, 0, -.58f),
                    new Vector4(z, 1, 0, 0));
            }
            AddMesh("石缝积水", sheets.Build("青石水膜"), water);
        }

        void BuildBanners()
        {
            // The old door faces the lane from the west, outside the playable corridor.
            var banners = new Quads();
            Banner(banners, new Vector3(-3.20f, 3.18f, 73.00f), .67f, 1.56f, .21f);
            Banner(banners, new Vector3(-3.24f, 2.95f, 70.82f), .41f, 1.14f, .68f);
            AddMesh("武家门前白幡", banners.Build("武家白幡"), linen, true);
        }

        static void Banner(Quads cloth, Vector3 head, float width, float height, float phase)
        {
            var axis = new Vector3(.62f, 0f, .7846f);
            const int courses = 8;
            var seed = new Vector4(phase, 1f, 0f, 0f);
            for (int i = 0; i < courses; i++)
            {
                float a = (float)i / courses, b = (float)(i + 1) / courses;
                Vector3 left = head - axis * (width * .5f), right = head + axis * (width * .5f);
                cloth.Add(left - Vector3.up * (a * height), left - Vector3.up * (b * height),
                    right - Vector3.up * (b * height), right - Vector3.up * (a * height), seed,
                    new Vector2(a, b));
            }

            // A dark rod at the folded top and a bracket extending back to the facade.
            seed.y = 0;
            var rod = axis * (width * .61f);
            var down = Vector3.down * .035f;
            cloth.Add(head - rod, head - rod + down, head + rod + down, head + rod, seed);
            var anchor = head + new Vector3(-.65f, .055f, .035f);
            cloth.Add(anchor, anchor + down, head + down, head, seed);
        }

        static float Range(System.Random random, float min, float max) =>
            Mathf.Lerp(min, max, (float)random.NextDouble());

        public void Dispose()
        {
            if (Root) Object.Destroy(Root);
            foreach (var mesh in meshes) Object.Destroy(mesh);
            Object.Destroy(rain);
            Object.Destroy(water);
            Object.Destroy(linen);
        }

        sealed class Quads
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Vector4> seeds = new List<Vector4>();
            readonly List<int> indices = new List<int>();

            public void Drop(Vector3 origin, float phase, float speed, float height, float eave) =>
                Add(origin, origin, origin, origin, new Vector4(phase, speed, height, eave));

            public void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector4 seed, Vector2? heights = null)
            {
                int start = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                vertices.Add(d);
                var v = heights ?? new Vector2(0f, 1f);
                uv.Add(new Vector2(0f, v.x));
                uv.Add(new Vector2(0f, v.y));
                uv.Add(new Vector2(1f, v.y));
                uv.Add(new Vector2(1f, v.x));
                for (int i = 0; i < 4; i++) seeds.Add(seed);
                indices.Add(start);
                indices.Add(start + 1);
                indices.Add(start + 2);
                indices.Add(start);
                indices.Add(start + 2);
                indices.Add(start + 3);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetUVs(1, seeds);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                return mesh;
            }
        }
    }
}

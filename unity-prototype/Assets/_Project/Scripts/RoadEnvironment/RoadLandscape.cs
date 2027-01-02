using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Xingzhe.Arena;
using Object = UnityEngine.Object;

namespace Xingzhe.RoadEnvironment
{
    sealed class RoadLandscape : IDisposable
    {
        readonly Transform root;
        readonly GameObject scenery;
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<Material> materials = new List<Material>();
        readonly RoadVegetation vegetation;
        readonly MeshRenderer trail, rain, wildlife;
        readonly Material oldTrail, mud;
        readonly Mesh[] rainDensities;
        readonly RoadTrackMarks tracks;
        Mesh installedRain;

        public RoadLandscape(Transform root)
        {
            this.root = root;
            scenery = new GameObject("松风驿 · 环境");
            scenery.transform.SetParent(root, false);
            var ground = root.Find("官道 · 松风驿/辙");
            if (ground) trail = ground.GetComponent<MeshRenderer>();
            if (!trail) throw new InvalidOperationException("Could not bind the existing highway ruts.");
            oldTrail = trail.sharedMaterial;
            mud = Material("Mud");
            CopySurface(oldTrail, mud);
            mud.SetVector("_RoadOrigin", root.position);
            vegetation = new RoadVegetation(root, scenery.transform, Material("Vegetation"));
            rainDensities = new[] { RainMesh(320), RainMesh(720), RainMesh(1200) };
            rain = AddMesh("斜雨", rainDensities[1], Material("Rain"));
            wildlife = AddMesh("林隙生态群", WildlifeMesh(), Material("Wildlife"));
            tracks = new RoadTrackMarks(scenery.transform, Material("GroundMarks"));
        }

        public int FootprintsCreated => tracks.Created;

        public void Enter()
        {
            scenery.SetActive(true);
            trail.sharedMaterial = mud;
            vegetation.Enter();
            tracks.Reset();
        }

        public void UpdateScene(RoadClimate climate, RoadQuality quality)
        {
            var mesh = rainDensities[(int)quality];
            if (installedRain != mesh)
            {
                rain.GetComponent<MeshFilter>().sharedMesh = mesh;
                installedRain = mesh;
                vegetation.SetGrassShadows(quality == RoadQuality.High);
            }
            rain.enabled = climate.Rain > .025f;
            wildlife.enabled = climate.Rain < .87f;
            wildlife.sharedMaterial.SetVector("_RoadEcology", new Vector4(climate.Daylight, climate.Twilight, 0, 0));
        }

        public bool TryReadGround(Vector3 point, float wetness, out RoadGround ground)
        {
            var local = root.InverseTransformPoint(point);
            if (Mathf.Abs(local.x) > 6.1f || local.z < -2 || local.z > 83)
            {
                ground = default;
                return false;
            }

            // The reusable road mesh is a flat plane. This is the same puddle mask used by Mud.shader.
            float rut = 1 - Smooth(.15f, .55f, Mathf.Abs(Mathf.Abs(local.x) - 1.34f));
            float variation = Mathf.Sin(local.x * 1.82f + Mathf.Sin(local.z * .57f))
                * Mathf.Cos(local.z * .92f - local.x * .4f);
            float pooling = Smooth(.34f, .72f, .22f + (.5f + .5f * variation) * .41f + rut * .31f);
            var surface = Mathf.Abs(local.x) > 4.15f ? RoadSurface.Leaves :
                wetness * pooling > .55f ? RoadSurface.Puddle :
                wetness > .24f ? RoadSurface.Mud : RoadSurface.Firm;
            point.y = trail.bounds.center.y;
            ground = new RoadGround(point, Vector3.up, surface);
            return true;
        }

        public void Stamp(RoadFootfall step, Vector3 forward, float wetness, float time) =>
            tracks.Stamp(step.Ground.Point, forward, step.IsLeft, wetness, time);

        static float Smooth(float low, float high, float value) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(low, high, value));

        public void Exit()
        {
            if (scenery) scenery.SetActive(false);
            if (trail) trail.sharedMaterial = oldTrail;
            vegetation.Exit();
        }

        static void CopySurface(Material from, Material to)
        {
            if (from.HasProperty("_Color")) to.color = from.color;
            foreach (string name in new[] { "_MainTex", "_BumpMap" })
            {
                if (!from.HasProperty(name) || !to.HasProperty(name)) continue;
                if (from.GetTexture(name)) to.SetTexture(name, from.GetTexture(name));
                to.SetTextureScale(name, from.GetTextureScale(name));
                to.SetTextureOffset(name, from.GetTextureOffset(name));
            }
        }

        Mesh RainMesh(int count)
        {
            var random = new System.Random(137);
            var seeds = new Vector4[count];
            for (int i = 0; i < count; i++)
                seeds[i] = new Vector4(Range(random, 0, 1), Range(random, 0, 1),
                    Range(random, 0, 1), Range(random, 0, 1));
            return SeedMesh("Rain " + count, seeds);
        }

        Mesh WildlifeMesh()
        {
            var random = new System.Random(3499);
            var seeds = new Vector4[54];
            for (int i = 0; i < seeds.Length; i++)
                seeds[i] = new Vector4(Range(random, 0, 1), Range(random, 0, 1),
                    Range(random, 0, 1), i / 9);
            return SeedMesh("Birds and dusk insects", seeds);
        }

        Mesh SeedMesh(string name, Vector4[] seeds)
        {
            var vertices = new Vector3[seeds.Length * 4];
            var uv = new Vector2[vertices.Length];
            var parameters = new List<Vector4>(vertices.Length);
            var indices = new int[seeds.Length * 6];
            for (int i = 0; i < seeds.Length; i++)
            {
                int v = i * 4, t = i * 6;
                uv[v] = Vector2.zero;
                uv[v + 1] = Vector2.right;
                uv[v + 2] = Vector2.one;
                uv[v + 3] = Vector2.up;
                for (int j = 0; j < 4; j++) parameters.Add(seeds[i]);
                indices[t] = v;
                indices[t + 1] = v + 1;
                indices[t + 2] = v + 2;
                indices[t + 3] = v;
                indices[t + 4] = v + 2;
                indices[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = name, vertices = vertices, uv = uv, triangles = indices };
            mesh.SetUVs(1, parameters);
            mesh.bounds = new Bounds(new Vector3(0, 6, 43), new Vector3(105, 62, 148));
            meshes.Add(mesh);
            return mesh;
        }

        MeshRenderer AddMesh(string name, Mesh mesh, Material material)
        {
            var child = new GameObject(name);
            child.transform.SetParent(scenery.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            return renderer;
        }

        Material Material(string name)
        {
            var material = RoadEnvironmentController.NewMaterial(name);
            materials.Add(material);
            return material;
        }

        static float Range(System.Random random, float min, float max) =>
            Mathf.Lerp(min, max, (float)random.NextDouble());

        public void Dispose()
        {
            vegetation.Dispose();
            tracks.Dispose();
            foreach (var mesh in meshes) Object.Destroy(mesh);
            foreach (var material in materials) Object.Destroy(material);
        }
    }
}

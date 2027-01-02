#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.Rendering;

namespace Xingzhe.Arena
{
    internal sealed class RoadFootfallEffects
    {
        sealed class Piece
        {
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Vector3 Origin, Normal, Velocity, Scale;
            public Quaternion Rotation;
            public Color Tone;
            public float Age, Lifetime, Spin;
        }

        readonly Transform root;
        readonly Piece[] pool = new Piece[48];
        readonly Material material;
        readonly Mesh chip, ring;
        readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        int cursor, sequence;

        public RoadFootfallEffects(Transform parent)
        {
            var shader = Resources.Load<Shader>("Wuxia/BrushFX");
            if (!shader) return;
            root = new GameObject("Road footfalls").transform;
            root.SetParent(parent, false);
            material = new Material(shader);
            chip = new Mesh { name = "Footfall chip" };
            chip.vertices = new[]
            {
                new Vector3(-.5f, 0), new Vector3(-.12f, -.37f), new Vector3(.21f, -.29f),
                new Vector3(.5f, 0), new Vector3(.14f, .25f), new Vector3(-.21f, .32f)
            };
            chip.uv = SolidUv(6);
            chip.triangles = new[] { 0, 1, 5, 1, 2, 5, 2, 4, 5, 2, 3, 4 };
            ring = MakeRing();
        }

        public void Emit(RoadFootfall step)
        {
            var ground = step.Ground;
            bool puddle = ground.Surface == RoadSurface.Puddle;
            bool mud = ground.Surface == RoadSurface.Mud;
            bool leaves = ground.Surface == RoadSurface.Leaves;
            if (!material || !(puddle || mud || leaves)) return;

            var plane = Quaternion.FromToRotation(Vector3.forward, ground.Normal);
            if (puddle)
                Spawn(ground, ring, Vector3.zero, plane, Vector3.one * .31f,
                    new Color(.56f, .75f, .82f, .63f), .46f, 0);

            float phase = ++sequence * 137.5f;
            for (int i = 0; i < (puddle ? 6 : 5); i++)
            {
                float angle = phase + i * 71;
                var outward = plane * (Quaternion.AngleAxis(angle, Vector3.forward) * Vector3.right);
                var lift = ground.Normal * (puddle ? 1.28f + i * .12f : mud ? .67f + i * .13f : .61f + i * .105f);
                var velocity = lift + outward * (.39f + i * .19f);
                if (leaves) velocity += Vector3.ProjectOnPlane(step.Wind, ground.Normal) * .83f;
                Color color = puddle ? new Color(.63f, .82f, .91f, .86f)
                    : mud ? new Color(.28f, .135f, .065f, .86f)
                    : Color.Lerp(new Color(.66f, .31f, .065f, .93f), new Color(.96f, .68f, .20f, .93f), i * .2f);
                Vector3 size = puddle ? new Vector3(.023f, .038f, 1)
                    : mud ? new Vector3(.043f, .028f, 1) : new Vector3(.092f, .046f, 1);
                var rotation = plane * Quaternion.Euler(50 + i * 11, 0, angle);
                Spawn(ground, chip, velocity, rotation, size, color, leaves ? .57f + i * .045f : .31f + i * .029f, 380 + i * 95);
            }
        }

        void Spawn(RoadGround ground, Mesh mesh, Vector3 velocity, Quaternion rotation, Vector3 scale,
            Color tone, float lifetime, float spin)
        {
            int index = cursor++ % pool.Length;
            var piece = pool[index];
            if (piece == null)
            {
                var go = new GameObject("Sole impact");
                go.transform.SetParent(root, false);
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                piece = pool[index] = new Piece { Filter = go.AddComponent<MeshFilter>(), Renderer = renderer };
            }
            piece.Filter.sharedMesh = mesh;
            piece.Origin = ground.Point + ground.Normal * .016f;
            piece.Normal = ground.Normal;
            piece.Velocity = velocity;
            piece.Scale = scale;
            piece.Rotation = rotation;
            piece.Tone = tone;
            piece.Lifetime = lifetime;
            piece.Spin = spin;
            piece.Age = 0;
            piece.Renderer.enabled = true;
        }

        public void Advance(float dt)
        {
            foreach (var piece in pool)
            {
                if (piece == null || !piece.Renderer.enabled) continue;
                float progress = piece.Age / piece.Lifetime;
                if (progress >= 1)
                {
                    piece.Renderer.enabled = false;
                    continue;
                }
                bool ripple = piece.Filter.sharedMesh == ring;
                var tr = piece.Renderer.transform;
                Vector3 travel = piece.Velocity * piece.Age;
                var drift = Vector3.ProjectOnPlane(travel, piece.Normal);
                float height = Mathf.Max(0, Vector3.Dot(travel, piece.Normal) - 3.8f * piece.Age * piece.Age);
                tr.SetPositionAndRotation(piece.Origin + drift + piece.Normal * height,
                    piece.Rotation * Quaternion.Euler(piece.Spin * piece.Age, 0, piece.Spin * piece.Age * .48f));
                tr.localScale = piece.Scale * (ripple ? Mathf.Lerp(.35f, 1.42f, progress) : 1);
                var tint = piece.Tone;
                tint.a *= 1 - Mathf.SmoothStep(0, 1, progress);
                properties.SetColor("_Tone", tint);
                properties.SetFloat("_Mode", 3);
                piece.Renderer.SetPropertyBlock(properties);
                piece.Age += dt;
            }
        }

        public void Clear()
        {
            foreach (var piece in pool)
                if (piece != null) piece.Renderer.enabled = false;
        }

        public void Dispose()
        {
            if (!material) return;
            Object.Destroy(root.gameObject);
            Object.Destroy(material);
            Object.Destroy(chip);
            Object.Destroy(ring);
        }

        static Vector2[] SolidUv(int count)
        {
            var uv = new Vector2[count];
            for (int i = 0; i < count; i++) uv[i] = new Vector2(.5f, .5f);
            return uv;
        }

        static Mesh MakeRing()
        {
            const int sides = 24;
            var vertices = new Vector3[sides * 2];
            var triangles = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float angle = i * 2 * Mathf.PI / sides;
                var point = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                int a = 2 * i, b = 2 * ((i + 1) % sides), t = 6 * i;
                vertices[a] = point * .5f;
                vertices[a + 1] = point * .415f;
                triangles[t] = a; triangles[t + 1] = b; triangles[t + 2] = a + 1;
                triangles[t + 3] = b; triangles[t + 4] = b + 1; triangles[t + 5] = a + 1;
            }
            return new Mesh { name = "Puddle ripple", vertices = vertices, triangles = triangles, uv = SolidUv(vertices.Length) };
        }
    }
}
#endif

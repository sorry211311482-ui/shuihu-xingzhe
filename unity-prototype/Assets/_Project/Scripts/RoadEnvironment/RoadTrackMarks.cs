using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Xingzhe.RoadEnvironment
{
    sealed class RoadTrackMarks : IDisposable
    {
        const int Capacity = 24;
        readonly Transform surface;
        readonly Mesh mesh;
        readonly Vector3[] vertices = new Vector3[Capacity * 4];
        readonly Vector2[] shape = new Vector2[Capacity * 4];
        readonly Vector2[] stamp = new Vector2[Capacity * 4];
        int index;

        public int Created { get; private set; }

        public RoadTrackMarks(Transform root, Material material)
        {
            surface = new GameObject("脚步泥印").transform;
            surface.SetParent(root, false);
            var renderer = surface.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            mesh = new Mesh { name = "Road contact marks" };
            mesh.MarkDynamic();
            var indices = new int[Capacity * 6];
            for (int i = 0; i < Capacity; i++)
            {
                int v = i * 4, t = i * 6;
                shape[v] = Vector2.zero;
                shape[v + 1] = Vector2.up;
                shape[v + 2] = Vector2.one;
                shape[v + 3] = Vector2.right;
                indices[t] = v;
                indices[t + 1] = v + 1;
                indices[t + 2] = v + 2;
                indices[t + 3] = v;
                indices[t + 4] = v + 2;
                indices[t + 5] = v + 3;
            }
            mesh.vertices = vertices;
            mesh.uv = shape;
            mesh.uv2 = stamp;
            mesh.triangles = indices;
            mesh.bounds = new Bounds(new Vector3(0, 1, 42), new Vector3(31, 6, 107));
            surface.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        }

        public void Reset()
        {
            index = 0;
            Array.Clear(vertices, 0, vertices.Length);
            mesh.vertices = vertices;
        }

        public void Stamp(Vector3 position, Vector3 forward, bool left, float wetness, float time)
        {
            forward = Quaternion.AngleAxis(left ? -8f : 8f, Vector3.up) * forward;
            var lateral = Vector3.Cross(Vector3.up, forward);
            var center = surface.InverseTransformPoint(position + Vector3.up * .013f);
            var x = surface.InverseTransformDirection(lateral) * .36f;
            var z = surface.InverseTransformDirection(forward) * .41f;
            int v = index * 4;
            vertices[v] = center - x - z;
            vertices[v + 1] = center - x + z;
            vertices[v + 2] = center + x + z;
            vertices[v + 3] = center + x - z;
            for (int j = 0; j < 4; j++) stamp[v + j] = new Vector2(time, wetness);
            mesh.vertices = vertices;
            mesh.uv2 = stamp;
            index = (index + 1) % Capacity;
            Created++;
        }

        public void Dispose() => Object.Destroy(mesh);
    }
}

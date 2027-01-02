#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Xingzhe.Arena
{
    // The road FBXs skin their loose ends to the head or hips. Bend only the free ends
    // of those separate meshes, leaving their sewn vertices in the original skinned pose.
    internal sealed class RoadSecondaryMotion
    {
        sealed class Piece
        {
            public SkinnedMeshRenderer Source;
            public MeshRenderer Display;
            public Mesh Mesh;
            public float[] FreeEnd;
            public float Amplitude;
            public bool Replaced, ReportedInvalidBake;
        }

        readonly List<Piece> pieces = new List<Piece>(4);
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly Transform actor;

        public RoadSecondaryMotion(Transform actor)
        {
            this.actor = actor;
            foreach (var source in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                bool band = IsPiece(source.name, "Band tails");
                if (!band && !IsPiece(source.name, "Sash end")) continue;
                pieces.Add(new Piece { Source = source, Amplitude = band ? 1 : .85f });
            }
        }

        static bool IsPiece(string name, string piece) =>
            name == piece || name.StartsWith(piece + ".", StringComparison.Ordinal);

        public void Apply(Vector3 worldOffset)
        {
            foreach (var piece in pieces)
            {
                var source = piece.Source;
                if (!source || !source.enabled || !source.gameObject.activeInHierarchy ||
                    worldOffset.sqrMagnitude < .000004f || (source.forceRenderingOff && !piece.Replaced))
                {
                    Restore(piece);
                    continue;
                }

                if (!piece.Mesh)
                {
                    piece.Mesh = new Mesh { name = source.name + " free end" };
                    piece.Mesh.MarkDynamic();
                }
                source.BakeMesh(piece.Mesh);
                piece.Mesh.GetVertices(vertices);
                if (!FitsActor(piece))
                {
                    if (!piece.ReportedInvalidBake)
                    {
                        piece.ReportedInvalidBake = true;
                        Debug.LogWarning($"Cloth bake outside {actor.name} for {source.name}. Original mesh remains visible. " +
                            $"Mesh bounds={piece.Mesh.bounds}; parent scale={source.transform.lossyScale}.");
                    }
                    Restore(piece);
                    continue;
                }
                if (piece.FreeEnd == null || piece.FreeEnd.Length != vertices.Count) BindFreeEnd(piece);
                Vector3 localOffset = source.transform.InverseTransformVector(worldOffset) * piece.Amplitude;
                for (int i = 0; i < vertices.Count; i++)
                    vertices[i] += localOffset * piece.FreeEnd[i];
                piece.Mesh.SetVertices(vertices);
                piece.Mesh.RecalculateBounds();
                if (!FitsActor(piece))
                {
                    Restore(piece);
                    continue;
                }

                piece.Display.enabled = true;
                source.forceRenderingOff = true;
                piece.Replaced = true;
            }
        }

        bool FitsActor(Piece piece)
        {
            if (vertices.Count == 0) return false;
            var meshToActor = actor.worldToLocalMatrix * piece.Source.transform.localToWorldMatrix;
            var bounds = piece.Mesh.bounds;
            var center = meshToActor.MultiplyPoint3x4(bounds.center);
            var x = meshToActor.MultiplyVector(Vector3.right * bounds.extents.x);
            var y = meshToActor.MultiplyVector(Vector3.up * bounds.extents.y);
            var z = meshToActor.MultiplyVector(Vector3.forward * bounds.extents.z);
            var extent = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
                Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            return Mathf.Abs(center.x) + extent.x < 1.75f && Mathf.Abs(center.z) + extent.z < 1.75f &&
                center.y - extent.y > -.55f && center.y + extent.y < 3.10f;
        }

        void BindFreeEnd(Piece piece)
        {
            var source = piece.Source;
            var heights = new float[vertices.Count];
            float min = float.PositiveInfinity, max = float.NegativeInfinity;
            for (int i = 0; i < vertices.Count; i++)
            {
                float y = actor.InverseTransformPoint(source.transform.TransformPoint(vertices[i])).y;
                heights[i] = y;
                min = Mathf.Min(min, y);
                max = Mathf.Max(max, y);
            }
            piece.FreeEnd = heights;
            for (int i = 0; i < heights.Length; i++)
                heights[i] = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(max - (max - min) * .19f, min, heights[i]));

            if (piece.Display) return;
            var display = new GameObject("Wind-driven " + source.name);
            display.layer = source.gameObject.layer;
            display.transform.SetParent(source.transform, false);
            display.AddComponent<MeshFilter>().sharedMesh = piece.Mesh;
            piece.Display = display.AddComponent<MeshRenderer>();
            piece.Display.sharedMaterials = source.sharedMaterials;
            piece.Display.shadowCastingMode = source.shadowCastingMode;
            piece.Display.receiveShadows = source.receiveShadows;
            piece.Display.lightProbeUsage = source.lightProbeUsage;
            piece.Display.reflectionProbeUsage = source.reflectionProbeUsage;
        }

        public void Restore()
        {
            foreach (var piece in pieces) Restore(piece);
        }

        static void Restore(Piece piece)
        {
            if (!piece.Replaced) return;
            if (piece.Source) piece.Source.forceRenderingOff = false;
            if (piece.Display) piece.Display.enabled = false;
            piece.Replaced = false;
        }

        public void Dispose()
        {
            Restore();
            foreach (var piece in pieces)
            {
                if (piece.Display) Destroy(piece.Display.gameObject);
                if (piece.Mesh) Destroy(piece.Mesh);
            }
        }

        static void Destroy(Object asset)
        {
            if (Application.isPlaying) Object.Destroy(asset);
            else Object.DestroyImmediate(asset);
        }
    }
}
#endif

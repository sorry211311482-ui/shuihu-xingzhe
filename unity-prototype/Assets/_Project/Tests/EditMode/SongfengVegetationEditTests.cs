#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

public sealed class SongfengVegetationEditTests
{
    [TestCase("GrassLods", "Grass", 16)]
    [TestCase("ForestLods", "Reeds", 16)]
    [TestCase("ForestLods", "Pine", 16)]
    public void ImportedTiersReduceFacesAndCarryWeightFromRootsToTips(string asset, string species, int expectedPatches)
    {
        var prefab = Resources.Load<GameObject>("RoadEnvironment/Vegetation/" + asset);
        Assert.IsNotNull(prefab);
        Assert.IsEmpty(prefab.GetComponentsInChildren<LODGroup>(true), "Runtime installs one LODGroup per patch.");
        Assert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true));
        var tris = new long[3];
        var roots = new int[3];
        var tips = new int[3];
        var clearance = new[] { float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity };
        int patches = 0;
        foreach (Transform patch in prefab.transform)
        {
            if (!patch.name.StartsWith(species + "_", StringComparison.Ordinal)) continue;
            patches++;
            long above = long.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                var filter = patch.Find(patch.name + "_Tier" + i).GetComponent<MeshFilter>();
                var mesh = filter.sharedMesh;
                Assert.AreEqual(1, mesh.subMeshCount);
                long count = mesh.GetIndexCount(0) / 3;
                Assert.Less(count, above, $"{patch.name}/{i}");
                above = count;
                tris[i] += count;
                using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
                using var positions = new NativeArray<Vector3>(mesh.vertexCount, Allocator.Temp);
                using var paint = new NativeArray<Color32>(mesh.vertexCount, Allocator.Temp);
                data[0].GetVertices(positions);
                data[0].GetColors(paint);
                for (int v = 0; v < positions.Length; v++)
                {
                    var point = filter.transform.TransformPoint(positions[v]);
                    if (point.y < .025f)
                    {
                        Assert.AreEqual(0, paint[v].a, $"Unpinned root in {mesh.name}");
                        roots[i]++;
                    }
                    if (paint[v].a >= 230) tips[i]++;
                    if (point.y < 1.5f)
                        clearance[i] = Mathf.Min(clearance[i], Mathf.Abs(point.x) - .44f * (paint[v].a / 255f));
                }
            }
        }
        Assert.AreEqual(expectedPatches, patches);
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-vegetationProof");
        if (index >= 0)
        {
            var path = args[index + 1];
            Directory.CreateDirectory(path);
            using var writer = File.CreateText(Path.Combine(path, species + "-mesh-audit.tsv"));
            writer.WriteLine("tier\ttriangles\tzero-weight-ground-vertices\tstrong-tip-vertices\tmin-clear-half-width-m");
            for (int i = 0; i < 3; i++)
                writer.WriteLine(FormattableString.Invariant($"{i}\t{tris[i]}\t{roots[i]}\t{tips[i]}\t{clearance[i]:F3}"));
        }
        for (int i = 0; i < 3; i++)
        {
            Assert.Greater(roots[i], 100);
            Assert.Greater(tips[i], 100);
            Assert.Greater(clearance[i], 4.05f);
        }
    }
}
#endif

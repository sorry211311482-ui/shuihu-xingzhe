using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Xingzhe.RoadEnvironment
{
    sealed class RoadVegetation : IDisposable
    {
        const string ResourcePath = "RoadEnvironment/Vegetation/";
        const float NearThreshold = .50f;
        const float MidThreshold = .25f;
        const float WindBoundsPadding = .9f;
        readonly List<OriginalRenderer> originals = new List<OriginalRenderer>();
        readonly List<GameObject> overlays = new List<GameObject>();
        readonly List<MeshRenderer> grass = new List<MeshRenderer>();
        bool installed;

        sealed class OriginalRenderer
        {
            public MeshRenderer Renderer;
            public bool WasEnabled;
        }

        public RoadVegetation(Transform road, Transform scenery, Material material)
        {
            var sourceForest = road.Find("官道 · 松风驿/Forest");
            var continuation = road.Find("Forest");
            var forestMesh = RequireModel("ForestLods");
            var grassMesh = RequireModel("GrassLods");
            if (!sourceForest) throw new InvalidOperationException("Could not bind the Songfeng highway forest.");
            BindForest(sourceForest, forestMesh, material);
            if (continuation) BindForest(continuation, forestMesh, material);

            var shoulder = Install(grassMesh, scenery, "路肩草丛 · LOD", material);
            shoulder.transform.localRotation = sourceForest.localRotation;
        }

        static GameObject RequireModel(string name)
        {
            var model = Resources.Load<GameObject>(ResourcePath + name);
            if (!model) throw new InvalidOperationException("Missing Songfeng vegetation mesh " + name);
            return model;
        }

        void BindForest(Transform source, GameObject model, Material material)
        {
            foreach (string name in new[] { "Pine", "Reeds" })
            {
                var original = source.Find(name)?.GetComponent<MeshRenderer>();
                if (!original) throw new InvalidOperationException("Missing Songfeng source renderer " + name);
                originals.Add(new OriginalRenderer { Renderer = original });
            }
            Install(model, source, "松与芦苇 · LOD", material);
        }

        GameObject Install(GameObject model, Transform parent, string label, Material material)
        {
            var overlay = Object.Instantiate(model, parent, false);
            overlay.name = label;
            overlay.SetActive(false);
            overlays.Add(overlay);
            foreach (Transform patch in overlay.transform)
                SetUpPatch(patch, material);
            return overlay;
        }

        void SetUpPatch(Transform patch, Material material)
        {
            bool tuft = patch.name.StartsWith("Grass_", StringComparison.Ordinal);
            bool pine = patch.name.StartsWith("Pine_", StringComparison.Ordinal);
            var levels = new LOD[3];
            for (int level = 0; level < levels.Length; level++)
            {
                var renderer = patch.Find(patch.name + "_Tier" + level)?.GetComponent<MeshRenderer>();
                if (!renderer) throw new InvalidOperationException($"Incomplete Songfeng patch {patch.name} LOD {level}.");
                renderer.sharedMaterial = material;
                renderer.receiveShadows = true;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                var bounds = renderer.localBounds;
                bounds.Expand(WindBoundsPadding);
                renderer.localBounds = bounds;
                renderer.shadowCastingMode = tuft ? ShadowCastingMode.Off : ShadowCastingMode.On;
                if (tuft) grass.Add(renderer);
                float threshold = level == 0 ? NearThreshold : level == 1 ? MidThreshold : 0f;
                levels[level] = new LOD(threshold, new Renderer[] { renderer })
                {
                    fadeTransitionWidth = level == 0 ? .21f : .35f
                };
            }

            var group = patch.gameObject.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.CrossFade;
            // Fade by projected size so reversing the camera reverses the same transition.
            group.animateCrossFading = false;
            group.SetLODs(levels);
            group.RecalculateBounds();
            // A patch is a roadside strip. Using its full width as the reference height
            // would keep the small leaves in their expensive LODs across several strips.
            group.size = pine ? 7.6f : tuft ? 4.2f : 4.6f;
        }

        public void Enter()
        {
            if (installed) return;
            foreach (var source in originals)
            {
                source.WasEnabled = source.Renderer.enabled;
                source.Renderer.enabled = false;
            }
            foreach (var overlay in overlays) overlay.SetActive(true);
            installed = true;
        }

        public void SetGrassShadows(bool enabled)
        {
            foreach (var renderer in grass)
                renderer.shadowCastingMode = enabled ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        public void Exit()
        {
            if (!installed) return;
            foreach (var overlay in overlays)
                if (overlay) overlay.SetActive(false);
            foreach (var source in originals)
                if (source.Renderer) source.Renderer.enabled = source.WasEnabled;
            installed = false;
        }

        public void Dispose()
        {
            Exit();
            foreach (var overlay in overlays)
                if (overlay) Object.Destroy(overlay);
        }
    }
}

using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Xingzhe.RoadEnvironment
{
    sealed class RoadLanternSurface : IDisposable
    {
        readonly MeshRenderer fixture;
        readonly Material[] original;
        readonly Material[] slots;
        readonly Material silk;

        public RoadLanternSurface(Transform route)
        {
            var post = route.Find("官道 · 松风驿/Post");
            foreach (var renderer in post.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.name.StartsWith("Frame", StringComparison.Ordinal)) continue;
                var materials = renderer.sharedMaterials;
                int existing = Array.FindIndex(materials, mat => mat && mat.name.Contains("GD_A33722"));
                if (existing < 0) continue;
                fixture = renderer;
                original = materials;
                slots = (Material[])materials.Clone();
                Material source = materials[existing];
                silk = RoadEnvironmentController.NewMaterial("Lantern");
                silk.color = source.color;
                silk.mainTexture = source.mainTexture;
                silk.mainTextureScale = source.mainTextureScale;
                silk.mainTextureOffset = source.mainTextureOffset;
                slots[existing] = silk;
                break;
            }
        }

        public void Enter()
        {
            if (fixture) fixture.sharedMaterials = slots;
        }

        public void SetGlow(float amount)
        {
            if (silk) silk.SetColor("_Glow", new Color(1.6f, .50f, .15f) * amount);
        }

        public void Exit()
        {
            if (fixture) fixture.sharedMaterials = original;
        }

        public void Dispose()
        {
            if (silk) Object.Destroy(silk);
        }
    }
}

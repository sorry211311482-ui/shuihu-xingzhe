using UnityEngine;

namespace Xingzhe.RoadEnvironment
{
    /// <summary>Runs before alpha so the existing combat ink, captions and UI draw over the scene.</summary>
    [DisallowMultipleComponent]
    public sealed class RoadOpaqueEffects : MonoBehaviour
    {
        static readonly int Volume = Shader.PropertyToID("_SongfengVolume");
        static readonly int Glow = Shader.PropertyToID("_SongfengGlow");
        Material material;

        internal RoadQuality Quality { get; set; }

        internal void Bind(Material postMaterial) => material = postMaterial;

        [ImageEffectOpaque]
        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (!material)
            {
                Graphics.Blit(source, destination);
                return;
            }

            int scale = Quality == RoadQuality.High ? 2 : Quality == RoadQuality.Balanced ? 3 : 4;
            var volume = Allocate(source, scale);
            var lit = Allocate(source, 1);
            var glow = Allocate(source, 4);
            try
            {
                Graphics.Blit(source, volume, material, 0);
                material.SetTexture(Volume, volume);
                Graphics.Blit(source, lit, material, 1);
                Graphics.Blit(lit, glow, material, 2);
                material.SetTexture(Glow, glow);
                Graphics.Blit(lit, destination, material, 3);
            }
            finally
            {
                material.SetTexture(Volume, null);
                material.SetTexture(Glow, null);
                RenderTexture.ReleaseTemporary(glow);
                RenderTexture.ReleaseTemporary(lit);
                RenderTexture.ReleaseTemporary(volume);
            }
        }

        static RenderTexture Allocate(RenderTexture source, int scale)
        {
            var rt = RenderTexture.GetTemporary(Mathf.Max(1, source.width / scale),
                Mathf.Max(1, source.height / scale), 0, RenderTextureFormat.ARGBHalf);
            rt.filterMode = FilterMode.Bilinear;
            rt.wrapMode = TextureWrapMode.Clamp;
            return rt;
        }
    }
}

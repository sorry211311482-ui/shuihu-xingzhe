using UnityEngine;

namespace Xingzhe.RoadEnvironment
{
    /// <summary>Lens-only filter for opaque geometry. Battle ink and captions are drawn later.</summary>
    [DisallowMultipleComponent]
    public sealed class RoadOpaqueEffects : MonoBehaviour
    {
        static readonly int Glow = Shader.PropertyToID("_SongfengGlow");
        Material material;

        internal void Bind(Material postMaterial) => material = postMaterial;

        [ImageEffectOpaque]
        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var glow = RenderTexture.GetTemporary(Mathf.Max(1, source.width / 4),
                Mathf.Max(1, source.height / 4), 0, RenderTextureFormat.ARGBHalf);
            glow.filterMode = FilterMode.Bilinear;
            glow.wrapMode = TextureWrapMode.Clamp;
            try
            {
                Graphics.Blit(source, glow, material, 0);
                material.SetTexture(Glow, glow);
                Graphics.Blit(source, destination, material, 1);
            }
            finally
            {
                material.SetTexture(Glow, null);
                RenderTexture.ReleaseTemporary(glow);
            }
        }
    }
}

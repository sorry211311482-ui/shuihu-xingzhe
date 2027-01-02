using UnityEngine;

namespace Xingzhe.Environment
{
    sealed class ZishiReturnPaving
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");

        static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");

        readonly Renderer renderer;
        MaterialPropertyBlock[] original;

        public ZishiReturnPaving(Renderer renderer) => this.renderer = renderer;

        public void Apply(float wetness)
        {
            var materials = renderer.sharedMaterials;
            original = new MaterialPropertyBlock[materials.Length];
            var wet = new MaterialPropertyBlock();

            for (int slot = 0; slot < materials.Length; slot++)
            {
                var material = materials[slot];
                if (!material || !material.HasProperty(ColorId) || !material.HasProperty(GlossinessId))
                    continue;

                var previous = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(previous, slot);
                original[slot] = previous;
                if (previous.isEmpty)
                    renderer.GetPropertyBlock(wet);
                else
                    renderer.GetPropertyBlock(wet, slot);

                var dry = wet.HasColor(ColorId) ? wet.GetColor(ColorId) : material.GetColor(ColorId);
                float gloss = wet.HasFloat(GlossinessId) ? wet.GetFloat(GlossinessId) : material.GetFloat(GlossinessId);
                wet.SetColor(ColorId, Color.Lerp(dry, dry * new Color(.63f, .70f, .77f, 1f), wetness));
                wet.SetFloat(GlossinessId, Mathf.Lerp(gloss, .51f, wetness));
                if (material.HasProperty(BumpScaleId))
                {
                    float bump = wet.HasFloat(BumpScaleId) ? wet.GetFloat(BumpScaleId) : material.GetFloat(BumpScaleId);
                    wet.SetFloat(BumpScaleId, bump * Mathf.Lerp(1f, .61f, wetness));
                }
                renderer.SetPropertyBlock(wet, slot);
            }
        }

        public void Restore()
        {
            if (renderer)
                for (int slot = 0; slot < original.Length; slot++)
                {
                    var block = original[slot];
                    if (block != null)
                        renderer.SetPropertyBlock(block.isEmpty ? null : block, slot);
                }
            original = null;
        }
    }
}

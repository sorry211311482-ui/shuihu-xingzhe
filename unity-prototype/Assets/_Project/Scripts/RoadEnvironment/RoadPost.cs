using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Xingzhe.RoadEnvironment
{
    // The atmosphere owns sky, air and direct light. This pass only models the lens.
    sealed class RoadPost : IDisposable
    {
        readonly Camera camera;
        readonly Light sun;
        readonly Material material;
        RoadOpaqueEffects effects;
        float flare;

        public RoadPost(Camera camera, Light sun)
        {
            this.camera = camera;
            this.sun = sun;
            material = RoadEnvironmentController.NewMaterial("Lens");
        }

        public void Enter()
        {
            if (!effects) effects = camera.gameObject.AddComponent<RoadOpaqueEffects>();
            effects.Bind(material);
            effects.enabled = true;
            Camera.onPreCull += PrepareCamera;
        }

        public void UpdateScene(RoadQuality quality, float calm, float rain)
        {
            material.SetFloat("_RoadQuality", (int)quality);
            material.SetFloat("_Calm", calm);
            flare = calm * (1f - rain);
        }

        void PrepareCamera(Camera rendering)
        {
            if (rendering != camera) return;
            var direction = -sun.transform.forward;
            var solar = camera.WorldToViewportPoint(camera.transform.position + direction * 165f);
            material.SetColor("_SolarTint", sun.color);
            material.SetVector("_SolarUV", new Vector4(solar.x, solar.y,
                solar.z > 0f && direction.y > .015f ? flare : 0f, camera.aspect));
        }

        public void Exit()
        {
            Camera.onPreCull -= PrepareCamera;
            if (effects) effects.enabled = false;
        }

        public void Dispose()
        {
            if (effects) Object.Destroy(effects);
            Object.Destroy(material);
        }
    }
}

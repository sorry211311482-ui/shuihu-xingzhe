using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Xingzhe.RoadEnvironment
{
    sealed class RoadPost : IDisposable
    {
        readonly Camera camera;
        readonly Material material;
        RoadOpaqueEffects effects;
        DepthTextureMode originalDepth;
        Vector3 sunDirection;
        float flare;

        public RoadPost(Camera camera)
        {
            this.camera = camera;
            material = RoadEnvironmentController.NewMaterial("Atmosphere");
        }

        public void Enter()
        {
            originalDepth = camera.depthTextureMode;
            camera.depthTextureMode |= DepthTextureMode.Depth;
            if (!effects) effects = camera.gameObject.AddComponent<RoadOpaqueEffects>();
            effects.Bind(material);
            effects.enabled = true;
            Camera.onPreCull += PrepareCamera;
        }

        public void UpdateScene(RoadLighting light, RoadClimate state, RoadQuality quality, float calm, bool combat)
        {
            effects.Quality = quality;
            material.SetColor("_AirColor", light.Horizon);
            material.SetColor("_SolarTint", light.Sunlight);
            material.SetVector("_SolarDirection", state.Sun);
            material.SetVector("_RoadLampA", light.LampA);
            material.SetVector("_RoadLampB", light.LampB);
            material.SetVector("_AirMix", new Vector4(state.Rain, Mathf.Max(state.Daylight, state.Twilight),
                light.LampIntensity, combat ? 1 : 0));
            sunDirection = state.Sun;
            flare = calm * (1 - state.Rain);
            material.SetFloat("_Calm", calm);
        }

        void PrepareCamera(Camera rendering)
        {
            if (rendering != camera) return;
            float vertical = Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
            material.SetVector("_RayForward", camera.transform.forward);
            material.SetVector("_RayRight", camera.transform.right * (vertical * camera.aspect));
            material.SetVector("_RayUp", camera.transform.up * vertical);
            var solar = camera.WorldToViewportPoint(camera.transform.position + sunDirection * 165f);
            material.SetVector("_SolarUV", new Vector4(solar.x, solar.y,
                solar.z > 0f && sunDirection.y > .015f ? flare : 0f, camera.aspect));
        }

        public void Exit()
        {
            Camera.onPreCull -= PrepareCamera;
            if (!camera) return;
            if (effects) effects.enabled = false;
            camera.depthTextureMode = originalDepth;
        }

        public void Dispose()
        {
            if (effects) Object.Destroy(effects);
            Object.Destroy(material);
        }
    }
}

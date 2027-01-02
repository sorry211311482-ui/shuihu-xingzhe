using System;
using UnityEngine;
using Xingzhe.RoadEnvironment;

namespace Xingzhe.Environment
{
    // Adapt the station-specific binding to the street's existing directional light.
    sealed class ZishiReturnLighting : IDisposable
    {
        readonly RoadLighting lighting;
        readonly Light sun;
        Quaternion sunRotation;
        Color sunColor;
        float sunIntensity, sunShadow;

        public Material Sky { get; private set; }

        public ZishiReturnLighting(Transform parent)
        {
            var socket = Child(parent, "松风驿光照绑定");
            var lens = socket.gameObject.AddComponent<Camera>();
            lens.enabled = false;
            var post = Child(Child(socket, "官道 · 松风驿"), "Post");
            post.gameObject.SetActive(false);
            lighting = new RoadLighting(socket, lens);
            sun = RenderSettings.sun;
            if (!sun)
            {
                foreach (var light in UnityEngine.Object.FindObjectsByType<Light>())
                    if (light.type == LightType.Directional && light.gameObject.scene == parent.gameObject.scene &&
                        (!sun || light.intensity > sun.intensity))
                        sun = light;
            }
        }

        static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        public void Enter(RoadClimate climate)
        {
            if (sun)
            {
                sunRotation = sun.transform.rotation;
                sunColor = sun.color;
                sunIntensity = sun.intensity;
                sunShadow = sun.shadowStrength;
            }

            float shadowDistance = QualitySettings.shadowDistance;
            lighting.Enter();
            lighting.Apply(climate, climate.Rain, RoadQuality.Balanced, false);
            QualitySettings.shadowDistance = shadowDistance;
            Sky = RenderSettings.skybox;
        }

        public void Exit(bool ownsActiveScene)
        {
            if (ownsActiveScene)
                lighting.Exit();
            else if (sun)
            {
                // A single-mode unload can switch the active scene before OnDisable.
                sun.transform.rotation = sunRotation;
                sun.color = sunColor;
                sun.intensity = sunIntensity;
                sun.shadowStrength = sunShadow;
            }

            Sky = null;
        }

        public void Dispose() => lighting.Dispose();
    }
}

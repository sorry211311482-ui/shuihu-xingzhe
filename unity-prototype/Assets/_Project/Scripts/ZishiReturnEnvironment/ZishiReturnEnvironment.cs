using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Xingzhe.RoadEnvironment;

namespace Xingzhe.Environment
{
    [DisallowMultipleComponent]
    public sealed class ZishiReturnEnvironment : MonoBehaviour
    {
        const string PavingName = "紫石街 · 旧石错缝";
        // Use the shared rain profile at an overcast late-afternoon phase.
        static readonly RoadClimate ReturnClimate = RoadClimate.Sample(.725f, RoadWeatherPreset.RainNight);

        Transform observer;
        Renderer paving;
        ZishiReturnVisuals visuals;
        ZishiReturnLighting lighting;
        ZishiReturnPaving wetPaving;
        float clock;

        public bool Returning { get; private set; }
        public bool ExteriorActive { get; private set; }

        // Bind once to the generated town root and the existing playable character.
        public static ZishiReturnEnvironment Bind(Transform town, Transform observer)
        {
            if (!town) throw new ArgumentNullException(nameof(town));
            if (!observer) throw new ArgumentNullException(nameof(observer));

            var paving = town.Find(PavingName);
            if (!paving || !paving.TryGetComponent<Renderer>(out var renderer))
                throw new ArgumentException("Zishi street paving is missing from the town root.", nameof(town));

            if (!town.TryGetComponent<ZishiReturnEnvironment>(out var layer))
                layer = town.gameObject.AddComponent<ZishiReturnEnvironment>();
            layer.observer = observer;
            layer.paving = renderer;
            layer.Refresh();
            return layer;
        }

        // The caller owns the visit state and clears it before handing off the scene.
        public void SetReturning(bool returning)
        {
            Returning = returning;
            Refresh();
        }

        void LateUpdate()
        {
            Refresh();
            if (!ExteriorActive) return;

            clock += Time.deltaTime;
            visuals.SetClock(clock);
        }

        void Refresh()
        {
            bool withinStreet = isActiveAndEnabled && Returning && observer && paving &&
                gameObject.scene == SceneManager.GetActiveScene() &&
                ContainsObserver(transform.InverseTransformPoint(observer.position));
            if (withinStreet == ExteriorActive) return;
            if (withinStreet)
                ShowExterior();
            else
                HideExterior();
        }

        static bool ContainsObserver(Vector3 townPoint) =>
            Mathf.Abs(townPoint.x) <= 4f && townPoint.y >= -1f && townPoint.y <= 4f &&
            townPoint.z >= 38f && townPoint.z <= 83f;

        void ShowExterior()
        {
            if (GraphicsSettings.currentRenderPipeline)
                throw new InvalidOperationException("Zishi return uses the same Built-in pipeline as Songfeng lighting.");

            visuals ??= new ZishiReturnVisuals(transform, ReturnClimate);
            lighting ??= new ZishiReturnLighting(visuals.Root.transform);
            wetPaving ??= new ZishiReturnPaving(paving);
            lighting.Enter(ReturnClimate);

            visuals.SetSky(lighting.Sky, ReturnClimate.Wind, clock);
            wetPaving.Apply(ReturnClimate.Rain);
            visuals.Root.SetActive(true);
            ExteriorActive = true;
        }

        void HideExterior()
        {
            if (!ExteriorActive) return;
            ExteriorActive = false;
            if (visuals.Root) visuals.Root.SetActive(false);
            wetPaving.Restore();
            lighting.Exit(gameObject.scene == SceneManager.GetActiveScene());
        }

        void OnDisable() => HideExterior();

        void OnDestroy()
        {
            lighting?.Dispose();
            visuals?.Dispose();
        }
    }
}

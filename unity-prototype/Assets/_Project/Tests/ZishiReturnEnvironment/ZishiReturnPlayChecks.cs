using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Xingzhe.Arena;
using Xingzhe.Editor;
using Xingzhe.Environment;
using Xingzhe.Progression;
using Object = UnityEngine.Object;

namespace Xingzhe.Tests.Zishi
{
    public sealed class ZishiReturnPlayChecks
    {
        const string SaveKey = "Xingzhe.Yanggu.v1";
        const string PavingName = "紫石街 · 旧石错缝";
        readonly FieldInfo journeyField = typeof(JingyanggangDriver)
            .GetField("journey", BindingFlags.Instance | BindingFlags.NonPublic);

        JingyanggangDriver driver;
        Camera camera;
        Gamepad pad;
        InputSettings.UpdateMode previousUpdate;
        InputSettings.BackgroundBehavior previousBackground;
        InputSettings.EditorInputBehaviorInPlayMode previousFocus;
        bool wasRunningInBackground, inputPrepared;
        Transform town;
        Renderer paving;
        float captureDelta;

        Street Stage => ((YangguJourney)journeyField.GetValue(driver)).StreetStep;
        Vector3 Hero => driver.Hero.position;

        [UnitySetUp]
        public IEnumerator EnterStreetPreview()
        {
            JingyanggangSceneBuilder.PreviewStreet();
            yield return new EnterPlayMode();
            Assert.That(Application.isPlaying, Is.True);
            driver = Object.FindAnyObjectByType<JingyanggangDriver>();
            Assert.That(driver && driver.TownPreview && driver.StreetPreview, Is.True,
                "Use the generated street preview with its temporary progress.");
            camera = driver.View.GetComponent<Camera>();
            town = SceneManager.GetActiveScene().GetRootGameObjects()
                .Single(root => root.name == "阳谷县 · 南街至武家").transform;
            paving = town.Find(PavingName).GetComponent<Renderer>();
            var settings = InputSystem.settings;
            previousUpdate = settings.updateMode;
            previousFocus = settings.editorInputBehaviorInPlayMode;
            previousBackground = settings.backgroundBehavior;
            wasRunningInBackground = Application.runInBackground;
            captureDelta = Time.captureDeltaTime;
            inputPrepared = true;

            settings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Application.runInBackground = true;
            Time.captureDeltaTime = 1f / 30f;
            pad = InputSystem.AddDevice<Gamepad>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator ExitStreetPreview()
        {
            if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
            if (inputPrepared)
            {
                Time.captureDeltaTime = captureDelta;
                Application.runInBackground = wasRunningInBackground;
                var settings = InputSystem.settings;
                settings.updateMode = previousUpdate;
                settings.editorInputBehaviorInPlayMode = previousFocus;
                settings.backgroundBehavior = previousBackground;
                inputPrepared = false;
            }
            if (Application.isPlaying) yield return new ExitPlayMode();
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
                UnityEditor.SceneManagement.NewSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator StreetToDoorToRoomAndBack()
        {
            Assert.That(Stage, Is.EqualTo(Street.Entry));
            Assert.That(Hero.z, Is.EqualTo(40f).Within(.01f));
            var dry = new LightState();
            var originalMaterials = paving.sharedMaterials;
            string saveBefore = PlayerPrefs.GetString(SaveKey);
            bool hadSave = PlayerPrefs.HasKey(SaveKey);

            var cameraBefore = new ViewState(camera);
            byte[] original = Capture("01-street-clear");
            byte[] control = Capture(null);
            var layer = ZishiReturnEnvironment.Bind(town, driver.Hero);
            Assert.That(layer.Returning || layer.ExteriorActive, Is.False);
            dry.AssertRestored();
            cameraBefore.AssertRestored(camera);
            if (original != null)
            {
                byte[] afterBind = Capture(null);
                int dryVariance = ComparePixels(original, control);
                int bindVariance = ComparePixels(control, afterBind);
                Assert.That(bindVariance, Is.LessThanOrEqualTo(Math.Max(1, dryVariance * 2)),
                    $"Dry frames rolling variance {dryVariance}; first-visit bind variance {bindVariance}.");
                Debug.Log($"ZISHI FRAME dry-control={dryVariance} pixels, bound-clear={bindVariance} pixels");
            }

            layer.SetReturning(true);
            Assert.That(layer.ExteriorActive, Is.True);
            Assert.That(RenderSettings.skybox, Is.Not.SameAs(dry.Skybox));
            Assert.That(RenderSettings.fogColor, Is.Not.EqualTo(dry.Fog));
            cameraBefore.AssertRestored(camera);
            Assert.That(QualitySettings.shadowDistance, Is.EqualTo(dry.ShadowDistance));
            byte[] wet = Capture("02-street-return-rain");
            if (original != null) Assert.That(wet.SequenceEqual(original), Is.False);
            AssertPresentation(layer);
            Debug.Log($"ZISHI PASS 街口晴日绑定通过原画面对比，返乡产生雨景，机位一致。hero={Hero:F3} camera={camera.transform.position:F3}");

            yield return HoldUntil(() => Stage == Street.Crowd, 180, Vector2.up, sprint: true);
            // The unchanged first-visit preview enters the existing reunion segment here.
            yield return Press(GamepadButton.Start);
            Assert.That(Stage, Is.EqualTo(Street.Brother));
            yield return Press(GamepadButton.South);
            yield return Press(GamepadButton.Start);
            Assert.That(Stage, Is.EqualTo(Street.Carry));

            float walkStart = Hero.z;
            yield return HoldUntil(() => Hero.z >= 70.5f, 400, Vector2.up);
            Assert.That(Stage, Is.EqualTo(Street.Carry));
            Assert.That(Hero.z - walkStart, Is.GreaterThan(13f));
            Assert.That(layer.ExteriorActive, Is.True);
            Assert.That(Camera.allCameras, Is.EquivalentTo(new[] { camera }));
            yield return HoldUntil(() => Stage == Street.Door, 90, Vector2.up);
            Assert.That(Hero.z, Is.EqualTo(72f).Within(.05f));
            yield return null;

            cameraBefore = new ViewState(camera);
            Capture("04-door-return-rain");
            layer.SetReturning(false);
            dry.AssertRestored();
            cameraBefore.AssertRestored(camera);
            Capture("03-door-clear");
            layer.SetReturning(true);
            cameraBefore.AssertRestored(camera);
            AssertPresentation(layer);
            Debug.Log($"ZISHI PASS 原生输入到门，白幡生效，返乡开关保持同一机位。carry={walkStart:F2}–{Hero.z:F2} camera={camera.transform.position:F3}");

            yield return Press(GamepadButton.South);
            Assert.That(Stage, Is.EqualTo(Street.Kitchen));
            Assert.That(Hero.x, Is.EqualTo(130f).Within(.01f));
            Assert.That(layer.Returning, Is.True);
            Assert.That(layer.ExteriorActive, Is.False);
            Assert.That(town.Find("紫石街 · 返乡环境").gameObject.activeInHierarchy, Is.False);
            dry.AssertRestored();
            Assert.That(Camera.allCameras, Is.EquivalentTo(new[] { camera }));
            Capture("05-interior-dry");
            Debug.Log($"ZISHI PASS 门口 A 进屋，雨线、檐滴、白幡和水膜均停用，堂屋原光照。hero={Hero:F3}");

            yield return HoldUntil(() => Hero.z >= 5.38f, 90, Vector2.up);
            yield return Press(GamepadButton.South);
            yield return HoldUntil(() => Hero.z <= 3.75f, 90, Vector2.down);
            yield return Press(GamepadButton.South);
            Assert.That(Stage, Is.EqualTo(Street.Dinner));
            yield return Press(GamepadButton.South);
            Assert.That(Stage, Is.EqualTo(Street.Morning));
            Assert.That(Hero.z, Is.EqualTo(72f).Within(.05f));
            Assert.That(layer.ExteriorActive, Is.True);
            Assert.That(Camera.allCameras, Is.EquivalentTo(new[] { camera }));
            Debug.Log($"ZISHI PASS 原生取碗、摆碗、出门之后恢复外景雨层。hero={Hero:F3}");

            yield return HoldUntil(() => Hero.z < 37.9f, 275, Vector2.up, sprint: true);
            Assert.That(layer.ExteriorActive, Is.False);
            dry.AssertRestored();
            CollectionAssert.AreEqual(originalMaterials, paving.sharedMaterials);
            var block = new MaterialPropertyBlock();
            paving.GetPropertyBlock(block, 0);
            Assert.That(block.isEmpty, Is.True);
            layer.SetReturning(false);
            Assert.That(PlayerPrefs.HasKey(SaveKey), Is.EqualTo(hadSave));
            Assert.That(PlayerPrefs.GetString(SaveKey), Is.EqualTo(saveBefore));
            Debug.Log($"ZISHI PASS 步行离场恢复晴日雾、环境光、方向光、石面和画质；临时流程未写正式档。hero={Hero:F3}");
        }

        [UnityTest]
        public IEnumerator TurningOffAndDisablingRestoresExistingOverrides()
        {
            var layer = ZishiReturnEnvironment.Bind(town, driver.Hero);
            var cameraBefore = new ViewState(camera);
            var dry = new LightState();
            var marker = new MaterialPropertyBlock();
            var probeColor = new Color(.4f, .6f, .8f, 1f);
            marker.SetColor("_Color", probeColor);
            marker.SetFloat("_Glossiness", .17f);
            paving.SetPropertyBlock(marker, 0);
            var check = new MaterialPropertyBlock();

            layer.SetReturning(true);
            layer.SetReturning(true);
            paving.GetPropertyBlock(check, 0);
            Assert.That(check.GetColor("_Color"), Is.Not.EqualTo(probeColor));
            Assert.That(check.GetFloat("_Glossiness"), Is.EqualTo(.51f).Within(.001f));
            layer.enabled = false;
            Assert.That(layer.ExteriorActive, Is.False);
            dry.AssertRestored();
            cameraBefore.AssertRestored(camera);
            paving.GetPropertyBlock(check, 0);
            Assert.That(check.GetColor("_Color"), Is.EqualTo(probeColor));
            Assert.That(check.GetFloat("_Glossiness"), Is.EqualTo(.17f));

            layer.enabled = true;
            yield return null;
            yield return null;
            Assert.That(layer.ExteriorActive, Is.True);
            layer.SetReturning(false);
            layer.SetReturning(false);
            dry.AssertRestored();
            cameraBefore.AssertRestored(camera);
            paving.GetPropertyBlock(check, 0);
            Assert.That(check.GetColor("_Color"), Is.EqualTo(probeColor));
            Assert.That(check.GetFloat("_Glossiness"), Is.EqualTo(.17f));
            Debug.Log("ZISHI PASS 重复开关和组件禁用恢复材质属性覆盖，未改变主镜头。");
        }

        void AssertPresentation(ZishiReturnEnvironment layer)
        {
            Assert.That(layer.ExteriorActive, Is.True);
            var effects = town.Find("紫石街 · 返乡环境");
            Assert.That(effects.gameObject.activeInHierarchy, Is.True);
            foreach (string name in new[] { "露天雨线", "屋檐滴水", "石缝积水", "武家门前白幡" })
            {
                var renderer = effects.Find(name).GetComponent<MeshRenderer>();
                Assert.That(renderer.enabled && renderer.gameObject.activeInHierarchy, Is.True, name);
            }
            Assert.That(effects.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(Camera.allCameras, Is.EquivalentTo(new[] { camera }));
        }

        IEnumerator Press(GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            yield return null;
        }

        IEnumerator HoldUntil(Func<bool> reached, int frameLimit, Vector2 direction, bool sprint = false)
        {
            var intent = new GamepadState { leftStick = direction };
            InputSystem.QueueStateEvent(pad, intent.WithButton(GamepadButton.LeftStick, sprint));
            for (int frame = 0; frame < frameLimit && !reached(); frame++) yield return null;
            string input = $"pad={pad.leftStick.ReadValue()}, delta={Time.deltaTime}, playing={Application.isPlaying}";
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            Assert.That(reached(), Is.True, $"Input path stalled at {Stage}, position {Hero:F3}, {input}.");
        }

        byte[] Capture(string fileName)
        {
            string folder = System.Environment.GetEnvironmentVariable("ZISHI_CAPTURE_DIR");
            if (string.IsNullOrEmpty(folder)) return null;
            Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null));
            const int width = 1600, height = 900;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var copy = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                byte[] png = copy.EncodeToPNG();
                if (fileName != null)
                {
                    Directory.CreateDirectory(folder);
                    File.WriteAllBytes(Path.Combine(folder, fileName + ".png"), png);
                }
                return png;
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(copy);
            }
        }

        static int ComparePixels(byte[] first, byte[] second)
        {
            if (first.SequenceEqual(second)) return 0;
            var a = new Texture2D(2, 2);
            var b = new Texture2D(2, 2);
            try
            {
                Assert.That(a.LoadImage(first) && b.LoadImage(second), Is.True);
                var before = a.GetPixels32();
                var after = b.GetPixels32();
                Assert.That(after.Length, Is.EqualTo(before.Length));
                int changed = 0;
                for (int i = 0; i < before.Length; i++)
                    if (!before[i].Equals(after[i])) changed++;
                return changed;
            }
            finally
            {
                Object.Destroy(a);
                Object.Destroy(b);
            }
        }

        readonly struct ViewState
        {
            readonly Vector3 position;
            readonly Quaternion rotation;
            readonly CameraClearFlags clear;
            readonly Color background;
            readonly float fov;
            readonly bool hdr;

            public ViewState(Camera lens)
            {
                position = lens.transform.position;
                rotation = lens.transform.rotation;
                clear = lens.clearFlags;
                background = lens.backgroundColor;
                fov = lens.fieldOfView;
                hdr = lens.allowHDR;
            }

            public void AssertRestored(Camera lens)
            {
                Assert.That(lens.transform.position, Is.EqualTo(position));
                Assert.That(lens.transform.rotation, Is.EqualTo(rotation));
                Assert.That(lens.clearFlags, Is.EqualTo(clear));
                Assert.That(lens.backgroundColor, Is.EqualTo(background));
                Assert.That(lens.fieldOfView, Is.EqualTo(fov));
                Assert.That(lens.allowHDR, Is.EqualTo(hdr));
                Assert.That(Camera.allCameras, Is.EquivalentTo(new[] { lens }));
            }
        }

        sealed class LightState
        {
            public readonly Color Fog = RenderSettings.fogColor;
            public readonly Material Skybox = RenderSettings.skybox;
            public readonly float ShadowDistance = QualitySettings.shadowDistance;
            readonly Light renderSun = RenderSettings.sun;
            readonly Light sun = Object.FindObjectsByType<Light>().Single(light => light.type == LightType.Directional);
            readonly Vector3 ambient = new Vector3(RenderSettings.ambientIntensity, RenderSettings.fogDensity,
                RenderSettings.fog ? 1f : 0f);
            readonly AmbientMode ambientMode = RenderSettings.ambientMode;
            readonly FogMode fogMode = RenderSettings.fogMode;
            readonly Color sky = RenderSettings.ambientSkyColor;
            readonly Color equator = RenderSettings.ambientEquatorColor;
            readonly Color ground = RenderSettings.ambientGroundColor;
            readonly Color sunColor;
            readonly float intensity, shadow;
            readonly Quaternion rotation;

            public LightState()
            {
                sunColor = sun.color;
                intensity = sun.intensity;
                shadow = sun.shadowStrength;
                rotation = sun.transform.rotation;
            }

            public void AssertRestored()
            {
                Assert.That(RenderSettings.fogColor, Is.EqualTo(Fog));
                Assert.That(RenderSettings.fogDensity, Is.EqualTo(ambient.y));
                Assert.That(RenderSettings.fog, Is.EqualTo(ambient.z == 1f));
                Assert.That(RenderSettings.fogMode, Is.EqualTo(fogMode));
                Assert.That(RenderSettings.ambientMode, Is.EqualTo(ambientMode));
                Assert.That(RenderSettings.ambientIntensity, Is.EqualTo(ambient.x));
                Assert.That(RenderSettings.ambientSkyColor, Is.EqualTo(sky));
                Assert.That(RenderSettings.ambientEquatorColor, Is.EqualTo(equator));
                Assert.That(RenderSettings.ambientGroundColor, Is.EqualTo(ground));
                Assert.That(RenderSettings.skybox, Is.EqualTo(Skybox));
                Assert.That(RenderSettings.sun, Is.EqualTo(renderSun));
                Assert.That(sun.color, Is.EqualTo(sunColor));
                Assert.That(sun.intensity, Is.EqualTo(intensity));
                Assert.That(sun.shadowStrength, Is.EqualTo(shadow));
                Assert.That(Quaternion.Angle(rotation, sun.transform.rotation), Is.LessThan(.02f));
                Assert.That(QualitySettings.shadowDistance, Is.EqualTo(ShadowDistance));
            }
        }
    }
}

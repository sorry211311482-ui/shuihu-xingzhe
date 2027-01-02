#if UNITY_EDITOR
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Xingzhe.Arena;
using Xingzhe.Editor;
using Xingzhe.Progression;

public sealed class HighwayVitalsReel
{
    const int Fps = 24, Width = 704, Height = 720, Frames = 324;
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    readonly string output = System.Environment.GetEnvironmentVariable("XINGZHE_QA_REEL");

    [UnityTest]
    public IEnumerator CaptureHighway()
    {
        Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null));
        Assert.That(output, Is.Not.Null.And.Not.Empty);
        Directory.CreateDirectory(output);
        var trace = new StringBuilder("frame,hp,energy,action,rootX,rootZ,chest,shoulder,head\n");
        var previous = SceneManager.GetActiveScene();
        var scene = SceneManager.CreateScene("Highway vitals recording");
        SceneManager.SetActiveScene(scene);
        float previousCaptureDelta = Time.captureDeltaTime;
        Time.captureFramerate = Fps;

        var builder = new JingyanggangSceneBuilder();
        typeof(JingyanggangSceneBuilder).GetMethod("Assemble", Instance).Invoke(builder, null);
        var driver = scene.GetRootGameObjects().Select(root => root.GetComponent<JingyanggangDriver>()).Single(d => d);
        driver.TownPreview = true;
        driver.gameObject.AddComponent<HighwayPreview>();
        RenderTexture buffer = null;
        Texture2D pixels = null;
        try
        {
            yield return null;
            yield return null;
            var type = typeof(JingyanggangDriver);
            var road = (Highway)type.GetField("highway", Instance).GetValue(driver);
            var step = type.GetMethod("DriveHighway", Instance);
            var dodge = type.GetField("dodge", Instance);
            driver.enabled = false;
            Assert.That(road.Journey.Wear(2), Is.True);
            road.Z = 6.1f;
            driver.Route.ResetActors();
            var assigned = driver.View.GetComponent<Camera>();
            assigned.enabled = false;
            var camera = new GameObject("Review camera").AddComponent<Camera>();
            camera.CopyFrom(assigned);
            camera.enabled = false;
            camera.cullingMask &= ~(1 << 5);
            camera.fieldOfView = 34;
            camera.nearClipPlane = .08f;
            buffer = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 2
            };
            buffer.Create();
            camera.targetTexture = buffer;
            camera.aspect = Width / (float)Height;
            pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var chest = Bone("Spine2");
            var shoulder = Bone("LeftShoulder");
            var head = Bone("Head");
            var chestZero = chest.localRotation;
            var shoulderZero = shoulder.localRotation;
            var headZero = head.localRotation;
            var recorder = camera.gameObject.AddComponent<HighwayReelFrame>();
            Debug.Log($"Highway capture {SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType} {Width}x{Height} at {Fps} fps");

            for (int frame = 0; frame < Frames; frame++)
            {
                switch (frame)
                {
                    case 24: road.Hp = road.Journey.MaxHp / 4; break;
                    case 76: road.Hp = road.Journey.MaxHp; road.Energy = 0; break;
                    case 120: road.Hp = road.Journey.MaxHp / 4; break;
                    case 288: road.Hp = 0; break;
                    case 304: Drive(retry: true); break;
                }
                if (frame >= 168 && frame < 204)
                {
                    Drive(move: Vector3.forward * .32f);
                    road.Energy = 0;
                }
                if (frame >= 204 && frame < 288)
                    Drive(guard: frame >= 260 && frame < 270, evade: frame == 270);

                int frameNumber = frame;
                recorder.Capture = () => SaveFrame(frameNumber);
                yield return null;
            }
            File.WriteAllText(Path.Combine(output, "trace.csv"), trace.ToString());

            void SaveFrame(int frame)
            {
                Vector3 anchor = driver.Hero.position;
                // Fixed review angle and focal length. Follow the same authored root on both recordings.
                camera.transform.position = anchor + new Vector3(2.42f, 1.56f, 3.18f);
                camera.transform.LookAt(anchor + new Vector3(0, 1.02f, 0));
                camera.Render();
                var active = RenderTexture.active;
                RenderTexture.active = buffer;
                pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                RenderTexture.active = active;
                File.WriteAllBytes(Path.Combine(output, $"{frame:D4}.png"), pixels.EncodeToPNG());
                trace.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4:F5},{5:F5},{6:F3},{7:F3},{8:F3}",
                    frame, road.Hp, road.Energy, road.State(), road.X, road.Z,
                    Quaternion.Angle(chestZero, chest.localRotation),
                    Quaternion.Angle(shoulderZero, shoulder.localRotation),
                    Quaternion.Angle(headZero, head.localRotation)));
            }

            Transform Bone(string name) => driver.Hero.GetComponentsInChildren<Transform>()
                .Single(bone => bone.name.EndsWith(":" + name, System.StringComparison.Ordinal));
            void Drive(Vector3 move = default, bool guard = false, bool evade = false, bool retry = false)
            {
                dodge.SetValue(driver, evade);
                step.Invoke(driver, new object[] { move, false, false, retry, guard, 1f / Fps });
            }
        }
        finally
        {
            var active = RenderTexture.active;
            if (active == buffer) RenderTexture.active = null;
            if (pixels) Object.Destroy(pixels);
            if (buffer) Object.Destroy(buffer);
            Time.captureDeltaTime = previousCaptureDelta;
            SceneManager.SetActiveScene(previous);
            SceneManager.UnloadSceneAsync(scene);
        }
        yield return null;
    }
}

[DefaultExecutionOrder(2000)]
public sealed class HighwayReelFrame : MonoBehaviour
{
    internal System.Action Capture;

    void LateUpdate()
    {
        var callback = Capture;
        Capture = null;
        callback?.Invoke();
    }
}
#endif

using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Xingzhe.ZishiCase.Tests
{
    public sealed class CasePreviewTests
    {
        static readonly string[] Orders = { "WYH", "WHY", "YWH", "YHW", "HWY", "HYW" };
        GameObject root;
        string scratch;

        [SetUp]
        public void SetUp()
        {
            scratch = Path.Combine(Path.GetTempPath(), "zishi-play-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratch);
        }

        [TearDown]
        public void TearDown()
        {
            if (root) UnityEngine.Object.DestroyImmediate(root);
            if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
        }

        [UnityTest]
        public IEnumerator TwelveRoutesWalkThroughTheInteractiveScene()
        {
            var routes = 0;
            foreach (var cake in new[] { false, true })
            foreach (var order in Orders)
            {
                var preview = Create(Path.Combine(scratch, $"{cake}-{order}.json"));
                yield return null;
                var pictures = cake && order == Orders[0];
                OpenInvestigation(preview, cake, pictures);
                if (pictures)
                {
                    Go(preview, "zone.wu_room");
                    Assert.That(Press(preview).EventId, Is.EqualTo("event.inspect_bowl"));
                    Assert.That(preview.ShownSubtitle, Does.Contain("豁口"));
                    Capture(preview, "03-WuHouse-Bowl");
                }
                Go(preview, "zone.shoemaker");
                Assert.That(preview.Session.Subtitle?.Id, Is.EqualTo(cake ? "line.shoe_hail" : null));
                if (cake && order != "HYW")
                    Assert.That(Press(preview).NewEvidence, Is.EqualTo(1));
                else if (!cake)
                    Assert.That(Press(preview).Accepted, Is.False);

                foreach (var name in order) Interview(preview, name);
                Assert.That(preview.Session.Objective.id, Is.EqualTo("objective.petition"));
                Finish(preview, pictures);
                Debug.Log($"[ZishiCase Play] {(cake ? "已送饼" : "未送饼")} {order} 完成，案卷 {preview.Session.EvidenceCount} 条");
                routes++;
                UnityEngine.Object.Destroy(root);
                yield return null;
            }
            Assert.That(routes, Is.EqualTo(12));
        }

        [UnityTest]
        public IEnumerator MoveDuringSpeechAndReopenThePreviewFromItsOwnFile()
        {
            var path = Path.Combine(scratch, "resume.json");
            var preview = Create(path);
            yield return null;
            OpenInvestigation(preview, true, false);
            Interview(preview, 'W');
            Interview(preview, 'Y');
            Go(preview, "zone.he_workbench");
            Assert.That(Press(preview).EventId, Is.EqualTo("event.ask_he"));
            preview.Process(default, 2.72f);
            Assert.That(preview.Session.Subtitle?.Id, Is.EqualTo("line.he_hurry"));
            var savedPosition = preview.Position;
            Drive(preview, new Vector2(0, savedPosition.y));
            Assert.That(Vector2.Distance(preview.Position, savedPosition), Is.GreaterThan(3f));
            Assert.That(preview.Session.PendingSubtitles, Is.Zero);
            Assert.That(preview.ShownSubtitle, Is.Empty);
            Assert.That(preview.Session.HasEvidence("evidence.he_saw_funeral"), Is.True);
            Assert.That(preview.Session.HasEvidence("evidence.funeral_slip"), Is.False);
            Go(preview, "zone.county_desk");
            Assert.That(Press(preview).Accepted, Is.False);
            UnityEngine.Object.Destroy(root);
            yield return null;

            preview = Create(path);
            Assert.That(preview.CanResume, Is.True);
            preview.Process(new CaseInput { Resume = true }, .02f);
            Assert.That(Vector2.Distance(preview.Position, savedPosition), Is.LessThan(.01f));
            Assert.That(preview.Session.PendingSubtitles, Is.Zero);
            Assert.That(preview.Session.CakeDelivered, Is.True);
            Assert.That(Press(preview).EventId, Is.EqualTo("event.inspect_slip"));
            Assert.That(Press(preview, alternate: true).NewEvidence, Is.Zero);
            Finish(preview, false);
            UnityEngine.Object.Destroy(root);
            yield return null;

            preview = Create(path);
            preview.Process(new CaseInput { Resume = true }, .02f);
            Assert.That(preview.Session.Objective.id, Is.EqualTo("objective.lion_lead"));
            Assert.That(preview.ShownSubtitle, Is.Empty);
            var state = File.ReadAllText(path);
            Assert.That(Press(preview).NewRewards, Is.Zero);
            Assert.That(preview.LastInteraction.NeedsSave, Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo(state));
        }

        [UnityTest]
        public IEnumerator StreetAssetsAreOptionalAndNativeUiRenders()
        {
            var preview = Create(Path.Combine(scratch, "scenery.json"), useAvailableModels: true);
            yield return null;
#if UNITY_EDITOR
            var available = AssetDatabase.LoadAssetAtPath<GameObject>(CasePreview.StreetAsset);
            var candidates = new[] { "Yamen", "Gate", "Stalls" };
            var names = available ? available.GetComponentsInChildren<MeshRenderer>(true).Select(item => item.name) : Enumerable.Empty<string>();
            Assert.That(preview.ReusedStreetParts, Is.EqualTo(candidates.Intersect(names).Count()));
#endif
            OpenInvestigation(preview, false, false);
            Go(preview, "zone.wu_room");
            Assert.That(Press(preview).EventId, Is.EqualTo("event.inspect_bowl"));
            if (EvidenceDirectory() != null)
            {
                Assert.That(preview.HasChineseFont, Is.True, "截图环境须有可显示中文字的字体");
                if (preview.ReusedStreetParts > 0)
                {
                    Capture(preview, "07-Reused-Yanggu-Bowl");
                    Go(preview, "zone.county_steps");
                }
                Capture(preview, preview.ReusedStreetParts == 0 ? "06-Placeholder-Street" : "06-Reused-Yanggu-Street");
            }
        }

        CasePreview Create(string path, bool useAvailableModels = false)
        {
            root = new GameObject("疑案 PlayMode 验证");
            var preview = root.AddComponent<CasePreview>();
            // 传入与 Update 相同的操作帧，保持实际场景移动、点位、字幕和界面完整运行。
            preview.enabled = false;
            GameObject street = null, bowl = null;
#if UNITY_EDITOR
            if (useAvailableModels)
            {
                street = AssetDatabase.LoadAssetAtPath<GameObject>(CasePreview.StreetAsset);
                bowl = AssetDatabase.LoadAssetAtPath<GameObject>(CasePreview.BowlAsset);
            }
#endif
            preview.Initialize(path, street, bowl);
            return preview;
        }

        static void OpenInvestigation(CasePreview preview, bool cake, bool pictures)
        {
            preview.Process(new CaseInput { StartDelivered = cake, StartUndelivered = !cake }, .02f);
            Drive(preview, new Vector2(4.2f, .8f));
            Assert.That(Press(preview).Accepted, Is.False);
            Drive(preview, new Vector2(0f, 3f));
            Assert.That(Press(preview).EventId, Is.EqualTo("preview.deliver_warrant"));
            if (pictures) Capture(preview, "01-Tokyo-Receipt");
            Drive(preview, new Vector2(4.2f, .8f));
            Assert.That(Press(preview).EventId, Is.EqualTo("preview.return_to_yanggu"));
            Go(preview, "zone.wu_door");
            Assert.That(preview.Session.Objective.id, Is.EqualTo("objective.knock"));
            Assert.That(Press(preview).EventId, Is.EqualTo("event.knock"));
            Assert.That(Press(preview).EventId, Is.EqualTo("event.ask_pan"));
            if (pictures) Capture(preview, "02-WuDoor-News");
        }

        static void Interview(CasePreview preview, char name)
        {
            var zone = name == 'W' ? "zone.wang_tea" : name == 'Y' ? "zone.yun_lane" : "zone.he_workbench";
            Go(preview, zone);
            Assert.That(Press(preview).NewEvidence, Is.GreaterThan(0), zone);
            if (name == 'H') Assert.That(Press(preview).EventId, Is.EqualTo("event.inspect_slip"));
        }

        static void Finish(CasePreview preview, bool pictures)
        {
            Go(preview, "zone.county_steps");
            Assert.That(Press(preview).Accepted, Is.False);
            Go(preview, "zone.county_desk");
            Assert.That(Press(preview).EventId, Is.EqualTo("event.file_complaint"));
            preview.Process(new CaseInput { Journal = true, Page = 40 }, 2.62f);
            Assert.That(preview.ShownSubtitle, Does.Contain("先不收"));
            Assert.That(preview.ShownJournal, Is.Not.Empty);
            if (pictures)
            {
                preview.Process(new CaseInput { Page = -1 }, .01f);
                Assert.That(preview.ShownJournal, Does.Contain("副签"));
                Capture(preview, "04-County-Journal");
            }
            Go(preview, "zone.county_steps");
            Assert.That(Press(preview).NewRewards, Is.EqualTo(1));
            Assert.That(preview.Session.Objective.id, Is.EqualTo("objective.lion_lead"));
            preview.Process(new CaseInput { Page = 40 }, 2.82f);
            Assert.That(preview.ShownSubtitle, Does.Contain("狮子楼二楼"));
            Assert.That(preview.ShownJournal, Does.Contain("席位").Or.Contain("二楼"));
            if (pictures) Capture(preview, "05-LionTower-Lead");
            Assert.That(Press(preview).NewRewards, Is.Zero);
        }

        static CaseInteraction Press(CasePreview preview, bool alternate = false)
        {
            preview.Process(new CaseInput { Use = !alternate, Alternate = alternate }, .01f);
            return preview.LastInteraction;
        }

        static void Go(CasePreview preview, string zone)
        {
            var destination = CaseMap.Points(CaseTravel.Yanggu).Single(point => point.Zone == zone).Position;
            var current = preview.Position;
            if (current.x < -4.8f && current.y < 16f) Drive(preview, new Vector2(current.x, 10.55f));
            else if (current.x < -2.46f && current.y > 16f) Drive(preview, new Vector2(current.x, 17.6f));
            Drive(preview, new Vector2(0, preview.Position.y));
            if (zone == "zone.yun_lane")
            {
                Drive(preview, new Vector2(0, 10.55f));
                Drive(preview, new Vector2(destination.x, 10.55f));
            }
            else if (zone == "zone.wu_room")
            {
                Drive(preview, new Vector2(0, 17.6f));
                Drive(preview, new Vector2(destination.x, 17.6f));
            }
            else Drive(preview, new Vector2(0, destination.y));
            Drive(preview, destination);
            Assert.That(preview.Session.Zone, Is.EqualTo(zone));
        }

        static void Drive(CasePreview preview, Vector2 destination)
        {
            for (var i = 0; i < 260; i++)
            {
                var delta = destination - preview.Position;
                if (delta.sqrMagnitude < .001f) return;
                preview.Process(new CaseInput { Move = delta.normalized, Run = true }, Mathf.Min(.05f, delta.magnitude / 5.9f));
            }
            Assert.Fail($"移动未到达 {destination}，停在 {preview.Position}");
        }

        static string EvidenceDirectory()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-zishiEvidence");
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        static void Capture(CasePreview preview, string filename)
        {
            var directory = EvidenceDirectory();
            if (directory == null) return;
            Directory.CreateDirectory(directory);
            var camera = preview.PreviewCamera;
            var target = new RenderTexture(1280, 720, 24);
            var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                pixels.Apply();
                // 工程清单未启用 ImageConversion。直接写标准 RGB PPM，可在验收目录转为 PNG。
                var bytes = pixels.GetRawTextureData();
                var header = Encoding.ASCII.GetBytes($"P6\n{pixels.width} {pixels.height}\n255\n");
                var rowBytes = pixels.width * 3;
                using var output = File.Create(Path.Combine(directory, filename + ".ppm"));
                output.Write(header, 0, header.Length);
                for (var row = pixels.height - 1; row >= 0; row--) output.Write(bytes, row * rowBytes, rowBytes);
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                target.Release();
                UnityEngine.Object.Destroy(target);
                UnityEngine.Object.Destroy(pixels);
            }
        }
    }
}

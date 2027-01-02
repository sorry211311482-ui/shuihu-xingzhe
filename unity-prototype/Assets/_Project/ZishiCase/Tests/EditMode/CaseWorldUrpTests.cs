using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Xingzhe.ZishiCase.Tests
{
    public sealed class CaseWorldUrpTests
    {
        private GameObject _root;
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "zishicase-urp-edit-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
        }

        [Test]
        public void CaseWorldUrpEnhancer_UpgradesAllMaterialsAndFbx_PreservesDisabledCollidersAndCaseMapContract()
        {
            _root = new GameObject("ZishiCaseUrpEditVerification");
            var preview = _root.AddComponent<CasePreview>();
            preview.enabled = false;

            var streetFbx = AssetDatabase.LoadAssetAtPath<GameObject>(CasePreview.StreetAsset);
            var bowlFbx = AssetDatabase.LoadAssetAtPath<GameObject>(CasePreview.BowlAsset);
            Assert.IsNotNull(streetFbx, "Street.fbx must exist.");
            Assert.IsNotNull(bowlFbx, "Bowl0.fbx must exist.");

            preview.Initialize(Path.Combine(_tempDir, "urp-check.json"), streetFbx, bowlFbx);
            Assert.AreEqual(3, preview.ReusedStreetParts, "Yamen, Gate, and Stalls from Street.fbx must be reused.");

            // 1. Orthographic camera & URP Post-Processing Volume active
            Camera cam = preview.PreviewCamera;
            Assert.IsNotNull(cam);
            Assert.IsTrue(cam.orthographic);
            Assert.AreEqual(6.7f, cam.orthographicSize, 1e-4f);
            Assert.IsTrue(cam.allowHDR);

            var volume = _root.GetComponentInChildren<Volume>(true);
            Assert.IsNotNull(volume, "CaseWorld must attach an active URP post-processing Volume.");
            Assert.IsNotNull(volume.sharedProfile);
            Assert.IsTrue(volume.sharedProfile.TryGet(out Tonemapping _));
            Assert.IsTrue(volume.sharedProfile.TryGet(out WhiteBalance whiteBal));
            Assert.IsTrue(volume.sharedProfile.TryGet(out SplitToning _));
            Assert.IsTrue(volume.sharedProfile.TryGet(out Bloom _));
            Assert.IsTrue(volume.sharedProfile.TryGet(out Vignette _));

            // 2. Zero enabled Colliders anywhere in CaseWorld, and ZERO Colliders on newly added URP enhancer props/anchors/shadows!
            foreach (var col in _root.GetComponentsInChildren<Collider>(true))
            {
                Assert.IsFalse(col.enabled, $"Collider on '{col.name}' must remain disabled to honor CaseMap 2D walk contract.");
            }
            foreach (string enhancerGroup in new[]
                     {
                         "开封府驿署 · URP公廨陈设",
                         "紫石街疑案 · URP现场物证细节",
                         "东京勘查点地面锚点",
                         "阳谷勘查点地面锚点"
                     })
            {
                Transform grp = FindChildByName(_root.transform, enhancerGroup);
                Assert.IsNotNull(grp, "Missing enhancer group: " + enhancerGroup);
                Assert.AreEqual(0, grp.GetComponentsInChildren<Collider>(true).Length,
                    enhancerGroup + " must add zero Colliders.");
            }

            // 3. Key forensic & architectural URP props exist
            foreach (string propName in new[]
                     {
                         "开封府朱漆立柱", "公案卷轴", "官印朱匣",
                         "武家封门斜木板", "武家素白封条", "冷灶残灰堆", "熄灭残炭",
                         "王婆茶坊门帘左幅", "王婆茶幌布幡", "何九叔收殓布囊", "狮子楼二楼暖窗"
                     })
            {
                Assert.IsNotNull(FindChildByName(_root.transform, propName), "Missing forensic/sandbox detail: " + propName);
            }

            // 4. Wet bluestone normal maps, reused FBX PBR materials, foot contact shadows & ground anchors all have valid URP shaders
            int rendererCount = 0;
            int wetStoneWithNormals = 0;
            int footShadows = 0;
            int groundAnchors = 0;

            foreach (var r in _root.GetComponentsInChildren<Renderer>(true))
            {
                rendererCount++;
                if (r.name == "脚底接触影")
                {
                    footShadows++;
                    Assert.IsNull(r.GetComponent<Collider>());
                    Assert.AreEqual("Universal Render Pipeline/Unlit", r.sharedMaterial.shader.name);
                }
                if (r.name.StartsWith("勘查地面锚点 ·", StringComparison.Ordinal))
                {
                    groundAnchors++;
                    Assert.IsNull(r.GetComponent<Collider>());
                    Assert.AreEqual("Universal Render Pipeline/Unlit", r.sharedMaterial.shader.name);
                }
                if (r.name == "青石板")
                {
                    Assert.IsNotNull(r.sharedMaterial.GetTexture("_BumpMap"), "Wet bluestone slab must carry GneissNormal map.");
                    Assert.Greater(r.sharedMaterial.GetFloat("_Smoothness"), 0.50f, "Rain-wet bluestone must have wet specular smoothness.");
                    wetStoneWithNormals++;
                }

                foreach (var m in r.sharedMaterials)
                {
                    Assert.IsNotNull(m, r.name + " has null material.");
                    Assert.IsNotNull(m.shader, r.name + " has null shader.");
                    Assert.IsTrue(m.shader.isSupported, $"{r.name} shader {m.shader.name} unsupported.");
                    Assert.AreNotEqual("Hidden/InternalErrorShader", m.shader.name, r.name + " uses magenta error shader.");
                    Assert.AreNotEqual("Standard", m.shader.name, r.name + " still uses Built-in Standard shader under URP.");
                }
            }

            Assert.Greater(rendererCount, 200);
            Assert.Greater(wetStoneWithNormals, 80);
            Assert.AreEqual(9, footShadows, "All 9 characters (Wu Song + Tokyo clerk + 7 Yanggu NPCs) should have soft foot contact shadows.");
            Assert.AreEqual(10, groundAnchors, "2 Tokyo + 8 Yanggu investigation points should have restrained ground anchors.");

            // 5. Tokyo Dawn-Mist -> Yanggu Post-Rain Cold Suspense lighting transition & CaseMap invariance
            float tokyoTemp = whiteBal.temperature.value;
            Assert.Less(tokyoTemp, 0f, "Tokyo dawn mist should carry a crisp cool tone.");

            preview.Process(new CaseInput { StartDelivered = true }, 0.02f);
            // Deliver warrant at TokyoDesk (0, 3) & depart at TokyoGate (4.2, 0.8)
            while ((new Vector2(0f, 3f) - preview.Position).sqrMagnitude > 0.01f)
                preview.Process(new CaseInput { Move = (new Vector2(0f, 3f) - preview.Position).normalized, Run = true }, 0.04f);
            preview.Process(new CaseInput { Use = true }, 0.02f);
            while ((new Vector2(4.2f, 0.8f) - preview.Position).sqrMagnitude > 0.01f)
                preview.Process(new CaseInput { Move = (new Vector2(4.2f, 0.8f) - preview.Position).normalized, Run = true }, 0.04f);
            preview.Process(new CaseInput { Use = true }, 0.02f);

            Assert.AreEqual(CaseTravel.Yanggu, preview.Session.Travel);
            Assert.AreEqual(new Vector2(0f, 4.7f), preview.Position);
            Assert.Less(whiteBal.temperature.value, tokyoTemp, "Yanggu post-rain investigation shifts even colder than Tokyo morning.");
            Assert.IsFalse(CaseMap.CanWalk(CaseTravel.Yanggu, new Vector2(-5.15f, 18.2f), opened: false));
            Assert.IsTrue(CaseMap.CanWalk(CaseTravel.Yanggu, new Vector2(-5.15f, 18.2f), opened: true));
        }

        private static Transform FindChildByName(Transform root, string name)
        {
            var q = new Queue<Transform>();
            q.Enqueue(root);
            while (q.Count > 0)
            {
                var cur = q.Dequeue();
                if (cur.name == name) return cur;
                for (int i = 0; i < cur.childCount; i++)
                    q.Enqueue(cur.GetChild(i));
            }
            return null;
        }
    }
}

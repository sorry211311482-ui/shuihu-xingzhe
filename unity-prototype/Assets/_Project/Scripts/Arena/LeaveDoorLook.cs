#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using UnityEngine;
using Xingzhe.Progression;
using static UnityEngine.Mathf;

namespace Xingzhe.Arena
{
    // Six-shot 30s real-time performance for 《留门》 (Dinner -> Morning).
    public sealed class LeaveDoorLook
    {
        public const float OneFingerCrackMeters = .030f;

        readonly JingyanggangDriver d;
        Camera cam;
        Transform table, brother, stage, outdoorStage;
        Transform windowPaper, activeDoorLeaf, fixedDoorLeaf, innerBraceHand, outdoorBraceHand;
        Transform parcel, cake0, cake1, pouch, knotLoop;
        Material paperMat;
        Light sceneSun;
        Color savedSunColor, savedAmbientSky, savedCamBg;
        float savedSunIntensity, normalFov, nearClip;
        bool hadSun;

        WuSongStride stride;
        BasketPose basketPose;
        BakerPose bakerPose;
        bool wasStride, wasBasket, wasBaker;
        ChopsticksLook.HumanoidRig heroRig, brotherRig;

        readonly List<System.Action> restore = new List<System.Action>();
        readonly List<Object> transientAssets = new List<Object>();

        public float CurrentDoorGapMeters { get; private set; }
        public float DawnProgress { get; private set; }
        public float InnerHandHoldWeight { get; private set; }

        public Vector3 WuDaEyeWorldPosition =>
            brotherRig != null ? brotherRig.EyePosition :
            (brother ? brother.position + Vector3.up * 1.23f : new Vector3(130.57f, 1.23f, .94f));

        public LeaveDoorLook(JingyanggangDriver driver)
        {
            d = driver;
        }

        static void Discard(Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        Transform MakePart(Transform parent, string name, PrimitiveType shape, Color tint, Vector3 localPos, Vector3 scale, out Material createdMat)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = name;
            Discard(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            createdMat = null;
            var renderer = go.GetComponent<Renderer>();
            if (renderer && renderer.sharedMaterial)
            {
                createdMat = new Material(renderer.sharedMaterial) { color = tint, name = name + "_Mat" };
                transientAssets.Add(createdMat);
                renderer.sharedMaterial = createdMat;
            }
            return go.transform;
        }

        Transform MakePart(Transform parent, string name, PrimitiveType shape, Color tint, Vector3 localPos, Vector3 scale)
            => MakePart(parent, name, shape, tint, localPos, scale, out _);

        void SaveTransform(Transform tr)
        {
            if (!tr) return;
            var parent = tr.parent;
            var pos = tr.localPosition;
            var rot = tr.localRotation;
            var scale = tr.localScale;
            bool active = tr.gameObject.activeSelf;
            restore.Add(() =>
            {
                if (!tr) return;
                tr.gameObject.SetActive(active);
                tr.SetParent(parent, false);
                tr.localPosition = pos;
                tr.localRotation = rot;
                tr.localScale = scale;
            });
        }

        public void Begin(Camera lens)
        {
            cam = lens;
            table = d.ResolveTable();
            brother = d.ResolveHomeBrother();

            if (cam)
            {
                normalFov = cam.fieldOfView;
                nearClip = cam.nearClipPlane;
                savedCamBg = cam.backgroundColor;
                cam.nearClipPlane = .04f;
            }

            savedAmbientSky = RenderSettings.ambientSkyColor;
            sceneSun = RenderSettings.sun ? RenderSettings.sun : Object.FindFirstObjectByType<Light>();
            if (sceneSun)
            {
                hadSun = true;
                savedSunColor = sceneSun.color;
                savedSunIntensity = sceneSun.intensity;
            }

            if (d.Hero)
            {
                SaveTransform(d.Hero);
                stride = d.Hero.GetComponent<WuSongStride>();
                wasStride = stride && stride.enabled;
                if (stride) stride.enabled = false;
                basketPose = d.Hero.GetComponent<BasketPose>();
                wasBasket = basketPose && basketPose.enabled;
                if (basketPose) basketPose.enabled = false;
                heroRig = new ChopsticksLook.HumanoidRig(d.Hero);
            }

            if (brother)
            {
                SaveTransform(brother);
                brother.gameObject.SetActive(true);
                bakerPose = brother.GetComponent<BakerPose>();
                wasBaker = bakerPose && bakerPose.enabled;
                if (bakerPose) bakerPose.enabled = false;
                brotherRig = new ChopsticksLook.HumanoidRig(brother);
            }

            foreach (var item in new[]
            {
                d.Staff, d.ActiveCuffModel, d.ActiveBladeModel,
                d.Hero ? d.Hero.Find("LeftContact") : null,
                d.Hero ? d.Hero.Find("RightContact") : null
            })
            {
                if (!item) continue;
                bool visible = item.gameObject.activeSelf;
                restore.Add(() => { if (item) item.gameObject.SetActive(visible); });
                item.gameObject.SetActive(false);
            }

            if (d.Bowls != null)
            {
                foreach (var b in d.Bowls)
                    if (b) SaveTransform(b);
                // Ensure last night's chipped bowl sits on the table with chip facing outward.
                TableShotT1.PlaceDinnerBowls(table, d.Bowls, d.transform);
            }

            if (d.WindowPaper)
            {
                var rend = d.WindowPaper.GetComponent<Renderer>();
                if (rend && rend.sharedMaterial)
                {
                    var origMat = rend.sharedMaterial;
                    restore.Add(() => { if (rend) rend.sharedMaterial = origMat; });
                    paperMat = new Material(origMat);
                    transientAssets.Add(paperMat);
                    rend.sharedMaterial = paperMat;
                }
            }

            BuildDoorwayProps();
            Frame(0f);
        }

        void BuildDoorwayProps()
        {
            stage = new GameObject("留门室内舞台").transform;
            stage.SetParent(d.transform, false);

            var timber = new Color(.31f, .19f, .12f);
            var darkWood = new Color(.22f, .14f, .09f);
            var oilPaper = new Color(.91f, .84f, .67f);
            var pastry = new Color(.89f, .61f, .29f);
            var cloth = new Color(.20f, .25f, .31f);
            var rope = new Color(.72f, .63f, .45f);
            var skin = new Color(.65f, .40f, .25f);

            if (!paperMat)
            {
                windowPaper = MakePart(stage, "临时窗纸", PrimitiveType.Cube, new Color(.15f, .18f, .27f),
                    new Vector3(126.64f, 1.62f, 3.0f), new Vector3(.03f, .86f, 1.12f), out paperMat);
            }

            // Indoor doorway frame at z = 0.60, centered around x = 130.57 so the crack sits cleanly inside the hall.
            MakePart(stage, "门框左柱", PrimitiveType.Cube, darkWood, new Vector3(129.38f, 1.25f, .60f), new Vector3(.12f, 2.5f, .14f));
            MakePart(stage, "门框右柱", PrimitiveType.Cube, darkWood, new Vector3(131.76f, 1.25f, .60f), new Vector3(.12f, 2.5f, .14f));
            MakePart(stage, "门楣", PrimitiveType.Cube, darkWood, new Vector3(130.57f, 2.54f, .60f), new Vector3(2.5f, .12f, .16f));
            MakePart(stage, "门槛", PrimitiveType.Cube, timber, new Vector3(130.57f, .07f, .60f), new Vector3(2.36f, .14f, .12f));

            // Fixed right leaf: inner edge at x = 130.585 (width 1.135, center 131.1525).
            fixedDoorLeaf = MakePart(stage, "右门扇", PrimitiveType.Cube, timber,
                new Vector3(131.1525f, 1.26f, .60f), new Vector3(1.135f, 2.38f, .055f));

            // Active left leaf hinged at (129.42, 0, 0.60), width 1.135 -> when closed (0 deg), free edge is at x = 130.555,
            // leaving an exact 0.030m (one-finger-wide) gap to x = 130.585!
            activeDoorLeaf = new GameObject("左门扇铰链").transform;
            activeDoorLeaf.SetParent(stage, false);
            activeDoorLeaf.localPosition = new Vector3(129.42f, 0f, .60f);
            MakePart(activeDoorLeaf, "门板", PrimitiveType.Cube, timber,
                new Vector3(.5675f, 1.26f, 0f), new Vector3(1.135f, 2.38f, .055f));

            innerBraceHand = MakePart(stage, "扶门手", PrimitiveType.Sphere, skin,
                new Vector3(130.545f, 1.04f, .64f), new Vector3(.085f, .12f, .09f));
            innerBraceHand.gameObject.SetActive(false);

            // Side wrapping bench + two freshly baked cakes + oil-paper parcel.
            MakePart(stage, "门旁小案", PrimitiveType.Cube, darkWood, new Vector3(129.55f, .38f, 1.55f), new Vector3(.64f, .76f, .52f));
            parcel = new GameObject("新烙炊饼纸包").transform;
            parcel.SetParent(stage, false);
            MakePart(parcel, "油纸底", PrimitiveType.Cube, oilPaper, Vector3.zero, new Vector3(.22f, .035f, .18f));
            cake0 = MakePart(parcel, "新烙炊饼一", PrimitiveType.Cylinder, pastry, new Vector3(-.038f, .026f, 0f), new Vector3(.12f, .020f, .12f));
            cake1 = MakePart(parcel, "新烙炊饼二", PrimitiveType.Cylinder, pastry * .97f, new Vector3(.038f, .036f, 0f), new Vector3(.12f, .020f, .12f));
            MakePart(parcel, "油纸折面", PrimitiveType.Cube, oilPaper * .96f, new Vector3(0f, .052f, 0f), new Vector3(.20f, .016f, .16f));

            // Travel pouch & drawstring knot.
            pouch = new GameObject("行囊").transform;
            pouch.SetParent(stage, false);
            MakePart(pouch, "囊袋", PrimitiveType.Sphere, cloth, Vector3.zero, new Vector3(.24f, .28f, .18f));
            knotLoop = MakePart(pouch, "绳结", PrimitiveType.Cylinder, rope, new Vector3(0f, .14f, 0f), new Vector3(.09f, .018f, .09f));

            // Outdoor Zishi Street Wu house doorway at (98.12, 0, 72) for 25-30s.
            outdoorStage = new GameObject("留门街口舞台").transform;
            outdoorStage.SetParent(d.transform, false);
            MakePart(outdoorStage, "门阶", PrimitiveType.Cube, new Color(.45f, .46f, .48f), new Vector3(99.05f, .07f, 72f), new Vector3(.85f, .14f, 1.45f));
            MakePart(outdoorStage, "街门右扇", PrimitiveType.Cube, timber, new Vector3(98.12f, 1.25f, 71.4175f), new Vector3(.06f, 2.4f, 1.135f));
            MakePart(outdoorStage, "街门留缝扇", PrimitiveType.Cube, timber, new Vector3(98.09f, 1.25f, 72.5825f), new Vector3(.06f, 2.4f, 1.135f))
                .localRotation = Quaternion.Euler(0f, -2.2f, 0f);
            outdoorBraceHand = MakePart(outdoorStage, "门内扶手", PrimitiveType.Sphere, skin,
                new Vector3(98.07f, 1.04f, 72.015f), new Vector3(.09f, .12f, .085f));
            outdoorStage.gameObject.SetActive(false);
        }

        public void End()
        {
            if (stage) Discard(stage.gameObject);
            if (outdoorStage) Discard(outdoorStage.gameObject);
            stage = outdoorStage = null;

            for (int i = transientAssets.Count - 1; i >= 0; i--)
                Discard(transientAssets[i]);
            transientAssets.Clear();
            paperMat = null;

            heroRig?.Reset();
            brotherRig?.Reset();

            for (int i = restore.Count - 1; i >= 0; i--)
                restore[i]();
            restore.Clear();

            RenderSettings.ambientSkyColor = savedAmbientSky;
            if (hadSun && sceneSun)
            {
                sceneSun.color = savedSunColor;
                sceneSun.intensity = savedSunIntensity;
            }

            if (stride)
            {
                stride.Pose(0f, 1f, false);
                stride.enabled = wasStride;
            }
            if (basketPose) basketPose.enabled = wasBasket;
            if (bakerPose) bakerPose.enabled = wasBaker;

            if (cam)
            {
                cam.nearClipPlane = nearClip;
                cam.fieldOfView = normalFov;
                cam.backgroundColor = savedCamBg;
            }
        }

        static float S(float t, float a, float b) => SmoothStep(0f, 1f, InverseLerp(a, b, t));

        public void Frame(float sec)
        {
            float t = Clamp(sec, 0f, LeaveDoor.Duration);
            heroRig?.Reset();
            brotherRig?.Reset();

            // 0-2.4s: Window paper and indoor light shift from dark night to morning white.
            DawnProgress = S(t, 0f, 2.35f);
            var nightPaper = new Color(.15f, .18f, .28f);
            var morningPaper = new Color(.95f, .94f, .89f);
            if (paperMat) paperMat.color = Color.Lerp(nightPaper, morningPaper, DawnProgress);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(.16f, .19f, .28f), savedAmbientSky, DawnProgress);
            if (hadSun && sceneSun)
            {
                sceneSun.color = Color.Lerp(new Color(.42f, .49f, .68f), new Color(1f, .95f, .86f), DawnProgress);
                sceneSun.intensity = Lerp(.26f, Max(1.14f, savedSunIntensity), DawnProgress);
            }
            if (cam)
                cam.backgroundColor = Color.Lerp(new Color(.12f, .14f, .21f), savedCamBg, DawnProgress);

            bool outdoor = t >= LeaveDoor.CrackShotEnd;
            if (stage) stage.gameObject.SetActive(!outdoor);
            if (outdoorStage) outdoorStage.gameObject.SetActive(outdoor);

            // Door angle & exact gap width:
            // Open inward (+76 deg) until 17.2s, pulled nearly shut by Wu Song (17.2-19.1s),
            // braced by Wu Da's hand from inside at a 1-finger crack (0.030m) from 19.1s onward.
            float closePull = S(t, 17.2f, 19.15f);
            float doorAngle = Lerp(-76f, -1.6f, closePull);
            if (activeDoorLeaf) activeDoorLeaf.localRotation = Quaternion.Euler(0f, doorAngle, 0f);
            CurrentDoorGapMeters = Lerp(1.06f, OneFingerCrackMeters, closePull);

            // Inner hand holds the door plank from 19.0s all the way to 29.15s ("门内的手停到最后才松").
            InnerHandHoldWeight = S(t, 18.95f, 19.35f) - S(t, 29.15f, 29.85f);
            if (innerBraceHand) innerBraceHand.gameObject.SetActive(!outdoor && t >= 18.9f);
            if (outdoorBraceHand)
            {
                outdoorBraceHand.gameObject.SetActive(outdoor);
                outdoorBraceHand.localPosition = new Vector3(
                    98.07f - .09f * (1f - InnerHandHoldWeight), 1.04f, 72.015f);
            }

            if (!outdoor)
                FrameIndoor(t);
            else
                FrameOutdoor(t);
        }

        void FrameIndoor(float t)
        {
            // Keep last night's outward-chipped old bowl on the square table for the opening 0-2.4s shot.
            if (d.Bowls != null && d.Bowls.Length > 0 && d.Bowls[0])
            {
                d.Bowls[0].gameObject.SetActive(true);
                d.Bowls[0].SetPositionAndRotation(
                    TableShotT1.TablePoint(table, TableShotT1.ChippedBowlLocalPosition),
                    TableShotT1.TableRotation(table, TableShotT1.ChippedBowlLocalRotation));
            }

            // Wu Song inside doorway: tying sash (5-10s), tightening knot (14-15.3s), stepping over threshold (15.3-17.2s) & pulling door (17.2-19s).
            float crossThreshold = S(t, 15.3f, 17.2f);
            float stepArc = Sin(crossThreshold * PI) * .07f;
            float turnBack = S(t, 16.8f, 17.8f);
            Vector3 heroPos = new Vector3(
                Lerp(130.18f, 130.36f, crossThreshold),
                stepArc,
                Lerp(1.22f, .02f, crossThreshold));
            Quaternion heroRot = Quaternion.Slerp(
                Quaternion.Euler(0f, 180f, 0f),
                Quaternion.Euler(0f, 0f, 0f),
                turnBack);
            if (d.Hero) d.Hero.SetPositionAndRotation(heroPos, heroRot);

            // Wu Da inside doorway: wrapping 2 fresh cakes (2.4-5s), tucking parcel into pouch (5-10s),
            // hesitating on knot (10-14s), moving right behind the 1-finger door crack & staying in frame until 25s cut-out (19-25s).
            float moveToPouch = S(t, 4.8f, 6.2f);
            float moveToCrack = S(t, 17.8f, 19.0f);
            Vector3 broWrap = new Vector3(129.55f, 0f, 1.95f);
            Vector3 broPouch = new Vector3(129.68f, 0f, 1.24f);
            Vector3 broCrack = new Vector3(130.57f, 0f, .94f);
            Vector3 broPos = Vector3.Lerp(Vector3.Lerp(broWrap, broPouch, moveToPouch), broCrack, moveToCrack);
            Quaternion broRot = Quaternion.Slerp(
                Quaternion.Slerp(Quaternion.Euler(0f, 180f, 0f), Quaternion.Euler(0f, 108f, 0f), moveToPouch),
                Quaternion.Euler(0f, 180f, 0f),
                moveToCrack);
            if (brother)
            {
                brother.gameObject.SetActive(true);
                brother.SetPositionAndRotation(broPos, broRot);
            }

            // Oil-paper parcel & travel pouch choreography.
            if (pouch)
            {
                pouch.gameObject.SetActive(t >= 4.8f && t < 19.0f);
                pouch.position = heroPos + new Vector3(-.22f, .94f, -.04f);
                // Knot stays loose through 10-14s ("迟迟不收紧"), tightened by Wu Song at 14-15.3s ("自己收紧绳结").
                float tighten = S(t, 14.0f, 15.2f);
                float slackScale = Lerp(.105f, .038f, tighten);
                if (knotLoop) knotLoop.localScale = new Vector3(slackScale, .018f, slackScale);
            }
            if (parcel)
            {
                bool showParcel = t >= 2.2f && t < 9.4f;
                parcel.gameObject.SetActive(showParcel);
                if (showParcel)
                {
                    float foldWrap = S(t, 2.6f, 4.5f);
                    float tuckIn = S(t, 6.2f, 8.8f);
                    if (cake0) cake0.localPosition = new Vector3(Lerp(-.055f, -.022f, foldWrap), .024f, 0f);
                    if (cake1) cake1.localPosition = new Vector3(Lerp(.055f, .022f, foldWrap), .034f, 0f);
                    Vector3 tableTop = new Vector3(129.55f, .79f, 1.55f);
                    Vector3 bagMouth = heroPos + new Vector3(-.22f, 1.02f, -.04f);
                    parcel.position = Vector3.Lerp(tableTop, bagMouth, tuckIn) - Vector3.up * (.10f * S(t, 8.0f, 9.2f));
                }
            }

            // Bone & facial animation.
            if (heroRig != null)
            {
                float tieBelt = (t >= 5.0f && t < 9.6f) ? 1f : 0f;
                float pullKnot = S(t, 14.0f, 14.8f) - S(t, 15.1f, 15.6f);
                float pullDoor = S(t, 17.2f, 18.2f) - S(t, 18.9f, 19.4f);
                bool heroSpeak = (t >= 5.4f && t < 8.7f) || (t >= 14.4f && t < 17.8f);
                heroRig.Turn("Spine", 4f + 5f * pullKnot, 0f);
                heroRig.Turn("Head", 6f * (tieBelt + pullKnot), -10f * tieBelt);
                heroRig.Turn("LeftArm", -28f * (tieBelt + pullKnot) - 38f * pullDoor, 0f, 18f);
                heroRig.Turn("RightArm", -28f * tieBelt - 24f * pullKnot, 0f, -18f);
                heroRig.SetMouth(heroSpeak ? Abs(Sin(t * 12f)) : 0f);
            }

            if (brotherRig != null)
            {
                float wrapHands = (t >= 2.4f && t < 5.0f) ? 1f : 0f;
                float knotHesitate = (t >= 10.0f && t < 14.0f) ? 1f : 0f;
                float braceDoor = S(t, 18.9f, 19.4f);
                bool broSpeak = (t >= 10.5f && t < 12.8f) || (t >= 19.5f && t < 24.6f);
                brotherRig.Turn("Spine", 6f * (wrapHands + knotHesitate), 0f);
                brotherRig.Turn("Head", 8f * knotHesitate - 3f * braceDoor, 0f);
                brotherRig.Turn("RightArm", -34f * (wrapHands + knotHesitate) - 46f * braceDoor, 0f, -16f);
                brotherRig.Turn("LeftArm", -32f * (wrapHands + knotHesitate), 0f, 16f);
                brotherRig.SetMouth(broSpeak ? (.3f + .7f * Abs(Sin(t * 12.5f))) : 0f);
            }

            if (!cam) return;
            if (t < 2.4f)
            {
                // 0-2.4s: Opening shot on last night's outward-chipped old bowl on the square table as window paper turns morning white.
                Vector3 bowlPos = TableShotT1.TablePoint(table, TableShotT1.ChippedBowlLocalPosition);
                Vector3 eye = TableShotT1.TablePoint(table, new Vector3(.28f, 1.06f, -.74f));
                cam.transform.position = eye;
                cam.transform.LookAt(bowlPos + new Vector3(-.12f, .10f, .02f));
                cam.fieldOfView = 30f;
            }
            else if (t < 5f)
            {
                // 2.4-5s: Cut to early morning inside doorway; Wu Da wrapping two fresh cakes while bailiff calls outside.
                cam.transform.position = new Vector3(130.42f, 1.28f, .88f);
                cam.transform.LookAt(new Vector3(129.58f, .96f, 1.66f));
                cam.fieldOfView = 34f;
            }
            else if (t < 10f)
            {
                // 5-10s: Wu Song tying belt at doorway while Wu Da tucks paper parcel into travel pouch.
                cam.transform.position = new Vector3(130.58f, 1.32f, 2.28f);
                cam.transform.LookAt(new Vector3(129.92f, 1.08f, 1.20f));
                cam.fieldOfView = 33f;
            }
            else if (t < 14f)
            {
                // 10-14s: Close-up on Wu Da's hands hesitating over the loose pouch knot.
                Vector3 knotPos = pouch ? pouch.position + Vector3.up * .12f : new Vector3(129.96f, 1.06f, 1.18f);
                cam.transform.position = knotPos + new Vector3(-.16f, .18f, .58f);
                cam.transform.LookAt(knotPos);
                cam.fieldOfView = 25f;
            }
            else if (t < LeaveDoor.CrackShotStart)
            {
                // 14-19s: Wu Song tightens knot himself, crosses threshold, turns back and gently pulls door leaf.
                float trackOut = S(t, 15.2f, 18.4f);
                cam.transform.position = Vector3.Lerp(
                    new Vector3(130.72f, 1.38f, 2.15f),
                    new Vector3(130.68f, 1.36f, -.92f),
                    trackOut);
                cam.transform.LookAt(Vector3.Lerp(
                    new Vector3(130.12f, 1.10f, 1.05f),
                    new Vector3(130.48f, 1.18f, .58f),
                    trackOut));
                cam.fieldOfView = 34f;
            }
            else
            {
                // 19-25s: Door arrested at 1-finger crack; tight close-up through the crack onto Wu Da's eyes,
                // keeping Wu Da squarely in frame all the way until 25.0s cut-out.
                Vector3 eyeTarget = WuDaEyeWorldPosition;
                float subtlePush = S(t, 19.2f, 24.6f) * .06f;
                cam.transform.position = new Vector3(eyeTarget.x, eyeTarget.y, .12f + subtlePush);
                cam.transform.LookAt(eyeTarget);
                cam.fieldOfView = 22f;
            }
        }

        void FrameOutdoor(float t)
        {
            // 25-30s: Outside Wu house on Zishi Street (z = 72).
            // Wu Song nods, steps down one threshold step onto the street, and faces -Z toward County Yamen;
            // Wu Da remains inside the ajar door with his hand holding the plank until the very end (~29.2s).
            if (brother)
            {
                brother.gameObject.SetActive(true);
                brother.SetPositionAndRotation(new Vector3(97.76f, 0f, 72.02f), Quaternion.Euler(0f, 90f, 0f));
            }

            // Restore visible gear as Wu Song steps out for duty.
            if (d.Staff) d.Staff.gameObject.SetActive(d.HasEquippedStaff);
            if (d.ActiveBladeModel) d.ActiveBladeModel.gameObject.SetActive(d.HasEquippedBlade);
            if (d.ActiveCuffModel) d.ActiveCuffModel.gameObject.SetActive(d.HasEquippedBracers);

            float nod = S(t, 25.2f, 25.7f) - S(t, 25.7f, 26.3f);
            float stepDown = S(t, 26.1f, 28.0f);
            float turnYamen = S(t, 26.6f, 28.6f);

            Vector3 doorstep = new Vector3(99.18f, .14f, 72f);
            Vector3 streetPos = new Vector3(100f, 0f, 72f);
            if (d.Hero)
            {
                d.Hero.position = Vector3.Lerp(doorstep, streetPos, stepDown);
                d.Hero.rotation = Quaternion.Slerp(
                    Quaternion.Euler(0f, -90f, 0f),
                    Quaternion.Euler(0f, 180f, 0f),
                    turnYamen);
            }
            if (heroRig != null)
                heroRig.Turn("Head", 11f * nod, 0f);

            if (!cam) return;
            float settleFollow = S(t, 26.8f, 29.8f);
            Vector3 startEye = new Vector3(99.85f, 1.52f, 70.35f);
            Vector3 startLook = new Vector3(98.75f, 1.22f, 72.0f);

            Vector3 forward = -Vector3.forward;
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            Vector3 followEye = streetPos - forward * 3.58f + right * .68f + Vector3.up * 1.82f;
            followEye.x = Clamp(followEye.x, 98.65f, 101.35f);
            Vector3 followLookDir = forward - Vector3.up * .168f - right * .025f;

            cam.transform.position = Vector3.Lerp(startEye, followEye, settleFollow);
            Quaternion q0 = Quaternion.LookRotation(startLook - startEye, Vector3.up);
            Quaternion q1 = Quaternion.LookRotation(followLookDir, Vector3.up);
            cam.transform.rotation = Quaternion.Slerp(q0, q1, settleFollow);
            cam.fieldOfView = Lerp(34f, normalFov, settleFollow);
        }
    }
}
#endif

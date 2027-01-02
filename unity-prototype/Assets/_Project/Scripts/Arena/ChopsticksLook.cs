#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using UnityEngine;
using Xingzhe.Progression;
using static UnityEngine.Mathf;

namespace Xingzhe.Arena
{
    // Ten-shot 50s real-time performance for 《添双筷子》 ending on fixed table shot T1.
    sealed class ChopsticksLook
    {
        readonly JingyanggangDriver d;
        Camera cam;
        Transform table, brother, sister, stage;
        WuSongStride stride;
        BasketPose basketPose;
        BakerPose bakerPose;
        HumanoidRig heroRig, brotherRig;
        CitizenRig sisterRig;
        bool delivered, wasStride, wasBasket, wasBaker;
        float normalFov, nearClip;
        Vector3 camStart;
        Quaternion camFacing;

        Transform clothWrap, stickLong, stickShort, riceGrain, soupPot, ladle;
        Transform cakeLeft, cakeRight, cakeSecond;
        Transform[] reachPairs;
        Transform dishFood;

        readonly List<System.Action> restore = new List<System.Action>();
        readonly List<Object> transientAssets = new List<Object>();

        public ChopsticksLook(JingyanggangDriver driver)
        {
            d = driver;
        }

        static void Discard(Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        Transform MakePart(Transform parent, string name, PrimitiveType shape, Color tint, Vector3 localPos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = name;
            Discard(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            if (renderer && renderer.sharedMaterial)
            {
                var mat = new Material(renderer.sharedMaterial) { color = tint, name = name + "_Mat" };
                transientAssets.Add(mat);
                renderer.sharedMaterial = mat;
            }
            return go.transform;
        }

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

        public void Begin(Camera lens, bool hasDelivered)
        {
            cam = lens;
            delivered = hasDelivered;
            table = d.ResolveTable();
            brother = d.ResolveHomeBrother();
            sister = d.ResolveSisterInLaw();

            if (cam)
            {
                normalFov = cam.fieldOfView;
                nearClip = cam.nearClipPlane;
                camStart = cam.transform.position;
                camFacing = cam.transform.rotation;
                cam.nearClipPlane = .04f;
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
                heroRig = new HumanoidRig(d.Hero);
            }

            if (brother)
            {
                SaveTransform(brother);
                brother.gameObject.SetActive(true);
                bakerPose = brother.GetComponent<BakerPose>();
                wasBaker = bakerPose && bakerPose.enabled;
                if (bakerPose) bakerPose.enabled = false;
                brotherRig = new HumanoidRig(brother);
            }

            if (sister)
            {
                SaveTransform(sister);
                sister.gameObject.SetActive(true);
                sisterRig = new CitizenRig(sister);
            }

            foreach (var item in new[]
            {
                d.Staff, d.ActiveCuffModel, d.ActiveBladeModel,
                d.Hero ? d.Hero.Find("LeftContact") : null,
                d.Hero ? d.Hero.Find("RightContact") : null,
                d.NewChopsticks
            })
            {
                if (!item) continue;
                bool visible = item.gameObject.activeSelf;
                restore.Add(() => { if (item) item.gameObject.SetActive(visible); });
                item.gameObject.SetActive(false);
            }

            if (d.Bowls != null)
                foreach (var bowl in d.Bowls)
                    if (bowl) SaveTransform(bowl);

            BuildStageProps();
            Frame(0f);
        }

        void BuildStageProps()
        {
            stage = new GameObject("添双筷子舞台").transform;
            if (table && table.localScale == Vector3.one)
                stage.SetParent(table, false);
            else
            {
                stage.SetPositionAndRotation(
                    TableShotT1.TablePoint(table, Vector3.zero),
                    TableShotT1.TableRotation(table, Quaternion.identity));
            }

            var ceramic = new Color(.84f, .81f, .73f);
            var greens = new Color(.35f, .52f, .24f);
            var cloth = new Color(.19f, .26f, .34f);
            var bamboo = new Color(.93f, .76f, .44f);
            var darkWood = new Color(.18f, .14f, .11f);
            var pastry = new Color(.89f, .61f, .29f);

            MakePart(stage, "盘底", PrimitiveType.Cylinder, ceramic, TableShotT1.DishLocalPosition, new Vector3(.30f, .014f, .30f));
            dishFood = MakePart(stage, "盘中菜", PrimitiveType.Sphere, greens, TableShotT1.DishLocalPosition + Vector3.up * .022f, new Vector3(.085f, .038f, .065f));

            clothWrap = new GameObject("筷布包").transform;
            clothWrap.SetParent(stage, false);
            MakePart(clothWrap, "布底", PrimitiveType.Cube, cloth, Vector3.zero, new Vector3(.065f, .012f, .24f));
            MakePart(clothWrap, "掀角", PrimitiveType.Cube, cloth * 1.12f, new Vector3(.024f, .009f, .06f), new Vector3(.032f, .008f, .09f))
                .localRotation = Quaternion.Euler(14f, 22f, -28f);

            // Newly whittled chopsticks: stickLong starts slightly longer at the tail until tapped flush at 26.4-27.1s.
            stickLong = MakePart(clothWrap, "新筷长尾", PrimitiveType.Cylinder, bamboo, new Vector3(-.011f, .012f, .010f), new Vector3(.012f, .135f, .012f));
            stickLong.localRotation = Quaternion.Euler(90f, 0f, 0f);
            stickShort = MakePart(clothWrap, "新筷短尾", PrimitiveType.Cylinder, bamboo, new Vector3(.011f, .012f, -.009f), new Vector3(.012f, .126f, .012f));
            stickShort.localRotation = Quaternion.Euler(90f, 0f, 0f);
            clothWrap.gameObject.SetActive(false);

            riceGrain = MakePart(stage, "饭粒", PrimitiveType.Sphere, Color.white, new Vector3(-.34f, .814f, -.14f), new Vector3(.016f, .011f, .022f));
            riceGrain.gameObject.SetActive(false);

            soupPot = MakePart(stage, "汤钵", PrimitiveType.Cylinder, ceramic * .9f, new Vector3(.20f, .845f, .30f), new Vector3(.24f, .055f, .24f));
            ladle = new GameObject("汤勺").transform;
            ladle.SetParent(stage, false);
            MakePart(ladle, "勺柄", PrimitiveType.Cube, darkWood, new Vector3(0f, .03f, -.08f), new Vector3(.016f, .012f, .18f))
                .localRotation = Quaternion.Euler(-24f, 0f, 0f);
            MakePart(ladle, "勺斗", PrimitiveType.Sphere, darkWood, Vector3.zero, new Vector3(.058f, .028f, .068f));
            soupPot.gameObject.SetActive(false);
            ladle.gameObject.SetActive(false);

            if (delivered)
            {
                // Delivered branch: single remaining cake broken into two halves.
                cakeLeft = MakePart(stage, "半只炊饼左", PrimitiveType.Cylinder, pastry, Vector3.zero, new Vector3(.095f, .024f, .17f));
                cakeRight = MakePart(stage, "半只炊饼右", PrimitiveType.Cylinder, pastry * .96f, Vector3.zero, new Vector3(.095f, .024f, .17f));
            }
            else
            {
                // Undelivered branch: two whole cakes on table; heavier one handed across.
                cakeLeft = MakePart(stage, "桌上炊饼轻", PrimitiveType.Cylinder, pastry * .95f, Vector3.zero, new Vector3(.17f, .023f, .17f));
                cakeSecond = MakePart(stage, "桌上炊饼沉", PrimitiveType.Cylinder, pastry, Vector3.zero, new Vector3(.185f, .028f, .185f));
            }

            reachPairs = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                var pair = new GameObject("伸筷" + i).transform;
                pair.SetParent(stage, false);
                var c = i == 1 ? bamboo : darkWood;
                for (int j = 0; j < 2; j++)
                {
                    var s = MakePart(pair, "箸", PrimitiveType.Cylinder, c, new Vector3((j - .5f) * .022f, 0f, 0f), new Vector3(.011f, .135f, .011f));
                    s.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }
                pair.gameObject.SetActive(false);
                reachPairs[i] = pair;
            }
        }

        public void End()
        {
            heroRig?.Reset();
            brotherRig?.Reset();
            sisterRig?.Reset();

            for (int i = restore.Count - 1; i >= 0; i--)
                restore[i]();
            restore.Clear();

            if (stage) Discard(stage.gameObject);
            stage = null;
            for (int i = transientAssets.Count - 1; i >= 0; i--)
                Discard(transientAssets[i]);
            transientAssets.Clear();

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
            }
        }

        static float S(float t, float a, float b) => SmoothStep(0f, 1f, InverseLerp(a, b, t));

        Vector3 W(Vector3 localOnTable) => TableShotT1.TablePoint(table, localOnTable);
        Quaternion WR(Quaternion localOnTable) => TableShotT1.TableRotation(table, localOnTable);

        void PlaceShot(Vector3 localEye, Vector3 localTarget, float fov, float blendIn = 1f)
        {
            if (!cam) return;
            var eye = W(localEye);
            var target = W(localTarget);
            var rot = Quaternion.LookRotation(target - eye, Vector3.up);
            cam.transform.position = Vector3.Lerp(camStart, eye, blendIn);
            cam.transform.rotation = Quaternion.Slerp(camFacing, rot, blendIn);
            cam.fieldOfView = Lerp(normalFov, fov, blendIn);
        }

        public void Frame(float sec)
        {
            float t = Clamp(sec, 0f, Chopsticks.Duration);
            TableShotT1.PlaceSeats(table, brother, d.Hero, sister);
            heroRig?.Reset();
            brotherRig?.Reset();
            sisterRig?.Reset();

            // Place the three bowls continuously through 0-50s.
            if (d.Bowls != null && d.Bowls.Length >= 3)
            {
                var b0 = d.Bowls[0]; // Wu Da's chipped old bowl
                var b1 = d.Bowls[1]; // Pan Jinlian's old bowl
                var b2 = d.Bowls[2]; // Wu Song's new bowl
                var bowlParent = table && table.localScale == Vector3.one ? table : d.transform;
                foreach (var b in d.Bowls) if (b) { b.gameObject.SetActive(true); b.SetParent(bowlParent, true); }

                if (b1) b1.SetPositionAndRotation(W(TableShotT1.FarBowlLocalPosition), WR(Quaternion.identity));

                // 0-5s: Wu Song sets new bowl down, Wu Da slides it toward Wu Song;
                // 5-10s: Wu Song pushes new bowl back toward Wu Da, Wu Da holds rim with two fingers;
                // 10-14s: New bowl settles cleanly at Wu Song's place.
                float drop = S(t, 0f, 1.5f);
                float slideToBrother = S(t, 2.0f, 4.5f);
                float pushBack = S(t, 5.1f, 6.8f) - S(t, 10.2f, 11.8f);
                Vector3 newBowlLocal = new Vector3(
                    Lerp(.22f, .46f, slideToBrother) - .34f * pushBack,
                    Lerp(.96f, .81f, drop),
                    -.04f);
                if (b2) b2.SetPositionAndRotation(W(newBowlLocal), WR(Quaternion.identity));

                // 10-15s: Wu Da rotates his chipped bowl 180 deg so chip faces outward, lifts to drink, sets down.
                float turnOutward = S(t, 10.0f, 11.3f);
                float sipLift = S(t, 11.3f, 12.2f) - S(t, 13.4f, 14.5f);
                Vector3 oldBowlLocal = TableShotT1.ChippedBowlLocalPosition +
                                       new Vector3(-.16f * sipLift, .34f * sipLift, 0f);
                Quaternion oldBowlRot = Quaternion.Euler(0f, 180f * turnOutward, -22f * sipLift);
                if (b0) b0.SetPositionAndRotation(W(oldBowlLocal), WR(oldBowlRot));
            }

            // 20-30s: Newly whittled chopsticks pulled from Wu Da's sleeve (uneven tails -> tapped flush by Wu Song).
            bool showBundle = t >= 19.6f && t < 46f;
            if (clothWrap)
            {
                clothWrap.gameObject.SetActive(showBundle);
                if (showBundle)
                {
                    float pullOut = S(t, 20.0f, 22.4f);
                    float passToWuSong = S(t, 24.4f, 25.8f);
                    float tapDown = S(t, 26.2f, 26.75f) - S(t, 26.75f, 27.2f);
                    float alignTails = S(t, 26.55f, 27.05f);
                    float layFlat = S(t, 28.4f, 29.8f);

                    Vector3 sleevePos = new Vector3(-.64f, .96f, -.08f);
                    Vector3 revealPos = new Vector3(-.28f, .83f, -.06f);
                    Vector3 tapPos = new Vector3(.42f, .88f - .06f * tapDown - .06f * layFlat, -.08f);
                    Vector3 restPos = new Vector3(.46f, .82f, .18f);

                    Vector3 bundlePos = Vector3.Lerp(sleevePos, revealPos, pullOut);
                    bundlePos = Vector3.Lerp(bundlePos, tapPos, passToWuSong);
                    bundlePos = Vector3.Lerp(bundlePos, restPos, layFlat);
                    clothWrap.localPosition = bundlePos;

                    float upright = passToWuSong * (1f - layFlat);
                    clothWrap.localRotation = Quaternion.Euler(-78f * upright, Lerp(75f, -90f, passToWuSong), 0f);

                    // Uneven tails (0.019m difference) become flush when tapped on the tabletop.
                    stickLong.localPosition = new Vector3(-.011f, .012f, Lerp(.010f, -.009f, alignTails));
                    stickLong.localScale = new Vector3(.012f, Lerp(.135f, .126f, alignTails), .012f);
                }
            }

            // 30-34s: Stray rice grain picked up by Wu Da.
            if (riceGrain)
            {
                bool showGrain = t >= 29.8f && t < 32.5f;
                riceGrain.gameObject.SetActive(showGrain);
                if (showGrain)
                {
                    float pick = S(t, 30.8f, 32.2f);
                    riceGrain.localPosition = Vector3.Lerp(
                        new Vector3(-.34f, .814f, -.14f),
                        new Vector3(-.76f, 1.14f, -.04f),
                        pick);
                }
            }

            // 34-40s: Pan Jinlian ladling soup, Wu Da reaching for the ladle.
            bool showSoup = t >= 33.8f && t < 46f;
            if (soupPot) soupPot.gameObject.SetActive(showSoup);
            if (ladle)
            {
                ladle.gameObject.SetActive(t >= 34.0f && t < 40.4f);
                if (ladle.gameObject.activeSelf)
                {
                    float scoop = Sin(Clamp01((t - 34.2f) / 3.2f) * PI);
                    float handOff = S(t, 37.4f, 39.4f);
                    ladle.localPosition = Vector3.Lerp(
                        new Vector3(.20f, .87f + .06f * scoop, .32f - .05f * scoop),
                        new Vector3(-.12f, .92f, .14f),
                        handOff);
                    ladle.localRotation = Quaternion.Euler(14f * scoop, -35f * handOff, 0f);
                }
            }

            // 40-46s: Pancake branch (1 cake split in half vs 2 cakes weighed & heavier handed across).
            bool showCakes = t >= 39.8f;
            if (delivered)
            {
                if (cakeLeft && cakeRight)
                {
                    cakeLeft.gameObject.SetActive(showCakes);
                    cakeRight.gameObject.SetActive(showCakes);
                    float lift = S(t, 40.2f, 41.2f) - S(t, 43.2f, 44.6f);
                    float split = S(t, 41.3f, 42.6f);
                    float giveHalf = S(t, 42.7f, 44.9f);
                    Vector3 baseCake = new Vector3(-.24f, .825f + .11f * lift, .10f);
                    cakeLeft.localPosition = baseCake + Vector3.left * (.055f * split) - Vector3.up * (.11f * lift * giveHalf);
                    cakeLeft.localRotation = Quaternion.Euler(0f, 0f, 8f * split * (1f - giveHalf));
                    cakeRight.localPosition = Vector3.Lerp(
                        baseCake + Vector3.right * (.055f * split),
                        TableShotT1.NewBowlLocalPosition + new Vector3(0f, .032f, 0f),
                        giveHalf);
                }
            }
            else
            {
                if (cakeLeft && cakeSecond)
                {
                    cakeLeft.gameObject.SetActive(showCakes);
                    cakeSecond.gameObject.SetActive(showCakes);
                    float weigh = (t >= 40.2f && t < 42.0f) ? Sin((t - 40.2f) * 6.5f) * .035f : 0f;
                    float lift = S(t, 40.2f, 41.0f) - S(t, 42.0f, 43.2f);
                    float handHeavy = S(t, 41.9f, 44.5f);
                    cakeLeft.localPosition = new Vector3(-.26f, .823f + .08f * lift + Max(0f, weigh), .15f);
                    cakeSecond.localPosition = Vector3.Lerp(
                        new Vector3(-.20f, .826f + .08f * lift + Max(0f, -weigh), -.06f),
                        TableShotT1.NewBowlLocalPosition + new Vector3(0f, .034f, 0f),
                        handHeavy);
                }
            }

            // 46-50s: T1 three pairs of chopsticks reaching simultaneously toward the dish and pausing.
            bool inT1 = t >= Chopsticks.T1StartTime;
            if (reachPairs != null)
            {
                float reach = S(t, 46.2f, 47.65f) - .14f * S(t, 47.8f, 48.5f);
                Vector3 dish = TableShotT1.DishLocalPosition + Vector3.up * .055f;
                Vector3[] starts =
                {
                    new Vector3(-.56f, .96f, -.04f),
                    new Vector3(.58f, .98f, -.04f),
                    new Vector3(.02f, .97f, .58f)
                };
                for (int i = 0; i < reachPairs.Length; i++)
                {
                    var p = reachPairs[i];
                    if (!p) continue;
                    p.gameObject.SetActive(inT1);
                    if (!inT1) continue;
                    Vector3 tipGoal = Vector3.Lerp(starts[i], dish + (starts[i] - dish).normalized * .075f, reach);
                    p.localPosition = tipGoal;
                    p.localRotation = Quaternion.LookRotation((dish - starts[i]).normalized, Vector3.up);
                }
            }

            AnimateActors(t);
            DriveCamera(t);
        }

        void AnimateActors(float t)
        {
            float breath = Sin(t * 2.1f);

            // Wu Song (screen right): sets bowl (0-5), pushes back (5-10), taps chopsticks & smiles (25-30), reaches & laughs first (46-50).
            if (heroRig != null)
            {
                float setBowl = S(t, 0f, 1.6f) - S(t, 1.8f, 3.0f);
                float pushBack = S(t, 5.0f, 6.6f) - S(t, 8.8f, 10.2f);
                float tapChopsticks = (S(t, 25.2f, 26.5f) - S(t, 28.8f, 30.0f));
                float smileLookUp = S(t, 27.0f, 28.2f) - S(t, 29.5f, 31.0f);
                float t1Reach = S(t, 46.2f, 47.65f) - .15f * S(t, 47.8f, 48.6f);
                float t1Laugh = S(t, 48.45f, 49.3f);

                heroRig.Turn("Spine", 8f + 9f * (setBowl + pushBack) + 7f * t1Reach - 4f * t1Laugh + breath * .6f, 0f);
                heroRig.Turn("Head", 12f - 11f * smileLookUp - 7f * t1Laugh + 2.5f * Sin(t * 9f) * t1Laugh, -6f * pushBack);
                heroRig.Turn("RightArm", -34f - 28f * (setBowl + pushBack + tapChopsticks + t1Reach), 0f, -18f);
                heroRig.Turn("RightForeArm", 24f + 22f * tapChopsticks, 0f, 8f);
                heroRig.Turn("LeftArm", -20f - 14f * tapChopsticks, 0f, 18f);
            }

            // Wu Da (screen left): slides bowl (2-5), braces rim (5-10), turns & sips old bowl (10-15),
            // pulls chopsticks from sleeve (20-25), picks rice grain (30-34), reaches for ladle (37-40),
            // splits or weighs cakes (40-46) with early voice stop + chewing on undelivered branch, reaches in T1 (46-50).
            if (brotherRig != null)
            {
                float slideBowl = S(t, 2.0f, 4.4f) - S(t, 8.8f, 10.0f);
                float drinkSip = S(t, 11.2f, 12.3f) - S(t, 13.4f, 14.5f);
                float pullSleeve = S(t, 19.8f, 22.5f) - S(t, 24.6f, 26.0f);
                float pickRice = S(t, 30.2f, 31.8f) - S(t, 32.4f, 33.8f);
                float takeLadle = S(t, 37.2f, 39.0f) - S(t, 39.5f, 40.4f);
                float handleCake = S(t, 40.2f, 41.5f) - S(t, 44.6f, 45.8f);
                float t1Reach = S(t, 46.2f, 47.65f) - .15f * S(t, 47.8f, 48.6f);

                bool speaking = (t >= 11.0f && t < 13.2f) ||
                                (t >= 30.6f && t < 32.4f) ||
                                (t >= 40.8f && t < (delivered ? Chopsticks.DeliveredVoiceEnd : Chopsticks.UndeliveredVoiceEnd));
                bool chewing = !delivered && t >= Chopsticks.UndeliveredVoiceEnd && t < Chopsticks.T1StartTime;

                float jaw = speaking ? (.35f + .65f * Abs(Sin(t * 13.5f)))
                          : chewing ? (.12f + .26f * Abs(Sin(t * 5.4f)))
                          : 0f;

                brotherRig.Turn("Spine", 6f + 12f * pickRice + 8f * (slideBowl + handleCake + t1Reach) + breath * .7f, 0f);
                brotherRig.Turn("Head", 8f - 18f * drinkSip + 16f * pickRice + (chewing ? 2.2f * Sin(t * 5.4f) : 0f),
                    10f * takeLadle - 8f * pullSleeve);
                brotherRig.Turn("RightArm", -32f - 28f * (slideBowl + drinkSip + pickRice + takeLadle + handleCake + t1Reach), 0f, -20f);
                brotherRig.Turn("RightForeArm", 22f + 34f * (drinkSip + pickRice), 0f, 10f);
                brotherRig.Turn("LeftArm", -26f - 26f * (pullSleeve + handleCake), 0f, 20f);
                brotherRig.SetMouth(jaw);
            }

            // Pan Jinlian (far end): nods toward Wu Da's sleeve (15-20), ladles soup (34-40), reaches chopsticks in T1 (46-50).
            if (sisterRig != null)
            {
                float cueSleeve = S(t, 15.2f, 16.6f) - S(t, 18.8f, 20.0f);
                float ladleMove = (t >= 34.0f && t < 39.8f) ? Sin((t - 34f) * 2.4f) : 0f;
                float t1Reach = S(t, 46.2f, 47.65f) - .15f * S(t, 47.8f, 48.6f);
                bool speaking = (t >= 15.6f && t < 18.7f) || (t >= 34.5f && t < 39.4f);
                sisterRig.Pose(
                    chinNod: 10f * cueSleeve,
                    chinYaw: 18f * cueSleeve,
                    rightReach: .35f * Abs(ladleMove) + .45f * t1Reach,
                    mouthOpen: speaking ? Abs(Sin(t * 12.5f)) : 0f);
            }
        }

        void DriveCamera(float t)
        {
            if (!cam) return;
            if (t < 5f)
            {
                // 0-5s: Tabletop-level shot; two old bowls on table, Wu Song sets new bowl, Wu Da slides it across.
                PlaceShot(new Vector3(.06f, .93f, -1.24f), new Vector3(.12f, .83f, -.03f), 32f, S(t, 0f, .7f));
            }
            else if (t < 10f)
            {
                // 5-10s: Close two-hand shot as Wu Song pushes new bowl back and Wu Da holds rim with two fingers.
                PlaceShot(new Vector3(.26f, 1.06f, -.98f), new Vector3(.08f, .84f, -.04f), 28f);
            }
            else if (t < 15f)
            {
                // 10-15s: Wu Da spins chipped old bowl outward and lifts it to drink.
                PlaceShot(new Vector3(-.18f, 1.18f, -1.16f), new Vector3(-.56f, 1.04f, -.04f), 30f);
            }
            else if (t < 20f)
            {
                // 15-20s: Pan Jinlian nods toward Wu Da's sleeve.
                PlaceShot(new Vector3(.34f, 1.34f, -1.35f), new Vector3(-.12f, 1.18f, .52f), 33f);
            }
            else if (t < 25f)
            {
                // 20-25s: Close-up on Wu Da's cuff and the cloth wrap revealing uneven chopstick tails.
                float zoom = S(t, 21f, 24.5f);
                PlaceShot(
                    Vector3.Lerp(new Vector3(-.32f, 1.16f, -.96f), new Vector3(-.22f, 1.02f, -.72f), zoom),
                    Vector3.Lerp(new Vector3(-.52f, .92f, -.06f), new Vector3(-.28f, .84f, -.06f), zoom),
                    26f);
            }
            else if (t < 30f)
            {
                // 25-30s: Tilt up from chopstick tails tapped flush on tabletop to Wu Song's smiling face.
                float tiltUp = S(t, 26.8f, 28.6f);
                PlaceShot(
                    Vector3.Lerp(new Vector3(.12f, 1.04f, -.92f), new Vector3(.18f, 1.34f, -1.12f), tiltUp),
                    Vector3.Lerp(new Vector3(.42f, .86f, -.08f), new Vector3(.82f, 1.36f, -.04f), tiltUp),
                    28f);
            }
            else if (t < 34f)
            {
                // 30-34s: Wu Da lowers head to pick up a grain of rice.
                PlaceShot(new Vector3(-.16f, 1.18f, -1.05f), new Vector3(-.58f, 1.02f, -.08f), 29f);
            }
            else if (t < 40f)
            {
                // 34-40s: Pan Jinlian ladling soup while Wu Da reaches for the ladle to change the subject.
                PlaceShot(new Vector3(.42f, 1.32f, -1.28f), new Vector3(-.04f, 1.04f, .34f), 33f);
            }
            else if (t < Chopsticks.T1StartTime)
            {
                // 40-46s: Pancake branch close shot (splitting 1 cake vs weighing 2 cakes & handing heavier one).
                PlaceShot(new Vector3(.14f, 1.18f, -1.15f), new Vector3(-.04f, .88f, .02f), 30f);
            }
            else
            {
                // 46-50s: Fixed reusable camera T1 parented/referenced to the square table.
                TableShotT1.ApplyCamera(cam, table);
            }
        }

        internal sealed class HumanoidRig
        {
            readonly Transform root;
            readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
            readonly Dictionary<string, Quaternion> rest = new Dictionary<string, Quaternion>();
            Vector3 hipsRest;
            SkinnedMeshRenderer face;
            Transform mouthPart;
            Vector3 mouthScale;

            public HumanoidRig(Transform actorRoot)
            {
                root = actorRoot;
                foreach (var tr in actorRoot.GetComponentsInChildren<Transform>(true))
                {
                    string key = tr.name.Substring(tr.name.LastIndexOf(':') + 1);
                    if (!bones.ContainsKey(key))
                    {
                        bones[key] = tr;
                        rest[key] = tr.localRotation;
                        if (key == "Hips") hipsRest = tr.localPosition;
                    }
                    if (tr.name == "嘴")
                    {
                        mouthPart = tr;
                        mouthScale = tr.localScale;
                    }
                }
                foreach (var smr in actorRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (smr.sharedMesh && smr.sharedMesh.blendShapeCount > 0) { face = smr; break; }
            }

            public Vector3 EyePosition
            {
                get
                {
                    if (bones.TryGetValue("Head", out var head) && head)
                        return head.position + root.up * .08f + root.forward * .08f;
                    return root.position + Vector3.up * 1.24f;
                }
            }

            public void Turn(string key, float pitch, float yaw, float roll = 0f)
            {
                if (!bones.TryGetValue(key, out var bone) || !bone) return;
                bone.localRotation = rest[key];
                var q = root.rotation;
                bone.rotation = q * Quaternion.Euler(pitch, yaw, roll) * Quaternion.Inverse(q) * bone.rotation;
            }

            public void SetMouth(float amount01)
            {
                float clamped = Clamp01(amount01);
                if (face) face.SetBlendShapeWeight(0, clamped * 100f);
                if (mouthPart)
                    mouthPart.localScale = new Vector3(mouthScale.x, .012f + .028f * clamped, mouthScale.z);
            }

            public void Reset()
            {
                foreach (var pair in bones)
                    if (pair.Value && (pair.Value != root))
                        pair.Value.localRotation = rest[pair.Key];
                if (bones.TryGetValue("Hips", out var hips) && hips)
                    hips.localPosition = hipsRest;
                SetMouth(0f);
            }
        }

        internal sealed class CitizenRig
        {
            readonly Transform body, mouth, rightHand, rightSleeve;
            readonly Quaternion bodyRest;
            readonly Vector3 mouthScale, handRest, sleeveRest;

            public CitizenRig(Transform root)
            {
                body = root.Find("布衫") ?? root;
                bodyRest = body.localRotation;
                mouth = body.Find("嘴");
                if (mouth) mouthScale = mouth.localScale;
                foreach (Transform child in body)
                {
                    if (child.localPosition.x > 0f && child.name == "手") { rightHand = child; handRest = child.localPosition; }
                    if (child.localPosition.x > 0f && child.name == "袖") { rightSleeve = child; sleeveRest = child.localPosition; }
                }
            }

            public void Pose(float chinNod, float chinYaw, float rightReach, float mouthOpen)
            {
                if (body) body.localRotation = bodyRest * Quaternion.Euler(chinNod, chinYaw, 0f);
                if (mouth)
                    mouth.localScale = new Vector3(mouthScale.x, .014f + .026f * Clamp01(mouthOpen), mouthScale.z);
                if (rightHand)
                    rightHand.localPosition = handRest + new Vector3(-.04f * rightReach, .12f * rightReach, .22f * rightReach);
                if (rightSleeve)
                    rightSleeve.localPosition = sleeveRest + new Vector3(-.02f * rightReach, .07f * rightReach, .12f * rightReach);
            }

            public void Reset()
            {
                if (body) body.localRotation = bodyRest;
                if (mouth) mouth.localScale = mouthScale;
                if (rightHand) rightHand.localPosition = handRest;
                if (rightSleeve) rightSleeve.localPosition = sleeveRest;
            }
        }
    }
}
#endif

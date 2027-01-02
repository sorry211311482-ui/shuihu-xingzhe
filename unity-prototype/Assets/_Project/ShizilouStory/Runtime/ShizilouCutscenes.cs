using System;
using UnityEngine;

namespace Xingzhe.ShizilouStory
{
    /// <summary>
    /// Three 24fps whole-second-cut real-time cutscene scheduler for Chapter 2 《狮子楼 · 血债还》:
    /// 1) 《临街那桌》 (30s, cutscene.window_table)
    /// 2) 《破窗》 (15s, cutscene.break_window, zero black screen)
    /// 3) 《血债还》 (35s, cutscene.blood_debt_paid)
    /// Guarantees 100% atomic end-state convergence between full playback and Enter/Start skip at any second,
    /// plus initial-hold guard and post-skip dual-key release debounce.
    /// </summary>
    public sealed class ShizilouCutscenePlayer
    {
        readonly ShizilouSession session;
        readonly ShizilouWorld world;

        ShizilouCutsceneSpec activeSpec;
        SrtTimeline activeTimeline;
        string activeEventId;
        float elapsedSeconds;
        bool awaitInitialSkipRelease;

        public bool IsPlaying => activeSpec != null;
        public string ActiveCutsceneId => activeSpec?.id;
        public string ActiveEventId => activeEventId;
        public float CurrentTime => elapsedSeconds;
        public float DurationSeconds => activeSpec?.duration_sec ?? 0f;
        public int CurrentWholeSecond => Mathf.FloorToInt(elapsedSeconds);
        public int Current24FpsFrame => Mathf.FloorToInt(elapsedSeconds * 24f);
        public int CurrentShotIndex { get; private set; }
        public SrtCue? ActiveSrtCue => IsPlaying ? activeTimeline?.EvaluateSeconds(elapsedSeconds) : null;
        public string ActiveSubtitleText => ActiveSrtCue.HasValue ? ActiveSrtCue.Value.FormattedDisplay : string.Empty;
        public float TitleCardAlpha { get; private set; }

        public event Action<string, bool> CutsceneCompleted;

        public ShizilouCutscenePlayer(ShizilouSession session, ShizilouWorld world)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public bool Begin(string eventId, string cutsceneId, bool skipKeyCurrentlyHeld = false)
        {
            if (string.IsNullOrEmpty(eventId) || string.IsNullOrEmpty(cutsceneId))
                return false;

            if (!session.Catalog.Cutscenes.TryGetValue(cutsceneId, out var spec))
                return false;

            activeEventId = eventId;
            activeSpec = spec;
            session.Catalog.CutsceneTimelines.TryGetValue(cutsceneId, out activeTimeline);
            elapsedSeconds = 0f;
            TitleCardAlpha = 0f;
            awaitInitialSkipRelease = skipKeyCurrentlyHeld;

            session.ClearSubtitles();
            EvaluateFrame(0f);
            return true;
        }

        /// <summary>
        /// Advances active cutscene by deltaTime, or immediately converges to end-state if skipRequested is true.
        /// Returns true on the frame the cutscene finishes or is skipped.
        /// </summary>
        public bool Step(float deltaTime, bool skipPressed, bool skipHeld)
        {
            if (!IsPlaying) return false;

            if (awaitInitialSkipRelease)
            {
                if (!skipHeld)
                    awaitInitialSkipRelease = false;
                skipPressed = false;
            }

            if (skipPressed)
            {
                FinishAndConverge(skipped: true);
                return true;
            }

            elapsedSeconds = Mathf.Min(activeSpec.duration_sec, elapsedSeconds + Mathf.Max(0f, deltaTime));
            if (elapsedSeconds >= activeSpec.duration_sec)
            {
                FinishAndConverge(skipped: false);
                return true;
            }

            EvaluateFrame(elapsedSeconds);
            return false;
        }

        void FinishAndConverge(bool skipped)
        {
            string finishedCutsceneId = activeSpec.id;
            string finishedEventId = activeEventId;

            activeSpec = null;
            activeTimeline = null;
            activeEventId = null;
            awaitInitialSkipRelease = false;

            // Single shared atomic end-state convergence function for BOTH natural completion and skip at any second!
            session.CompleteCutsceneEvent(finishedEventId, skipped);
            world.ResetActorLimbPoses();
            world.ApplySessionState(session);
            SnapEndStateTransformsAndCamera(finishedCutsceneId);

            TitleCardAlpha = finishedCutsceneId == ShizilouData.CutsceneBloodDebtPaidId ? 1f : 0f;
            CutsceneCompleted?.Invoke(finishedCutsceneId, skipped);
        }

        void SnapEndStateTransformsAndCamera(string cutsceneId)
        {
            switch (cutsceneId)
            {
                case ShizilouData.CutsceneWindowTableId:
                    world.HeroRoot.SetPositionAndRotation(ShizilouMap.Hero2FDuelStart, Quaternion.Euler(0f, 180f, 0f));
                    world.BossRoot.SetPositionAndRotation(ShizilouMap.Boss2FDuelStart, Quaternion.Euler(0f, 0f, 0f));
                    world.ApplyOverShoulderLockCamera(ShizilouMap.Hero2FDuelStart, ShizilouMap.Boss2FDuelStart,
                        upperFloor: true, deltaTime: 0f, snapImmediate: true);
                    break;

                case ShizilouData.CutsceneBreakWindowId:
                    // Guaranteed y = 0.00m bluestone snap (never suspended mid-air even when skipped at t = 6s!)
                    world.HeroRoot.SetPositionAndRotation(ShizilouMap.HeroStreetDuelStart, Quaternion.Euler(0f, 180f, 0f));
                    world.BossRoot.SetPositionAndRotation(ShizilouMap.BossStreetDuelStart, Quaternion.Euler(0f, 0f, 0f));
                    world.ApplyOverShoulderLockCamera(ShizilouMap.HeroStreetDuelStart, ShizilouMap.BossStreetDuelStart,
                        upperFloor: false, deltaTime: 0f, snapImmediate: true);
                    break;

                case ShizilouData.CutsceneBloodDebtPaidId:
                    world.HeroRoot.SetPositionAndRotation(ShizilouMap.HeroCangueEndPos, Quaternion.Euler(0f, -90f, 0f));
                    world.BossRoot.SetPositionAndRotation(ShizilouMap.BossStreetDuelStart, Quaternion.Euler(86f, 0f, 0f));
                    SetShot(new Vector3(2.8f, 7.6f, -9.2f), new Vector3(-2.6f, 1.4f, 1.8f), 48f);
                    break;
            }
        }

        public void EvaluateFrame(float t)
        {
            if (!IsPlaying) return;
            world.ResetActorLimbPoses();
            world.TickAmbientMicroDynamics(1f / 24f);
            if (world.ProjectileVisual) world.ProjectileVisual.gameObject.SetActive(false);
            if (world.BossFinisherRedDot) world.BossFinisherRedDot.gameObject.SetActive(false);

            switch (activeSpec.id)
            {
                case ShizilouData.CutsceneWindowTableId:
                    EvaluateWindowTable30s(Mathf.Clamp(t, 0f, 30f));
                    break;
                case ShizilouData.CutsceneBreakWindowId:
                    EvaluateBreakWindow15s(Mathf.Clamp(t, 0f, 15f));
                    break;
                case ShizilouData.CutsceneBloodDebtPaidId:
                    EvaluateBloodDebtPaid35s(Mathf.Clamp(t, 0f, 35f));
                    break;
            }
        }

        // =========================================================================================
        // Cutscene 1: 《临街那桌》 (30s, 24fps whole-second cuts: 0-4, 4-9, 9-14, 14-19, 19-24, 24-30)
        // =========================================================================================
        void EvaluateWindowTable30s(float t)
        {
            TitleCardAlpha = 0f;
            int sec = Mathf.FloorToInt(t);

            // Exact prop & state transitions at 22s, 25s, 26s per 过场分镜.md
            bool tableFlipped = t >= 22f;
            bool bossBladesOut = t >= 25f;
            bool heroBladeOut = t >= 26f;

            world.MainTableIntactRoot.gameObject.SetActive(!tableFlipped);
            world.MainTableOverturnedRoot.gameObject.SetActive(tableFlipped);
            world.ParlorGuestsRoot.gameObject.SetActive(!tableFlipped);
            world.StairGateOpenVisual.gameObject.SetActive(!tableFlipped);
            world.StairGateClosedVisual.gameObject.SetActive(tableFlipped);

            world.BossTwinBladeRight.gameObject.SetActive(bossBladesOut);
            world.BossTwinBladeLeft.gameObject.SetActive(bossBladesOut);
            world.HeroShortBladeHand.gameObject.SetActive(heroBladeOut);

            // Petition paper: pressed onto table corner at 9.6s, slides to window floor at 26s
            if (t < 9.5f)
            {
                world.PetitionPaperProp.gameObject.SetActive(false);
            }
            else if (t < 22f)
            {
                world.PetitionPaperProp.gameObject.SetActive(true);
                world.PetitionPaperProp.position = ShizilouMap.MainTableIntactPos + new Vector3(0.46f, 0.80f, 0.28f);
            }
            else
            {
                world.PetitionPaperProp.gameObject.SetActive(true);
                float slideFloor = Smooth(t, 22f, 26.2f);
                world.PetitionPaperProp.position = Vector3.Lerp(
                    new Vector3(0.32f, ShizilouMap.UpperFloorY + 0.62f, 6.20f),
                    new Vector3(0.42f, ShizilouMap.UpperFloorY + 0.02f, 5.25f),
                    slideFloor);
            }

            // Actor positions on 2F (+3.90m)
            Vector3 heroStairTop = new Vector3(3.35f, ShizilouMap.UpperFloorY, 10.65f);
            Vector3 heroTableFront = new Vector3(0.15f, ShizilouMap.UpperFloorY, 7.65f);
            float walkToTable = Smooth(t, 0.4f, 9.2f);
            float stepBackToStandoff = Smooth(t, 25.5f, 29.2f);
            Vector3 heroPos = Vector3.Lerp(Vector3.Lerp(heroStairTop, heroTableFront, walkToTable),
                ShizilouMap.Hero2FDuelStart, stepBackToStandoff);
            Vector3 bossSeat = new Vector3(0.0f, ShizilouMap.UpperFloorY, 5.55f);
            Vector3 bossPos = Vector3.Lerp(bossSeat, ShizilouMap.Boss2FDuelStart, Smooth(t, 22.0f, 25.5f));

            world.HeroRoot.position = heroPos;
            world.HeroRoot.rotation = Quaternion.LookRotation((bossPos - heroPos).normalized, Vector3.up);
            world.BossRoot.position = bossPos;
            world.BossRoot.rotation = Quaternion.LookRotation((heroPos - bossPos).normalized, Vector3.up);

            // Limb acting
            if (t >= 9.2f && t < 14f)
                world.HeroLeftArm.localRotation = Quaternion.Euler(-52f, 0f, 8f); // pressing petition paper onto table corner
            else if (t >= 21.6f && t < 23.4f)
                world.HeroLeftArm.localRotation = Quaternion.Euler(-85f, 0f, 12f); // flipping main wine table upward!
            if (heroBladeOut)
                world.HeroRightArm.localRotation = Quaternion.Euler(-32f, 0f, -10f);
            if (bossBladesOut)
            {
                world.BossRightArm.localRotation = Quaternion.Euler(-58f, -18f, -14f);
                world.BossLeftArm.localRotation = Quaternion.Euler(-58f, 18f, 14f);
            }

            // 24fps whole-second shot cuts per 过场分镜.md
            if (sec < 4)
            {
                // 00-04s: Low backlit stair-landing shot framing Wu Song entering 2F corridor + open window + distant Zishi bamboo curtain
                CurrentShotIndex = 1;
                SetShot(
                    new Vector3(3.65f, ShizilouMap.UpperFloorY + 1.05f, 11.45f),
                    new Vector3(-1.40f, ShizilouMap.UpperFloorY + 1.10f, 3.60f),
                    54f);
            }
            else if (sec < 9)
            {
                // 04-09s: Side medium shot of street-facing window table, Ximen Qing leaning by sill with porcelain cup
                CurrentShotIndex = 2;
                SetShot(
                    new Vector3(2.45f, ShizilouMap.UpperFloorY + 1.32f, 6.25f),
                    new Vector3(-0.15f, ShizilouMap.UpperFloorY + 1.08f, 6.05f),
                    38f);
            }
            else if (sec < 14)
            {
                // 09-14s: Wu Song presses rejected petition paper onto table corner -> tabletop close-up
                CurrentShotIndex = 3;
                if (sec < 11)
                {
                    SetShot(
                        new Vector3(1.55f, ShizilouMap.UpperFloorY + 1.36f, 6.95f),
                        new Vector3(0.18f, ShizilouMap.UpperFloorY + 0.92f, 6.60f),
                        35f);
                }
                else
                {
                    Vector3 paper = world.PetitionPaperProp.position;
                    SetShot(paper + new Vector3(0.42f, 0.36f, 0.44f), paper, 28f);
                }
            }
            else if (sec < 19)
            {
                // 14-19s: Close-up on Ximen Qing's cooling smile & hand reaching for waist twin blades as guests retreat
                CurrentShotIndex = 4;
                SetShot(
                    bossPos + new Vector3(0.45f, 1.38f, 1.45f),
                    bossPos + new Vector3(0.0f, 1.24f, 0.0f),
                    32f);
            }
            else if (sec < 24)
            {
                // 19-24s: Frontal close-up on Wu Song -> violent table flip at exact 22.0s!
                CurrentShotIndex = 5;
                SetShot(
                    heroPos + new Vector3(-0.35f, 1.36f, -1.65f),
                    heroPos + new Vector3(-0.10f, 1.18f, 0.0f),
                    sec >= 22 ? 42f : 33f);
            }
            else
            {
                // 24-30s: Two-shot standoff (25s twin blades, 26s short blade) -> 27-30s smooth pull back to 2F over-shoulder lock-on
                CurrentShotIndex = 6;
                Vector3 midEye = new Vector3(2.35f, ShizilouMap.UpperFloorY + 1.42f, 7.75f);
                Vector3 midLook = new Vector3(0.0f, ShizilouMap.UpperFloorY + 1.18f, 7.45f);
                if (t < 27f)
                {
                    SetShot(midEye, midLook, 44f);
                }
                else
                {
                    float settle = Smooth(t, 27f, 30f);
                    SetShot(midEye, midLook, 44f);
                    Vector3 shotPos = world.Camera.transform.position;
                    Quaternion shotRot = world.Camera.transform.rotation;
                    world.ApplyOverShoulderLockCamera(heroPos, bossPos, upperFloor: true, deltaTime: 0f, snapImmediate: true);
                    world.Camera.transform.position = Vector3.Lerp(shotPos, world.Camera.transform.position, settle);
                    world.Camera.transform.rotation = Quaternion.Slerp(shotRot, world.Camera.transform.rotation, settle);
                    world.Camera.fieldOfView = Mathf.Lerp(44f, 58f, settle);
                }
            }
        }

        // =========================================================================================
        // Cutscene 2: 《破窗》 (15s, zero black screen: 0-5 indoor smash, 5-10 dive over awning, 10-15 street landing)
        // =========================================================================================
        void EvaluateBreakWindow15s(float t)
        {
            TitleCardAlpha = 0f;
            int sec = Mathf.FloorToInt(t);

            bool windowShattered = t >= 2.0f;
            bool awningCollapsed = t >= 6.5f;
            bool barriersClosed = t >= 9.0f;
            bool upperLocked = t >= 12.0f;

            world.Window2FIntactRoot.gameObject.SetActive(!windowShattered);
            world.Window2FShatteredRoot.gameObject.SetActive(windowShattered);
            world.AwningIntactRoot.gameObject.SetActive(!awningCollapsed);
            world.AwningCollapsedRoot.gameObject.SetActive(awningCollapsed);
            world.StreetBarriersOpenRoot.gameObject.SetActive(!barriersClosed);
            world.StreetBarriersClosedRoot.gameObject.SetActive(barriersClosed);
            world.OuterStairIntactLower.gameObject.SetActive(!upperLocked);
            world.OuterStairBrokenLower.gameObject.SetActive(upperLocked);

            world.HeroShortBladeHand.gameObject.SetActive(true);
            world.BossTwinBladeRight.gameObject.SetActive(true);
            world.BossTwinBladeLeft.gameObject.SetActive(true);

            // Ximen Qing trajectory: 2F window impact (0-2s) -> vault out (3.6-5s) -> crash +2.1m awning/+1.8m landing (5-8s) -> 1F street roll (9s)
            Vector3 bossPos;
            if (t < 3.8f)
            {
                float stumble = Smooth(t, 0f, 2.0f);
                bossPos = Vector3.Lerp(new Vector3(0.0f, ShizilouMap.UpperFloorY, 6.40f),
                    new Vector3(0.0f, ShizilouMap.UpperFloorY, 4.92f), stumble);
            }
            else if (t < 6.5f)
            {
                float fallToAwning = Smooth(t, 3.8f, 6.5f);
                bossPos = Vector3.Lerp(new Vector3(0.0f, ShizilouMap.UpperFloorY + 0.45f, 4.55f),
                    ShizilouMap.AwningBufferPos, fallToAwning);
            }
            else if (t < 9.0f)
            {
                float rollToStreet = Smooth(t, 6.5f, 9.0f);
                bossPos = Vector3.Lerp(ShizilouMap.OuterStairBufferPos, ShizilouMap.BossStreetDuelStart, rollToStreet);
            }
            else
            {
                bossPos = ShizilouMap.BossStreetDuelStart;
            }

            // Wu Song trajectory: 2F pursuit & dodge sleeve dart (0-10s) -> one-handed vault over sill & outer-stair tap (10-12s) -> 1F bluestone (12s)
            Vector3 heroPos;
            if (t < 10.0f)
            {
                float rushSill = Smooth(t, 0f, 4.8f);
                heroPos = Vector3.Lerp(new Vector3(0.0f, ShizilouMap.UpperFloorY, 7.80f),
                    new Vector3(0.15f, ShizilouMap.UpperFloorY, 5.15f), rushSill);
            }
            else if (t < 12.0f)
            {
                float leap = Smooth(t, 10.0f, 12.0f);
                Vector3 sillVault = new Vector3(0.20f, ShizilouMap.UpperFloorY + 0.35f, 4.35f);
                Vector3 midBeam = ShizilouMap.OuterStairBufferPos;
                heroPos = leap < 0.55f
                    ? Vector3.Lerp(sillVault, midBeam, leap / 0.55f)
                    : Vector3.Lerp(midBeam, ShizilouMap.HeroStreetDuelStart, (leap - 0.55f) / 0.45f);
            }
            else
            {
                heroPos = ShizilouMap.HeroStreetDuelStart;
            }

            world.BossRoot.position = bossPos;
            world.HeroRoot.position = heroPos;
            Vector3 flatLook = bossPos - heroPos;
            flatLook.y = 0f;
            if (flatLook.sqrMagnitude > 0.001f)
            {
                world.HeroRoot.rotation = Quaternion.LookRotation(flatLook.normalized, Vector3.up);
                world.BossRoot.rotation = Quaternion.LookRotation((-flatLook).normalized, Vector3.up);
            }

            // Sleeve dart flash at 2.8-3.4s
            if (t >= 2.8f && t < 3.45f && world.ProjectileVisual)
            {
                world.ProjectileVisual.gameObject.SetActive(true);
                world.ProjectileVisual.position = Vector3.Lerp(
                    bossPos + Vector3.up * 1.25f,
                    heroPos + new Vector3(0.35f, 1.35f, 0f),
                    Smooth(t, 2.8f, 3.45f));
            }

            // Continuous two-shot structure (zero black screen)
            if (sec < 5)
            {
                // 00-05s: Shot 1A indoor tight follow onto shattering window lattice
                CurrentShotIndex = 1;
                SetShot(
                    new Vector3(1.15f, ShizilouMap.UpperFloorY + 1.48f, 7.35f),
                    bossPos + Vector3.up * 1.15f,
                    54f);
            }
            else if (sec < 10)
            {
                // 05-10s: Shot 1B continuous rush out under gray-tile eaves past wine banner following Ximen crashing onto awning & street
                CurrentShotIndex = 1;
                float dive = Smooth(t, 5.0f, 9.4f);
                Vector3 eye = Vector3.Lerp(
                    new Vector3(-0.85f, ShizilouMap.UpperFloorY + 1.35f, 4.10f),
                    new Vector3(-2.45f, 2.85f, 1.25f),
                    dive);
                SetShot(eye, bossPos + Vector3.up * 0.95f, 56f);
            }
            else
            {
                // 10-15s: Shot 2 street low upward angle on Wu Song vaulting down -> 13-15s seamless push into 1F over-shoulder lock-on
                CurrentShotIndex = 2;
                Vector3 lowEye = new Vector3(-2.15f, 0.95f, -0.65f);
                Vector3 lowTarget = Vector3.Lerp(heroPos + Vector3.up * 1.10f, bossPos + Vector3.up * 1.05f, Smooth(t, 11.5f, 13.0f));
                if (t < 13f)
                {
                    SetShot(lowEye, lowTarget, 48f);
                }
                else
                {
                    float settle = Smooth(t, 13f, 15f);
                    SetShot(lowEye, lowTarget, 48f);
                    Vector3 shotPos = world.Camera.transform.position;
                    Quaternion shotRot = world.Camera.transform.rotation;
                    world.ApplyOverShoulderLockCamera(heroPos, bossPos, upperFloor: false, deltaTime: 0f, snapImmediate: true);
                    world.Camera.transform.position = Vector3.Lerp(shotPos, world.Camera.transform.position, settle);
                    world.Camera.transform.rotation = Quaternion.Slerp(shotRot, world.Camera.transform.rotation, settle);
                    world.Camera.fieldOfView = Mathf.Lerp(48f, 60f, settle);
                }
            }
        }

        // =========================================================================================
        // Cutscene 3: 《血债还》 (35s: 0-6, 6-12, 12-19, 19-25, 25-30, 30-35 + Chapter Title Card)
        // =========================================================================================
        void EvaluateBloodDebtPaid35s(float t)
        {
            int sec = Mathf.FloorToInt(t);

            bool bladeSheathed = t >= 8.0f;
            bool paperPocketed = t >= 10.6f;
            bool bailiffsArrived = t >= 19.0f;
            bool badgePlaced = t >= 26.0f;
            bool cangueLocked = t >= 30.0f;

            TitleCardAlpha = t >= 32.0f ? Smooth(t, 32.0f, 34.2f) : 0f;

            // Ximen Qing fallen on street bluestone + dropped notched blade
            world.BossRoot.SetPositionAndRotation(ShizilouMap.BossStreetDuelStart, Quaternion.Euler(86f, 0f, 0f));
            world.BossTwinBladeRight.gameObject.SetActive(false);
            world.BossTwinBladeLeft.gameObject.SetActive(false);
            world.BossDroppedStreetBlade.gameObject.SetActive(true);

            world.HeroShortBladeHand.gameObject.SetActive(!bladeSheathed);
            world.ConstableBadgeOnBench.gameObject.SetActive(badgePlaced);
            world.HeroCangue.gameObject.SetActive(cangueLocked);
            world.BailiffsRoot.gameObject.SetActive(bailiffsArrived);

            // Drifted petition paper on bluestone beside Wu Song's boot (0-10.6s)
            Vector3 heroStartStreet = new Vector3(-0.85f, ShizilouMap.StreetY, -0.45f);
            world.PetitionPaperProp.gameObject.SetActive(!paperPocketed);
            if (!paperPocketed)
            {
                float drift = Smooth(t, 0f, 4.5f);
                Vector3 paperGround = heroStartStreet + new Vector3(0.32f, 0.025f, -0.28f);
                Vector3 liftToPocket = heroStartStreet + new Vector3(0.08f, 1.05f, 0.14f);
                world.PetitionPaperProp.position = t < 8.8f
                    ? Vector3.Lerp(paperGround + new Vector3(0.55f, 0.18f, 0.45f), paperGround, drift)
                    : Vector3.Lerp(paperGround, liftToPocket, Smooth(t, 8.8f, 10.5f));
            }

            // Bailiffs halt 3 paces (~2.4m) away at street exit (19-25s)
            if (bailiffsArrived)
            {
                float approach = Smooth(t, 19.0f, 21.4f);
                float escortWalk = Smooth(t, 30.8f, 35.0f);
                Vector3 haltPos = ShizilouMap.BailiffGroupPos;
                world.BailiffsRoot.position = Vector3.Lerp(haltPos + new Vector3(-2.4f, 0f, 0f), haltPos, approach)
                                              + new Vector3(-1.8f * escortWalk, 0f, 0f);
            }

            // Wu Song movement & posture across 0-35s
            Vector3 benchSidePos = ShizilouMap.BadgeBenchPos + new Vector3(0.45f, 0f, -0.20f);
            Vector3 cangueMeetPos = ShizilouMap.HeroCangueEndPos;
            Vector3 heroPos;
            Quaternion heroRot;

            if (t < 19.0f)
            {
                heroPos = heroStartStreet;
                // 12-19s: Turns head/shoulders looking down Zishi Street bend toward Wu house 2F bamboo curtain
                float lookZishi = Smooth(t, 11.8f, 13.2f);
                heroRot = Quaternion.Slerp(Quaternion.Euler(0f, 195f, 0f), Quaternion.Euler(0f, 222f, 0f), lookZishi);
            }
            else if (t < 27.5f)
            {
                float stepToBench = Smooth(t, 24.6f, 26.2f);
                heroPos = Vector3.Lerp(heroStartStreet, benchSidePos, stepToBench);
                heroRot = Quaternion.Euler(0f, -90f, 0f);
            }
            else if (t < 30.8f)
            {
                float walkToCangue = Smooth(t, 27.5f, 29.8f);
                heroPos = Vector3.Lerp(benchSidePos, cangueMeetPos, walkToCangue);
                heroRot = Quaternion.Euler(0f, -90f, 0f);
                // Hold both wrists forward together to receive the wooden cangue
                world.HeroRightArm.localRotation = Quaternion.Euler(-74f, -12f, 0f);
                world.HeroLeftArm.localRotation = Quaternion.Euler(-74f, 12f, 0f);
            }
            else
            {
                float escort = Smooth(t, 30.8f, 35.0f);
                heroPos = cangueMeetPos + new Vector3(-1.8f * escort, 0f, 0f);
                heroRot = Quaternion.Euler(0f, -90f, 0f);
            }

            world.HeroRoot.SetPositionAndRotation(heroPos, heroRot);

            // 24fps whole-second shot cuts per 过场分镜.md
            if (sec < 6)
            {
                // 00-06s: Low bluestone shot on notched blade, swaying 2F broken curtain & petition paper beside Wu Song's boot (6s silent)
                CurrentShotIndex = 1;
                SetShot(
                    heroStartStreet + new Vector3(1.15f, 0.34f, -1.45f),
                    heroStartStreet + new Vector3(0.20f, 0.22f, -0.10f),
                    34f);
            }
            else if (sec < 12)
            {
                // 06-12s: Medium close-up on Wu Song sheathing short blade (8s) & folding petition paper into his chest
                CurrentShotIndex = 2;
                SetShot(
                    heroStartStreet + new Vector3(0.65f, 1.32f, -1.85f),
                    heroStartStreet + new Vector3(0.0f, 1.08f, 0.0f),
                    36f);
            }
            else if (sec < 19)
            {
                // 12-19s: Over-shoulder subjective distant shot down Zishi Street bend onto Wu house 2F old bamboo curtain & 1F doorframe
                CurrentShotIndex = 3;
                SetShot(
                    heroStartStreet + new Vector3(0.52f, 1.54f, 0.65f),
                    ShizilouMap.ZishiBambooCurtainPos + new Vector3(0f, -1.1f, 0f),
                    32f);
            }
            else if (sec < 25)
            {
                // 19-25s: Street-mouth medium shot of 3 County Bailiffs halting 3 paces away holding heavy wooden cangue
                CurrentShotIndex = 4;
                SetShot(
                    new Vector3(-1.40f, 1.46f, -2.85f),
                    ShizilouMap.BailiffGroupPos + new Vector3(0.3f, 1.15f, 0f),
                    40f);
            }
            else if (sec < 30)
            {
                // 25-30s: Wu Song sets Yanggu Constable badge on overturned bench (26s) & steps forward holding out both wrists
                CurrentShotIndex = 5;
                SetShot(
                    new Vector3(-2.15f, 1.28f, -2.75f),
                    Vector3.Lerp(ShizilouMap.BadgeBenchPos + Vector3.up * 0.68f, heroPos + Vector3.up * 1.15f, Smooth(t, 26.8f, 28.8f)),
                    38f);
            }
            else
            {
                // 30-35s: Cangue closes (30s) -> high crane overview of two-story Lion Tower gray-tile eaves &broken 2F window -> 32-35s title card
                CurrentShotIndex = 6;
                float crane = Smooth(t, 30.4f, 34.6f);
                Vector3 eye = Vector3.Lerp(
                    cangueMeetPos + new Vector3(1.15f, 1.42f, -1.45f),
                    new Vector3(2.8f, 7.6f, -9.2f),
                    crane);
                Vector3 look = Vector3.Lerp(
                    cangueMeetPos + new Vector3(0f, 1.20f, 0.15f),
                    new Vector3(-2.6f, 1.8f, 1.8f),
                    crane);
                SetShot(eye, look, Mathf.Lerp(34f, 48f, crane));
            }
        }

        void SetShot(Vector3 eye, Vector3 target, float fov)
        {
            var cam = world.Camera;
            if (!cam) return;
            cam.transform.position = eye;
            Vector3 delta = target - eye;
            if (delta.sqrMagnitude > 0.0001f)
                cam.transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
            cam.fieldOfView = fov;
        }

        static float Smooth(float t, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, t));
    }
}

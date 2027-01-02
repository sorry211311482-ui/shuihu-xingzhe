using UnityEngine;

namespace Xingzhe.Shizilou
{
    /// <summary>
    /// Drives 24fps real-time storyboard camera blocking for the three Shizilou cutscenes
    /// (临街那桌 30s, 破窗 15s, 血债还 35s), narrow-stair FOV compression (62° -> 56°),
    /// third-person over-shoulder combat lock-on, and impact micro-shake.
    /// </summary>
    public sealed class ShizilouCutsceneDirector
    {
        private float _shakeAmplitude;
        private float _shakePhase;

        public string ActiveShotDescription { get; private set; } = string.Empty;
        public float CurrentShakeAmplitude => _shakeAmplitude;

        public void AddCameraShake(float amplitude)
        {
            _shakeAmplitude = Mathf.Clamp(Mathf.Max(_shakeAmplitude, amplitude), 0f, 0.55f);
        }

        public void UpdateCameraAndStaging(ShizilouSceneRefs refs, ShizilouCombatSimulation sim, float dt)
        {
            if (refs == null || refs.MainCamera == null || sim == null)
                return;

            ShizilouQuestState quest = sim.Quest;

            for (int i = 0; i < sim.FrameEvents.Count; i++)
            {
                if (sim.FrameEvents[i].CameraShakeAmplitude > 0f)
                    AddCameraShake(sim.FrameEvents[i].CameraShakeAmplitude);
            }

            if (quest.IsCutscenePlaying)
            {
                _shakeAmplitude = 0f;
                DriveCutscene(refs, quest.ActiveCutsceneId, quest.ActiveCutsceneTime);
                return;
            }

            DriveGameplayCamera(refs, sim, dt);
        }

        private void DriveGameplayCamera(ShizilouSceneRefs refs, ShizilouCombatSimulation sim, float dt)
        {
            Camera cam = refs.MainCamera;
            ShizilouQuestState quest = sim.Quest;

            Vector3 desiredPos;
            Vector3 lookTarget;
            float targetFov;

            if (quest.HasFlag("flag.cutscene_ending_done"))
            {
                ActiveShotDescription = "SZ05_收章高俯瞰";
                desiredPos = new Vector3(-9.2f, 8.8f, -12.8f);
                lookTarget = new Vector3(-2.5f, 1.8f, -3.5f);
                targetFov = 54f;
            }
            else if (sim.IsCombatActive)
            {
                // Third-person over-shoulder lock-on framing both Wu Song and Ximen Qing
                ActiveShotDescription = sim.IsBossInP1 ? "SZ03_二楼越肩锁定" : "SZ04_长街越肩锁定";
                Vector3 toBoss = sim.BossPosition - sim.HeroPosition;
                toBoss.y = 0f;
                Vector3 forward = toBoss.sqrMagnitude > 0.001f ? toBoss.normalized : sim.HeroForward;
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

                float backDist = sim.IsBossInP1 ? 2.55f : 3.35f;
                float upHeight = sim.IsBossInP1 ? 1.85f : 2.15f;
                desiredPos = sim.HeroPosition - forward * backDist + right * 0.68f + Vector3.up * upHeight;

                if (sim.IsBossInP1)
                {
                    // Keep indoor camera inside 2F walls so pillars/walls never occlude lock-on
                    desiredPos.x = Mathf.Clamp(desiredPos.x, -4.35f, 4.35f);
                    desiredPos.z = Mathf.Clamp(desiredPos.z, 2.05f, 9.65f);
                    desiredPos.y = Mathf.Clamp(desiredPos.y, 5.15f, 6.75f);
                }

                lookTarget = Vector3.Lerp(sim.HeroPosition + Vector3.up * 1.25f, sim.BossPosition + Vector3.up * 1.15f, 0.68f);
                targetFov = sim.IsBossInP1 ? 58f : 60f;
            }
            else if (quest.CurrentSpot == "spot.SZ02_lobby_stairs")
            {
                // 14-step narrow staircase compression camera: FOV smoothly 62° -> 56°
                ActiveShotDescription = "SZ02_窄梯压镜";
                float climb = sim.StairClimbProgress;
                targetFov = Mathf.Lerp(62f, 56f, climb);
                desiredPos = sim.HeroPosition + new Vector3(0.85f, Mathf.Lerp(1.95f, 1.55f, climb), -2.45f);
                desiredPos.x = Mathf.Clamp(desiredPos.x, -4.35f, 3.80f);
                lookTarget = sim.HeroPosition + new Vector3(0.15f, 1.35f, 1.80f);
            }
            else
            {
                // SZ01 Crossroad exploration camera framing two-story Shizilou eaves
                ActiveShotDescription = "SZ01_十字街赴楼";
                targetFov = 62f;
                desiredPos = sim.HeroPosition + new Vector3(0.55f, 2.45f, -3.85f);
                lookTarget = sim.HeroPosition + new Vector3(0f, 1.55f, 3.20f);
            }

            float smooth = dt <= 0f ? 1f : (1f - Mathf.Exp(-dt * 12f));
            cam.transform.position = Vector3.Lerp(cam.transform.position, desiredPos, smooth);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, smooth);

            if (_shakeAmplitude > 0.001f)
            {
                _shakePhase += Mathf.Max(0.016f, dt) * 48f;
                Vector3 shakeOffset = new Vector3(
                    Mathf.Sin(_shakePhase * 1.3f),
                    Mathf.Cos(_shakePhase * 1.7f) * 0.7f,
                    0f) * (_shakeAmplitude * 0.16f);
                cam.transform.position += shakeOffset;
                _shakeAmplitude = Mathf.MoveTowards(_shakeAmplitude, 0f, Mathf.Max(0.016f, dt) * 1.85f);
            }

            Vector3 lookDir = lookTarget - cam.transform.position;
            if (lookDir.sqrMagnitude > 0.0001f)
                cam.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
        }

        private void DriveCutscene(ShizilouSceneRefs refs, string cutsceneId, float t)
        {
            // Snap to 24fps whole-second storyboard cuts as specified in 过场分镜.md
            switch (cutsceneId)
            {
                case "cutscene.window_table":
                    StageCutscene1WindowTable(refs, t);
                    break;
                case "cutscene.break_window":
                    StageCutscene2BreakWindow(refs, t);
                    break;
                case "cutscene.blood_debt_paid":
                    StageCutscene3BloodDebtPaid(refs, t);
                    break;
            }
        }

        private void StageCutscene1WindowTable(ShizilouSceneRefs refs, float t)
        {
            Camera cam = refs.MainCamera;
            refs.BossRoot.gameObject.SetActive(true);

            if (t < 4f)
            {
                // 00-04s: 2F stair threshold low-angle backlight, open window + distant Zishi Street Wu house curtain visible
                ActiveShotDescription = "片一_00_04_楼梯口逆光起镜";
                float k = Mathf.Clamp01(t / 4f);
                SetActor(refs.HeroRoot, Vector3.Lerp(new Vector3(-3.35f, 3.90f, 7.85f), new Vector3(-1.40f, 3.90f, 6.10f), k), new Vector3(0.3f, 0f, -1f));
                SetActor(refs.BossRoot, new Vector3(0.0f, 3.90f, 2.65f), new Vector3(-0.25f, 0f, 1f));
                SetCam(cam, new Vector3(-3.85f, 5.05f, 8.60f), new Vector3(1.85f, 4.75f, 0.80f), 56f);
            }
            else if (t < 9f)
            {
                // 04-09s: Side medium shot of Ximen Qing leaning by window sill ("添双箸，满上")
                ActiveShotDescription = "片一_04_09_临街雅座侧面中景";
                SetActor(refs.HeroRoot, new Vector3(-0.65f, 3.90f, 5.30f), Vector3.back);
                SetActor(refs.BossRoot, new Vector3(0.0f, 3.90f, 2.65f), Vector3.forward);
                SetCam(cam, new Vector3(2.45f, 5.15f, 3.85f), new Vector3(-0.15f, 4.95f, 3.25f), 50f);
            }
            else if (t < 14f)
            {
                // 09-14s: Wu Song presses returned petition paper onto table corner
                ActiveShotDescription = "片一_09_14_按状纸特写";
                SetActor(refs.HeroRoot, new Vector3(0.0f, 3.90f, 4.55f), Vector3.back);
                SetActor(refs.BossRoot, new Vector3(0.0f, 3.90f, 2.65f), Vector3.forward);
                if (refs.PetitionPaperProp != null)
                {
                    refs.PetitionPaperProp.gameObject.SetActive(true);
                    refs.PetitionPaperProp.position = new Vector3(0.35f, 4.70f, 3.85f);
                }
                SetCam(cam, new Vector3(0.95f, 5.15f, 4.35f), new Vector3(0.18f, 4.68f, 3.65f), 44f);
            }
            else if (t < 19f)
            {
                // 14-19s: Ximen Qing close-up, hand inching toward twin-blade hilt, guests backing away
                ActiveShotDescription = "片一_14_19_西门庆冷笑摸刀";
                SetActor(refs.HeroRoot, new Vector3(0.0f, 3.90f, 4.55f), Vector3.back);
                SetActor(refs.BossRoot, new Vector3(0.0f, 3.90f, 2.58f), Vector3.forward);
                SetCam(cam, new Vector3(-0.65f, 5.12f, 3.95f), new Vector3(0.0f, 5.05f, 2.60f), 42f);
            }
            else if (t < 24f)
            {
                // 19-24s: Wu Song close-up -> 22s slams & overturns main banquet table!
                ActiveShotDescription = "片一_19_24_第22秒掀翻主酒案";
                SetActor(refs.HeroRoot, new Vector3(0.0f, 3.90f, 4.75f), Vector3.back);
                SetActor(refs.BossRoot, new Vector3(0.0f, 3.90f, 2.55f), Vector3.forward);
                SetCam(cam, new Vector3(0.45f, 5.08f, 3.35f), new Vector3(0.0f, 5.15f, 4.75f), 46f);
            }
            else
            {
                // 24-30s: 25s Ximen draws twin blades, 26s Wu Song draws short blade, 27-30s smooth push to over-shoulder lock-on
                ActiveShotDescription = "片一_24_30_双双亮刃推回越肩";
                float k = Mathf.Clamp01((t - 27f) / 3f);
                Vector3 heroPos = Vector3.Lerp(new Vector3(0.0f, 3.90f, 5.85f), ShizilouQuestState.P1HeroStart, k);
                SetActor(refs.HeroRoot, heroPos, Vector3.back);
                SetActor(refs.BossRoot, ShizilouQuestState.P1BossStart, Vector3.forward);

                Vector3 midCam = new Vector3(2.85f, 5.25f, 4.85f);
                Vector3 lockCam = ShizilouQuestState.P1HeroStart + new Vector3(-0.68f, 1.85f, 2.45f);
                Vector3 midLook = new Vector3(0.0f, 5.05f, 4.45f);
                Vector3 lockLook = Vector3.Lerp(ShizilouQuestState.P1HeroStart + Vector3.up * 1.25f, ShizilouQuestState.P1BossStart + Vector3.up * 1.15f, 0.68f);
                SetCam(cam, Vector3.Lerp(midCam, lockCam, k), Vector3.Lerp(midLook, lockLook, k), Mathf.Lerp(52f, 58f, k));
            }
        }

        private void StageCutscene2BreakWindow(ShizilouSceneRefs refs, float t)
        {
            Camera cam = refs.MainCamera;
            refs.BossRoot.gameObject.SetActive(true);

            if (t < 5f)
            {
                // 00-05s: Shot 1 indoor tracking -> 2s Ximen crashes through 2F wooden window, fires sleeve dart, vaults out
                ActiveShotDescription = "片二_00_05_撞裂二楼木窗扬袖翻出";
                float k = Mathf.Clamp01(t / 5f);
                Vector3 bossPos = t < 2f
                    ? Vector3.Lerp(new Vector3(0f, 3.90f, 3.10f), new Vector3(0f, 3.90f, 1.90f), t / 2f)
                    : Vector3.Lerp(new Vector3(0f, 3.95f, 1.85f), new Vector3(0.35f, 2.35f, 0.95f), (t - 2f) / 3f);
                SetActor(refs.BossRoot, bossPos, Vector3.forward);
                SetActor(refs.HeroRoot, Vector3.Lerp(new Vector3(0f, 3.90f, 4.50f), new Vector3(0f, 3.90f, 2.45f), k), Vector3.back);
                SetCam(cam, Vector3.Lerp(new Vector3(1.25f, 5.35f, 5.15f), new Vector3(0.85f, 5.30f, 2.25f), k), bossPos + Vector3.up * 1.1f, 58f);
            }
            else if (t < 10f)
            {
                // 05-10s: Zero-black-screen eaves dive tracking -> crashes +2.1m bamboo awning & +1.8m outer stair -> 9s rolls onto street
                ActiveShotDescription = "片二_05_10_穿檐俯冲砸塌雨棚落街";
                float k = Mathf.Clamp01((t - 5f) / 4f);
                Vector3 bossPos = t < 9f
                    ? Vector3.Lerp(new Vector3(0.45f, 2.10f, 0.95f), ShizilouQuestState.P2BossStart, k)
                    : ShizilouQuestState.P2BossStart;
                SetActor(refs.BossRoot, bossPos, Vector3.forward);
                SetActor(refs.HeroRoot, new Vector3(0.15f, 3.90f, 2.10f), Vector3.back);

                Vector3 camPos = Vector3.Lerp(new Vector3(0.75f, 5.15f, 1.55f), new Vector3(2.45f, 2.65f, -1.85f), Mathf.Clamp01((t - 5f) / 5f));
                SetCam(cam, camPos, bossPos + Vector3.up * 0.95f, 60f);
            }
            else
            {
                // 10-15s: Shot 2 street low-angle -> 12s Wu Song vaults off outer beam onto stone street (y = 0.00m) -> push to over-shoulder lock-on
                ActiveShotDescription = "片二_10_15_武松踏外梯落街接越肩锁定";
                SetActor(refs.BossRoot, ShizilouQuestState.P2BossStart, Vector3.forward);
                Vector3 heroPos;
                if (t < 12f)
                {
                    float jumpK = (t - 10f) / 2f;
                    heroPos = Vector3.Lerp(new Vector3(1.15f, 2.40f, 1.05f), ShizilouQuestState.P2HeroStart, jumpK);
                }
                else
                {
                    heroPos = ShizilouQuestState.P2HeroStart;
                }
                SetActor(refs.HeroRoot, heroPos, Vector3.back);

                float pushK = Mathf.Clamp01((t - 12.5f) / 2.5f);
                Vector3 lowCam = new Vector3(2.15f, 1.05f, -3.45f);
                Vector3 lockCam = ShizilouQuestState.P2HeroStart + new Vector3(-0.68f, 2.15f, 3.25f);
                Vector3 lowLook = Vector3.Lerp(heroPos + Vector3.up * 1.2f, ShizilouQuestState.P2BossStart + Vector3.up * 1.0f, 0.45f);
                Vector3 lockLook = Vector3.Lerp(ShizilouQuestState.P2HeroStart + Vector3.up * 1.25f, ShizilouQuestState.P2BossStart + Vector3.up * 1.15f, 0.68f);
                SetCam(cam, Vector3.Lerp(lowCam, lockCam, pushK), Vector3.Lerp(lowLook, lockLook, pushK), Mathf.Lerp(55f, 60f, pushK));
            }
        }

        private void StageCutscene3BloodDebtPaid(ShizilouSceneRefs refs, float t)
        {
            Camera cam = refs.MainCamera;
            refs.BossRoot.gameObject.SetActive(true);
            SetActor(refs.BossRoot, ShizilouQuestState.Sz05BossFallen, Vector3.right);

            if (t < 6f)
            {
                // 00-06s: Silent street-level low shot — chipped twin blade, wind swaying 2F broken bamboo curtain & petition paper
                ActiveShotDescription = "片三_00_06_青石断刃与风吹残帘留白";
                SetActor(refs.HeroRoot, new Vector3(-0.45f, 0.00f, -2.20f), Vector3.back);
                SetCam(cam, new Vector3(1.15f, 0.48f, -5.20f), new Vector3(-0.25f, 1.45f, -0.50f), 50f);
            }
            else if (t < 12f)
            {
                // 06-12s: Wu Song close-up — 8s sheathes short blade, folds & pockets petition paper
                ActiveShotDescription = "片三_06_12_收刀归鞘揣回状纸";
                SetActor(refs.HeroRoot, new Vector3(-0.65f, 0.00f, -2.60f), new Vector3(0.4f, 0f, -1f));
                SetCam(cam, new Vector3(0.55f, 1.45f, -3.95f), new Vector3(-0.65f, 1.32f, -2.60f), 44f);
            }
            else if (t < 19f)
            {
                // 12-19s: Over-shoulder distant gaze toward Zishi Street bend & Wu house 2F old bamboo curtain ("哥，门不用留了。")
                ActiveShotDescription = "片三_12_19_偏肩远眺紫石街武家旧竹帘";
                Vector3 curtainPos = refs.WuHouseBambooCurtain != null
                    ? refs.WuHouseBambooCurtain.position
                    : new Vector3(11.8f, 4.45f, -12.6f);
                Vector3 gazeDir = (curtainPos - new Vector3(-0.85f, 0f, -3.10f));
                gazeDir.y = 0f;
                SetActor(refs.HeroRoot, new Vector3(-0.85f, 0.00f, -3.10f), gazeDir.normalized);
                SetCam(cam, new Vector3(-1.65f, 1.68f, -2.35f), curtainPos, 46f);
            }
            else if (t < 25f)
            {
                // 19-25s: 3 county bailiffs carrying wooden cangue halt 3 steps away at SZ05
                ActiveShotDescription = "片三_19_25_差役捧枷驻足十字街口";
                SetActor(refs.HeroRoot, new Vector3(-2.45f, 0.00f, -4.85f), Vector3.left);
                SetCam(cam, new Vector3(-1.20f, 1.72f, -7.25f), new Vector3(-5.50f, 1.25f, -6.10f), 50f);
            }
            else if (t < 30f)
            {
                // 25-30s: 26s Wu Song places officer waist badge on overturned bench & walks forward extending wrists
                ActiveShotDescription = "片三_25_30_卸都头腰牌迎上伸手";
                float k = Mathf.Clamp01((t - 26f) / 4f);
                Vector3 walkPos = Vector3.Lerp(new Vector3(-3.85f, 0.00f, -5.65f), ShizilouQuestState.Sz05HeroEnd, k);
                SetActor(refs.HeroRoot, walkPos, Vector3.left);
                SetCam(cam, new Vector3(-3.20f, 1.48f, -7.45f), new Vector3(-4.65f, 1.05f, -6.00f), 46f);
            }
            else
            {
                // 30-35s: Wooden cangue locks onto wrists -> crane up overlooking two-story Shizilou eaves -> chapter title card
                ActiveShotDescription = "片三_30_35_木枷落锁高机位收章";
                float k = Mathf.Clamp01((t - 30f) / 5f);
                SetActor(refs.HeroRoot, ShizilouQuestState.Sz05HeroEnd, Vector3.left);
                Vector3 startCam = new Vector3(-5.40f, 2.10f, -8.20f);
                Vector3 highCam = new Vector3(-9.20f, 8.80f, -12.80f);
                Vector3 startLook = ShizilouQuestState.Sz05HeroEnd + Vector3.up * 1.15f;
                Vector3 highLook = new Vector3(-1.20f, 2.80f, 0.50f);
                SetCam(cam, Vector3.Lerp(startCam, highCam, k), Vector3.Lerp(startLook, highLook, k), Mathf.Lerp(48f, 54f, k));
            }
        }

        private static void SetActor(Transform actor, Vector3 pos, Vector3 forward)
        {
            if (actor == null) return;
            actor.position = pos;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f)
                actor.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
        }

        private static void SetCam(Camera cam, Vector3 pos, Vector3 lookAt, float fov)
        {
            cam.transform.position = pos;
            cam.fieldOfView = fov;
            Vector3 dir = lookAt - pos;
            if (dir.sqrMagnitude > 0.0001f)
                cam.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
    }
}

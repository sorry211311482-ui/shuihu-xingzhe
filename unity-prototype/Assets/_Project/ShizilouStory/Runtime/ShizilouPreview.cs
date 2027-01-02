using System;
using UnityEngine;
using Xingzhe.Progression;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Xingzhe.ShizilouStory
{
    public struct ShizilouInput
    {
        public Vector2 Move;
        public bool RunHeld;
        public bool InteractPressed;
        public bool InteractHeld;
        public bool AttackPressed;
        public bool AttackHeld;
        public bool SwitchWeaponPressed;
        public bool ParryPressed;
        public bool ParryHeld;
        public bool DodgePressed;
        public bool DrinkPressed;
        public bool FinisherPressed;
        public bool SkipOrRetryPressed;
        public bool SkipOrRetryHeld;
        public bool TogglePreviewCakeReloadPressed;
    }

    /// <summary>
    /// Top-level runtime driver &amp; standalone preview orchestrator for Chapter 2 《狮子楼 · 血债还》.
    /// Connects ShizilouSession, ShizilouCutscenePlayer, IShizilouCombatBridge (defaulting to ShizilouGrayboxCombat),
    /// ShizilouWorld, ShizilouHud, and isolated ShizilouSave.
    /// </summary>
    public sealed class ShizilouPreview : MonoBehaviour
    {
        public const string StreetAssetPath = "Assets/_Project/Models/Yanggu/Street.fbx";
        public const string WuSongAssetPath = "Assets/_Project/Models/Yanggu/WuSong.fbx";
        public const string ShortDaoAssetPath = "Assets/_Project/Models/Yanggu/ShortDao.fbx";
        public const string BracerAssetPath = "Assets/_Project/Models/Yanggu/Bracer.fbx";
        public const string BowlAssetPath = "Assets/_Project/Models/Yanggu/Bowl0.fbx";

        ShizilouData data;
        ShizilouSave save;
        PlayerSaveData progression;
        ShizilouOptionalAssets cachedAssets;

        ShizilouWorld world;
        ShizilouHud hud;
        ShizilouSession session;
        ShizilouCutscenePlayer cutscenePlayer;
        IShizilouCombatBridge combatBridge;
        ShizilouGrayboxCombat builtInCombat;

        Vector3 heroPosition;
        bool lastSkipHeld;
        bool lastInteractHeld;
        bool lastAttackHeld;

        public ShizilouData Data => data;
        public ShizilouSession Session => session;
        public ShizilouWorld World => world;
        public ShizilouHud Hud => hud;
        public ShizilouCutscenePlayer CutscenePlayer => cutscenePlayer;
        public IShizilouCombatBridge CombatBridge => combatBridge;
        public ShizilouGrayboxCombat BuiltInCombat => builtInCombat;
        public Camera PreviewCamera => world?.Camera;
        public Vector3 HeroPosition => heroPosition;
        public string ShownSubtitle => hud?.RenderedSubtitle ?? string.Empty;
        public string ShownObjective => hud?.RenderedObjective ?? string.Empty;
        public string ShownTitleCard => hud?.RenderedTitleCard ?? string.Empty;
        public ShizilouEventOutcome LastInteraction { get; private set; }

        /// <summary>
        /// Initializes standalone preview_default mode (zero formal save reads or writes).
        /// </summary>
        public void InitializePreview(bool cakeDelivered = true, ShizilouOptionalAssets optionalAssets = default,
            IShizilouCombatBridge customCombatBridge = null)
        {
            EnsureWorldAndHud(optionalAssets);
            save = null;
            progression = null;
            var newSession = ShizilouSession.CreatePreviewDefault(data, cakeDelivered);
            BindSession(newSession, customCombatBridge);
        }

        /// <summary>
        /// Initializes formal mainline mode (reads/writes isolated ShizilouSave file).
        /// </summary>
        public void InitializeMainline(
            string formalSavePath,
            bool hasLionTowerLead = true,
            bool cakeDelivered = false,
            PlayerSaveData initialProgression = null,
            ShizilouOptionalAssets optionalAssets = default,
            IShizilouCombatBridge customCombatBridge = null)
        {
            EnsureWorldAndHud(optionalAssets);
            save = new ShizilouSave(formalSavePath);
            if (!save.TryLoadFormal(data, out var loadedSession, out var loadedProgression, out _))
            {
                progression = initialProgression ?? new PlayerSaveData();
                loadedSession = ShizilouSession.CreateMainline(data, hasLionTowerLead, cakeDelivered, progression);
            }
            else
            {
                progression = loadedProgression;
            }
            BindSession(loadedSession, customCombatBridge);
        }

        public void SetCombatBridge(IShizilouCombatBridge nextBridge)
        {
            if (combatBridge != null)
                UnwireCombatBridge(combatBridge);

            builtInCombat = nextBridge as ShizilouGrayboxCombat;
            if (nextBridge == null)
            {
                builtInCombat = new ShizilouGrayboxCombat();
                combatBridge = builtInCombat;
            }
            else
            {
                combatBridge = nextBridge;
            }
            WireCombatBridge(combatBridge);
        }

        void EnsureWorldAndHud(ShizilouOptionalAssets optionalAssets)
        {
            cachedAssets = optionalAssets;
            if (data == null)
                data = ShizilouData.Load();
            if (world == null)
                world = new ShizilouWorld(transform, optionalAssets);
            if (hud == null)
                hud = new ShizilouHud(transform, world.Camera);
        }

        void BindSession(ShizilouSession nextSession, IShizilouCombatBridge customBridge)
        {
            session = nextSession;
            cutscenePlayer = new ShizilouCutscenePlayer(session, world);
            cutscenePlayer.CutsceneCompleted += OnCutsceneCompleted;
            SetCombatBridge(customBridge);

            lastSkipHeld = lastInteractHeld = lastAttackHeld = false;
            LastInteraction = default;

            // Place player according to restored checkpoint or fresh SZ01 crossroad start
            if (session.HasFlag("flag.cutscene_ending_done"))
            {
                heroPosition = ShizilouMap.HeroCangueEndPos;
                world.ApplySessionState(session, builtInCombat);
            }
            else if (session.HasCheckpoint(ShizilouData.CheckpointStreetId))
            {
                world.ApplySessionState(session, builtInCombat);
                StartPhase2Duel(isRetry: false);
            }
            else if (session.HasCheckpoint(ShizilouData.Checkpoint2FId))
            {
                world.ApplySessionState(session, builtInCombat);
                StartPhase1Duel();
            }
            else
            {
                heroPosition = ShizilouMap.SpawnCrossroad;
                session.VisitSpot(ShizilouMap.SpotCrossroad);
                world.ApplySessionState(session, builtInCombat);
                world.TrackExploration(heroPosition, Vector3.zero, 0f, snapCamera: true);
            }

            hud.Render(session, cutscenePlayer, combatBridge);
        }

        void WireCombatBridge(IShizilouCombatBridge bridge)
        {
            bridge.Phase1BreakWindowThresholdReached += OnPhase1BreakThresholdReached;
            bridge.Phase2FinisherVictoryConfirmed += OnPhase2FinisherConfirmed;
            bridge.DangerOrFinisherSilenceChanged += OnDangerSilenceChanged;
            bridge.ParryIronElbowCounterLanded += OnParryIronElbowLanded;
            bridge.ScreenOrSideTableSmashed += OnScreenOrTableSmashed;
            bridge.HiddenDartEvadedOrDeflected += OnHiddenDartEvaded;
            bridge.StreetDartVolleyTriggered += OnStreetDartVolley;
        }

        void UnwireCombatBridge(IShizilouCombatBridge bridge)
        {
            bridge.Phase1BreakWindowThresholdReached -= OnPhase1BreakThresholdReached;
            bridge.Phase2FinisherVictoryConfirmed -= OnPhase2FinisherConfirmed;
            bridge.DangerOrFinisherSilenceChanged -= OnDangerSilenceChanged;
            bridge.ParryIronElbowCounterLanded -= OnParryIronElbowLanded;
            bridge.ScreenOrSideTableSmashed -= OnScreenOrTableSmashed;
            bridge.HiddenDartEvadedOrDeflected -= OnHiddenDartEvaded;
            bridge.StreetDartVolleyTriggered -= OnStreetDartVolley;
        }

        void Update() => Process(ReadHardwareInput(), Time.unscaledDeltaTime);

        public void Process(ShizilouInput input, float deltaTime)
        {
            if (world == null || session == null) return;

            float rawDt = Mathf.Max(0f, deltaTime);
            float dt = Mathf.Min(rawDt, 0.10f);

            // Live F2 toggle in preview_default mode to switch delivered/undelivered cake branch cleanly
            if (input.TogglePreviewCakeReloadPressed && session.EntryMode == ShizilouEntryMode.PreviewDefault && !cutscenePlayer.IsPlaying)
            {
                bool nextCake = !session.IsTrue("fact.cake_delivered");
                InitializePreview(nextCake, cachedAssets);
                return;
            }

            bool skipHeld = input.SkipOrRetryHeld || input.SkipOrRetryPressed;
            bool interactHeld = input.InteractHeld || input.InteractPressed;
            bool attackHeld = input.AttackHeld || input.AttackPressed;
            lastSkipHeld = skipHeld;
            lastInteractHeld = interactHeld;
            lastAttackHeld = attackHeld;

            // 1. Real-time Cutscene Playback & Atomic Enter/Start Skip
            if (cutscenePlayer.IsPlaying)
            {
                bool completed = cutscenePlayer.Step(rawDt, input.SkipOrRetryPressed, skipHeld);
                if (completed && (skipHeld || interactHeld || attackHeld))
                {
                    session.ArmInputReleaseDebounce();
                }
                hud.Render(session, cutscenePlayer, combatBridge);
                return;
            }

            // 2. Dual-key release debounce guard: require BOTH Skip/Enter AND Interact/Attack keys released before accepting action inputs
            if (session.AwaitInputRelease)
            {
                if (!skipHeld && !interactHeld && !attackHeld)
                {
                    session.NotifyActionKeysReleased();
                }
                else
                {
                    input.InteractPressed = false;
                    input.AttackPressed = false;
                    input.ParryPressed = false;
                    input.ParryHeld = false;
                    input.DodgePressed = false;
                    input.SwitchWeaponPressed = false;
                    input.DrinkPressed = false;
                    input.FinisherPressed = false;
                    input.SkipOrRetryPressed = false;
                }
            }

            session.AdvanceSubtitles(rawDt);

            // 3. Combat Phases (SZ03 2F Parlor & SZ04 1F Street Arena)
            if (combatBridge.Stage == ShizilouCombatStage.Defeated)
            {
                if (input.SkipOrRetryPressed)
                {
                    string cpId = session.RetryLatestCheckpoint();
                    if (skipHeld || interactHeld || attackHeld)
                        session.ArmInputReleaseDebounce();
                    world.ApplySessionState(session, builtInCombat);
                    if (cpId == ShizilouData.CheckpointStreetId)
                        StartPhase2Duel(isRetry: true);
                    else
                        StartPhase1Duel();
                }
                hud.Render(session, cutscenePlayer, combatBridge);
                return;
            }

            if (combatBridge.Stage == ShizilouCombatStage.Phase1UpperFloor ||
                combatBridge.Stage == ShizilouCombatStage.Phase2Street ||
                combatBridge.Stage == ShizilouCombatStage.FinisherWindow)
            {
                var combatIn = new ShizilouCombatInput
                {
                    Move = input.Move,
                    AttackPressed = input.AttackPressed,
                    SwitchWeaponPressed = input.SwitchWeaponPressed,
                    ParryPressed = input.ParryPressed,
                    ParryHeld = input.ParryHeld,
                    DodgePressed = input.DodgePressed,
                    DrinkPressed = input.DrinkPressed,
                    FinisherPressed = input.FinisherPressed,
                    PickPropPressed = input.InteractPressed
                };
                combatBridge.TickCombat(in combatIn, dt);

                // Combat tick may have triggered Cutscene 2 (《破窗》) or Cutscene 3 (《血债还》)
                if (!cutscenePlayer.IsPlaying &&
                    (combatBridge.Stage == ShizilouCombatStage.Phase1UpperFloor ||
                     combatBridge.Stage == ShizilouCombatStage.Phase2Street ||
                     combatBridge.Stage == ShizilouCombatStage.FinisherWindow ||
                     combatBridge.Stage == ShizilouCombatStage.Defeated))
                {
                    var snap = combatBridge.GetSnapshot();
                    heroPosition = snap.HeroPosition;
                    world.ApplySessionState(session, builtInCombat);
                    world.TrackCombat(in snap, dt, snapCamera: false);
                }

                hud.Render(session, cutscenePlayer, combatBridge);
                return;
            }

            // 4. Post-Ending Chapter Closed State (SZ05)
            if (session.HasFlag("flag.cutscene_ending_done"))
            {
                world.TickAmbientMicroDynamics(dt);
                hud.Render(session, cutscenePlayer, combatBridge);
                return;
            }

            // 5. Free Exploration & Stair Climb (SZ01, SZ01A, SZ01B, SZ02 -> Cutscene 1 《临街那桌》)
            StepExploration(in input, dt);
            hud.Render(session, cutscenePlayer, combatBridge);
        }

        void StepExploration(in ShizilouInput input, float dt)
        {
            Vector3 before = heroPosition;
            float speed = input.RunHeld ? 5.8f : 3.8f;
            Vector2 step = Vector2.ClampMagnitude(input.Move, 1f) * (speed * dt);

            Vector2 planar = new Vector2(heroPosition.x, heroPosition.z);
            Vector2 tryX = new Vector2(planar.x + step.x, planar.y);
            if (ShizilouMap.CanWalkExploration(tryX, session.UpperFloorLocked))
                planar = tryX;

            Vector2 tryZ = new Vector2(planar.x, planar.y + step.y);
            if (ShizilouMap.CanWalkExploration(tryZ, session.UpperFloorLocked))
                planar = tryZ;

            float newY = ShizilouMap.SampleExplorationHeight(planar, session.UpperFloorLocked);
            heroPosition = new Vector3(planar.x, newY, planar.y);

            string resolvedSpot = ShizilouMap.ResolveExplorationSpot(heroPosition, session.UpperFloorLocked);
            session.VisitSpot(resolvedSpot);

            // Mid-stair overheard Ximen Qing banquet laughter
            if (session.CurrentSpot == ShizilouMap.SpotLobbyStairs &&
                ShizilouMap.IsOnStairRamp(heroPosition) &&
                heroPosition.z >= ShizilouMap.StairMidZ &&
                !session.HasFlag("flag.stairs_overheard"))
            {
                session.NotifyClimbMidStairs();
            }

            // Crossing 2F stair threshold immediately silences stair subtitles and triggers Cutscene 1 《临街那桌》 (30s)
            if (session.CurrentSpot == ShizilouMap.SpotLobbyStairs &&
                ShizilouMap.IsOnStairRamp(heroPosition) &&
                heroPosition.z >= ShizilouMap.StairCutsceneTriggerZ &&
                !session.HasFlag("flag.cutscene_table_done"))
            {
                var outcome = session.FireEvent("event.sz02_trigger_cutscene_table", "cutscene", commitCutsceneImmediately: false);
                if (outcome.Accepted && !string.IsNullOrEmpty(outcome.TriggeredCutsceneId))
                {
                    cutscenePlayer.Begin(outcome.EventId, outcome.TriggeredCutsceneId, lastSkipHeld);
                    return;
                }
            }

            LastInteraction = default;
            if (input.InteractPressed)
            {
                LastInteraction = session.InteractCurrentSpot();
                if (LastInteraction.NeedsSave)
                    PersistIfFormal();
            }

            world.ApplySessionState(session, builtInCombat);
            Vector3 velocity = dt > 0.0001f ? (heroPosition - before) / dt : Vector3.zero;
            world.TrackExploration(heroPosition, velocity, dt, snapCamera: false);
        }

        void OnCutsceneCompleted(string cutsceneId, bool skipped)
        {
            PersistIfFormal();

            if (cutsceneId == ShizilouData.CutsceneWindowTableId)
            {
                StartPhase1Duel();
            }
            else if (cutsceneId == ShizilouData.CutsceneBreakWindowId)
            {
                StartPhase2Duel(isRetry: false);
            }
            else if (cutsceneId == ShizilouData.CutsceneBloodDebtPaidId)
            {
                heroPosition = ShizilouMap.HeroCangueEndPos;
                world.ApplySessionState(session, builtInCombat);
            }
        }

        void StartPhase1Duel()
        {
            heroPosition = ShizilouMap.Hero2FDuelStart;
            combatBridge.EnterPhase1(
                ShizilouMap.Hero2FDuelStart,
                ShizilouMap.Boss2FDuelStart,
                session.Loadout.gourd_capacity,
                session.Loadout.gourd_heal_per_sip,
                restoreProps: true);
            session.NotifyCombatStarted();
            var snap = combatBridge.GetSnapshot();
            world.ApplySessionState(session, builtInCombat);
            world.TrackCombat(in snap, 0f, snapCamera: true);
        }

        void StartPhase2Duel(bool isRetry)
        {
            heroPosition = ShizilouMap.HeroStreetDuelStart;
            combatBridge.EnterPhase2(
                ShizilouMap.HeroStreetDuelStart,
                ShizilouMap.BossStreetDuelStart,
                minGuaranteedSips: 3);
            if (!isRetry)
                session.NotifyCombatStarted();
            var snap = combatBridge.GetSnapshot();
            world.ApplySessionState(session, builtInCombat);
            world.TrackCombat(in snap, 0f, snapCamera: true);
        }

        void OnPhase1BreakThresholdReached()
        {
            session.SetDangerOrFinisherActive(false);
            var outcome = session.FireEvent("event.sz03_p1_break_threshold", "cutscene", commitCutsceneImmediately: false);
            if (outcome.Accepted && !string.IsNullOrEmpty(outcome.TriggeredCutsceneId))
            {
                cutscenePlayer.Begin(outcome.EventId, outcome.TriggeredCutsceneId, lastSkipHeld);
            }
        }

        void OnPhase2FinisherConfirmed()
        {
            session.SetDangerOrFinisherActive(false);
            var fin = session.FireEvent("event.sz04_finisher_confirm", "finisher");
            if (!fin.Accepted) return;

            var endCut = session.FireEvent("event.sz05_cangue_handoff", "cutscene", commitCutsceneImmediately: false);
            if (endCut.Accepted && !string.IsNullOrEmpty(endCut.TriggeredCutsceneId))
            {
                combatBridge.SuspendForCutscene();
                cutscenePlayer.Begin(endCut.EventId, endCut.TriggeredCutsceneId, lastSkipHeld);
            }
        }

        void OnDangerSilenceChanged(bool active) => session.SetDangerOrFinisherActive(active);
        void OnParryIronElbowLanded() => session.NotifyCombatSignal("parry_iron_elbow");
        void OnScreenOrTableSmashed()
        {
            session.NotifyCombatSignal("prop_screen_smashed");
            world?.ApplySessionState(session, builtInCombat);
        }
        void OnHiddenDartEvaded() => session.NotifyCombatSignal("evade_or_deflect_dart");
        void OnStreetDartVolley() => session.NotifyCombatSignal("ximen_dart_volley");

        void PersistIfFormal()
        {
            if (save == null || session == null || session.IsolatesFormalSave)
                return;
            save.TryWriteFormal(session, progression);
        }

        static ShizilouInput ReadHardwareInput()
        {
            var result = new ShizilouInput();
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            if (kb != null)
            {
                result.Move = new Vector2(
                    (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f),
                    (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f));
                result.RunHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                result.InteractPressed = kb.eKey.wasPressedThisFrame;
                result.InteractHeld = kb.eKey.isPressed;
                result.SwitchWeaponPressed = kb.cKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame;
                result.ParryPressed = kb.fKey.wasPressedThisFrame;
                result.ParryHeld = kb.fKey.isPressed;
                result.DodgePressed = kb.spaceKey.wasPressedThisFrame;
                result.DrinkPressed = kb.qKey.wasPressedThisFrame || kb.hKey.wasPressedThisFrame;
                result.FinisherPressed = kb.rKey.wasPressedThisFrame;
                result.SkipOrRetryPressed = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                result.SkipOrRetryHeld = kb.enterKey.isPressed || kb.numpadEnterKey.isPressed;
                result.TogglePreviewCakeReloadPressed = kb.f2Key.wasPressedThisFrame;
            }
            if (mouse != null)
            {
                result.AttackPressed |= mouse.leftButton.wasPressedThisFrame;
                result.AttackHeld |= mouse.leftButton.isPressed;
                result.ParryPressed |= mouse.rightButton.wasPressedThisFrame;
                result.ParryHeld |= mouse.rightButton.isPressed;
                result.FinisherPressed |= mouse.middleButton.wasPressedThisFrame;
            }
            if (pad != null)
            {
                if (pad.leftStick.ReadValue().sqrMagnitude > result.Move.sqrMagnitude)
                    result.Move = pad.leftStick.ReadValue();
                result.InteractPressed |= pad.buttonSouth.wasPressedThisFrame;
                result.InteractHeld |= pad.buttonSouth.isPressed;
                result.AttackPressed |= pad.buttonWest.wasPressedThisFrame;
                result.AttackHeld |= pad.buttonWest.isPressed;
                result.DodgePressed |= pad.buttonEast.wasPressedThisFrame;
                result.SwitchWeaponPressed |= pad.dpad.right.wasPressedThisFrame;
                result.ParryPressed |= pad.leftShoulder.wasPressedThisFrame;
                result.ParryHeld |= pad.leftShoulder.isPressed;
                result.FinisherPressed |= pad.rightTrigger.wasPressedThisFrame;
                result.DrinkPressed |= pad.dpad.up.wasPressedThisFrame;
                result.SkipOrRetryPressed |= pad.startButton.wasPressedThisFrame;
                result.SkipOrRetryHeld |= pad.startButton.isPressed;
            }
            if (kb != null || mouse != null || pad != null)
                return result;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            result.Move = new Vector2(
                (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f),
                (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f));
            result.RunHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            result.InteractPressed = Input.GetKeyDown(KeyCode.E);
            result.InteractHeld = Input.GetKey(KeyCode.E);
            result.AttackPressed = Input.GetMouseButtonDown(0);
            result.AttackHeld = Input.GetMouseButton(0);
            result.SwitchWeaponPressed = Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.Tab);
            result.ParryPressed = Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.F);
            result.ParryHeld = Input.GetMouseButton(1) || Input.GetKey(KeyCode.F);
            result.DodgePressed = Input.GetKeyDown(KeyCode.Space);
            result.DrinkPressed = Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.H);
            result.FinisherPressed = Input.GetKeyDown(KeyCode.R) || Input.GetMouseButtonDown(2);
            result.SkipOrRetryPressed = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            result.SkipOrRetryHeld = Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter);
            result.TogglePreviewCakeReloadPressed = Input.GetKeyDown(KeyCode.F2);
#endif
            return result;
        }

        void OnDestroy()
        {
            if (combatBridge != null)
                UnwireCombatBridge(combatBridge);
            if (cutscenePlayer != null)
                cutscenePlayer.CutsceneCompleted -= OnCutsceneCompleted;
            world?.Dispose();
            hud?.Dispose();
        }
    }
}

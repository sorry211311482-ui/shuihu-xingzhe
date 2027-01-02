using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Xingzhe.Shizilou
{
    /// <summary>
    /// Top-level Unity runtime MonoBehaviour for Chapter 2 "狮子楼 · 血债还".
    /// Connects the deterministic 60Hz combat & quest simulation with the two-story greybox world,
    /// real-time 24fps cutscene camera director, uGUI HUD, dual input backends, and formal/preview save bridge.
    /// </summary>
    public sealed class ShizilouDuelController : MonoBehaviour
    {
        [SerializeField] private ShizilouLaunchMode configuredLaunchMode = ShizilouLaunchMode.Adaptive;
        [SerializeField] private bool previewCakeDelivered = true;
        [SerializeField] private ShizilouSceneRefs sceneRefs;

        private ShizilouCatalog _catalog;
        private ShizilouSaveBridge _saveBridge;
        private ShizilouWorldBuilder _worldBuilder;
        private ShizilouCutsceneDirector _cutsceneDirector;
        private ShizilouHud _hud;
        private ShizilouClearPersistResult? _lastClearResult;
        private float _accumulator;
        private int _savedCheckpointCount;
        private bool _persistedChapterClear;
        private bool _initialized;

        public ShizilouLaunchMode ConfiguredLaunchMode => configuredLaunchMode;
        public ShizilouLaunchMode EffectiveLaunchMode { get; private set; }
        public ShizilouCatalog Catalog => _catalog;
        public ShizilouQuestState Quest => Simulation?.Quest;
        public ShizilouCombatSimulation Simulation { get; private set; }
        public ShizilouSceneRefs SceneRefs => sceneRefs;
        public ShizilouCutsceneDirector CutsceneDirector => _cutsceneDirector;
        public ShizilouHud Hud => _hud;
        public ShizilouClearPersistResult? LastClearPersistResult => _lastClearResult;

        /// <summary>
        /// Pre-builds the two-story Shizilou greybox scene in Edit Mode so designers see the full architecture
        /// before pressing Play, and serializes configuration & scene references onto this component.
        /// </summary>
        public ShizilouSceneRefs ConfigureAndBuildGreyboxForScene(ShizilouLaunchMode mode, bool cakeDeliveredInPreview = true)
        {
            configuredLaunchMode = mode;
            previewCakeDelivered = cakeDeliveredInPreview;
            _worldBuilder = new ShizilouWorldBuilder();
            sceneRefs = _worldBuilder.BuildOrBind(transform, sceneRefs);
            return sceneRefs;
        }

        private void Start()
        {
            if (!_initialized)
                Initialize();
        }

        public void Initialize(
            ShizilouLaunchMode? modeOverride = null,
            IShizilouSaveStore customSaveStore = null,
            bool? cakeDeliveredOverride = null)
        {
            if (modeOverride.HasValue)
                configuredLaunchMode = modeOverride.Value;
            if (cakeDeliveredOverride.HasValue)
                previewCakeDelivered = cakeDeliveredOverride.Value;

            _catalog = ShizilouCatalog.LoadDefault();
            _saveBridge = new ShizilouSaveBridge(customSaveStore);

            EffectiveLaunchMode = ResolveEffectiveLaunchMode(configuredLaunchMode, _saveBridge);

            var facts = new Dictionary<string, bool>(StringComparer.Ordinal);
            ShizilouResolvedLoadout loadout;
            ShizilouFormalSavePayload restoredFormal = null;

            switch (EffectiveLaunchMode)
            {
                case ShizilouLaunchMode.PreviewDefault:
                    facts["fact.preview_default"] = true;
                    facts["fact.lion_tower_lead"] = false;
                    facts["fact.cake_delivered"] = cakeDeliveredOverride ?? previewCakeDelivered;
                    facts["fact.practice_replay"] = false;
                    loadout = ShizilouSaveBridge.CreatePreviewDefaultLoadout(_catalog);
                    break;

                case ShizilouLaunchMode.PracticeReplay:
                    facts["fact.preview_default"] = false;
                    facts["fact.lion_tower_lead"] = true;
                    facts["fact.cake_delivered"] = cakeDeliveredOverride ?? _saveBridge.ReadUpstreamCakeDelivered();
                    facts["fact.practice_replay"] = true;
                    loadout = ShizilouSaveBridge.CreatePreviewDefaultLoadout(_catalog);
                    break;

                default: // Mainline
                    bool hasLead = _saveBridge.HasUpstreamLionTowerLead();
                    facts["fact.preview_default"] = false;
                    facts["fact.lion_tower_lead"] = hasLead;
                    facts["fact.cake_delivered"] = _saveBridge.ReadUpstreamCakeDelivered(cakeDeliveredOverride);
                    facts["fact.practice_replay"] = false;
                    loadout = _saveBridge.ReadMainlineLoadout();
                    restoredFormal = _saveBridge.ReadFormalPayload();
                    break;
            }

            var quest = new ShizilouQuestState(_catalog, facts, loadout, restoredFormal);
            Simulation = new ShizilouCombatSimulation(quest);
            _savedCheckpointCount = quest.Checkpoints.Count;
            _persistedChapterClear = quest.HasFlag("flag.cutscene_ending_done");
            _lastClearResult = null;
            _accumulator = 0f;

            if (_worldBuilder == null)
                _worldBuilder = new ShizilouWorldBuilder();
            sceneRefs = _worldBuilder.BuildOrBind(transform, sceneRefs);

            if (_cutsceneDirector == null)
                _cutsceneDirector = new ShizilouCutsceneDirector();

            _hud?.Dispose();
            _hud = new ShizilouHud(
                transform,
                sceneRefs.MainCamera,
                onJumpCheckpointA: () => JumpToCheckpoint("checkpoint.shizilou_2f"),
                onJumpCheckpointB: () => JumpToCheckpoint("checkpoint.shizilou_street"));

            _initialized = true;
            RefreshPresentation(0f);
        }

        private static ShizilouLaunchMode ResolveEffectiveLaunchMode(ShizilouLaunchMode requested, ShizilouSaveBridge bridge)
        {
            if (requested != ShizilouLaunchMode.Adaptive)
                return requested;
            return bridge.HasUpstreamLionTowerLead()
                ? ShizilouLaunchMode.Mainline
                : ShizilouLaunchMode.PreviewDefault;
        }

        private void Update()
        {
            if (!_initialized) return;

            if (WasCheckpointAJumpPressed())
            {
                JumpToCheckpoint("checkpoint.shizilou_2f");
                return;
            }
            if (WasCheckpointBJumpPressed())
            {
                JumpToCheckpoint("checkpoint.shizilou_street");
                return;
            }

            ShizilouInputFrame frameInput = ReadHardwareInput();
            StepRealtime(frameInput, Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        }

        public void JumpToCheckpoint(string checkpointId)
        {
            if (!_initialized) Initialize();
            _persistedChapterClear = false;
            _lastClearResult = null;
            Simulation.JumpToCheckpoint(checkpointId);
            _savedCheckpointCount = Quest.Checkpoints.Count;
            RefreshPresentation(0f);
        }

        public void StepRealtime(ShizilouInputFrame input, float deltaSeconds)
        {
            if (!_initialized) Initialize();

            _accumulator += Mathf.Max(0f, deltaSeconds);
            bool consumedEdges = false;
            int safetySteps = 0;

            while (_accumulator >= ShizilouCombatSimulation.TickDt && safetySteps < 12)
            {
                ShizilouInputFrame subInput = consumedEdges ? StripPressedEdges(input) : input;
                Simulation.Tick60Hz(subInput);
                CheckAndPersistFormalMilestones();
                consumedEdges = true;
                _accumulator -= ShizilouCombatSimulation.TickDt;
                safetySteps++;
            }

            RefreshPresentation(deltaSeconds);
        }

        public void StepTicks(int ticks, ShizilouInputFrame input = default)
        {
            if (!_initialized) Initialize();
            for (int i = 0; i < ticks; i++)
            {
                ShizilouInputFrame stepInput = i == 0 ? input : StripPressedEdges(input);
                Simulation.Tick60Hz(stepInput);
                CheckAndPersistFormalMilestones();
            }
            RefreshPresentation(ticks * ShizilouCombatSimulation.TickDt);
        }

        private void CheckAndPersistFormalMilestones()
        {
            if (Quest == null || Quest.IsolatesFormalSave)
                return;

            if (Quest.Checkpoints.Count != _savedCheckpointCount)
            {
                _savedCheckpointCount = Quest.Checkpoints.Count;
                _saveBridge.SaveFormalCheckpoint(Quest);
            }

            if (!_persistedChapterClear && Quest.HasFlag("flag.cutscene_ending_done"))
            {
                _persistedChapterClear = true;
                _lastClearResult = _saveBridge.PersistChapterClear(Quest);
            }
        }

        private void RefreshPresentation(float dt)
        {
            _worldBuilder?.SyncVisualState(sceneRefs, Simulation, dt);
            _cutsceneDirector?.UpdateCameraAndStaging(sceneRefs, Simulation, dt);
            _hud?.Render(Simulation, EffectiveLaunchMode, _lastClearResult);
        }

        private static ShizilouInputFrame StripPressedEdges(ShizilouInputFrame src)
        {
            src.LightAttackPressed = false;
            src.GuardPressed = false;
            src.DodgePressed = false;
            src.SwitchWeaponPressed = false;
            src.DrinkPressed = false;
            src.InteractPressed = false;
            src.FinisherPressed = false;
            src.SkipOrRetryPressed = false;
            return src;
        }

        private static bool WasCheckpointAJumpPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f5Key.wasPressedThisFrame)
                return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F5))
                return true;
#endif
            return false;
        }

        private static bool WasCheckpointBJumpPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f6Key.wasPressedThisFrame)
                return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F6))
                return true;
#endif
            return false;
        }

        public static ShizilouInputFrame ReadHardwareInput()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            Gamepad pad = Gamepad.current;
            if (kb != null || pad != null)
            {
                Vector2 move = Vector2.zero;
                if (kb != null)
                {
                    move.x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                    move.y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                }
                if (pad != null && move.sqrMagnitude < 0.01f)
                    move = pad.leftStick.ReadValue();

                bool lmbPressed = (mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                                  (kb != null && kb.jKey.wasPressedThisFrame) ||
                                  (pad != null && pad.buttonWest.wasPressedThisFrame);
                bool lmbHeld = (mouse != null && mouse.leftButton.isPressed) ||
                               (kb != null && kb.jKey.isPressed) ||
                               (pad != null && pad.buttonWest.isPressed);

                bool guardPressed = (mouse != null && mouse.rightButton.wasPressedThisFrame) ||
                                    (kb != null && kb.fKey.wasPressedThisFrame) ||
                                    (pad != null && pad.leftShoulder.wasPressedThisFrame);
                bool guardHeld = (mouse != null && mouse.rightButton.isPressed) ||
                                 (kb != null && kb.fKey.isPressed) ||
                                 (pad != null && pad.leftShoulder.isPressed);

                bool finisherPressed = (kb != null && kb.rKey.wasPressedThisFrame) ||
                                       (mouse != null && mouse.middleButton.wasPressedThisFrame) ||
                                       (pad != null && pad.rightTrigger.wasPressedThisFrame);
                bool finisherHeld = (kb != null && kb.rKey.isPressed) ||
                                    (mouse != null && mouse.middleButton.isPressed) ||
                                    (pad != null && pad.rightTrigger.isPressed);

                bool skipPressed = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) ||
                                   (pad != null && pad.startButton.wasPressedThisFrame);
                bool skipHeld = (kb != null && (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed)) ||
                                (pad != null && pad.startButton.isPressed);

                return new ShizilouInputFrame
                {
                    Move = move,
                    RunHeld = (kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)) ||
                              (pad != null && pad.leftStickButton.isPressed),
                    LightAttackPressed = lmbPressed,
                    LightAttackHeld = lmbHeld,
                    GuardPressed = guardPressed,
                    GuardHeld = guardHeld,
                    DodgePressed = (kb != null && kb.spaceKey.wasPressedThisFrame) ||
                                   (pad != null && pad.buttonSouth.wasPressedThisFrame),
                    SwitchWeaponPressed = (kb != null && (kb.cKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)) ||
                                          (pad != null && pad.buttonNorth.wasPressedThisFrame),
                    DrinkPressed = (kb != null && kb.digit1Key.wasPressedThisFrame) ||
                                   (pad != null && pad.dpad.up.wasPressedThisFrame),
                    InteractPressed = (kb != null && kb.eKey.wasPressedThisFrame) ||
                                      (pad != null && pad.buttonEast.wasPressedThisFrame),
                    InteractHeld = (kb != null && kb.eKey.isPressed) ||
                                   (pad != null && pad.buttonEast.isPressed),
                    FinisherPressed = finisherPressed,
                    FinisherHeld = finisherHeld,
                    SkipOrRetryPressed = skipPressed,
                    SkipOrRetryHeld = skipHeld
                };
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            return new ShizilouInputFrame
            {
                Move = new Vector2(
                    (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f),
                    (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f)),
                RunHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
                LightAttackPressed = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J),
                LightAttackHeld = Input.GetMouseButton(0) || Input.GetKey(KeyCode.J),
                GuardPressed = Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.F),
                GuardHeld = Input.GetMouseButton(1) || Input.GetKey(KeyCode.F),
                DodgePressed = Input.GetKeyDown(KeyCode.Space),
                SwitchWeaponPressed = Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.Tab),
                DrinkPressed = Input.GetKeyDown(KeyCode.Alpha1),
                InteractPressed = Input.GetKeyDown(KeyCode.E),
                InteractHeld = Input.GetKey(KeyCode.E),
                FinisherPressed = Input.GetKeyDown(KeyCode.R) || Input.GetMouseButtonDown(2),
                FinisherHeld = Input.GetKey(KeyCode.R) || Input.GetMouseButton(2),
                SkipOrRetryPressed = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter),
                SkipOrRetryHeld = Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter)
            };
#else
            return default;
#endif
        }

        private void OnDestroy()
        {
            _hud?.Dispose();
            _worldBuilder?.Dispose();
        }
    }
}

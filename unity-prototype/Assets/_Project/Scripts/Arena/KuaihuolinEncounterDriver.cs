using System;
using UnityEngine;
using Xingzhe.Boss;
using Xingzhe.Combat;
using Xingzhe.Player;
using Xingzhe.Presentation;
using Xingzhe.Progression;
using Xingzhe.UI;
using Xingzhe.Weapons;

namespace Xingzhe.Arena
{
    /// <summary>Open the frame before the boss (-10), player (0) and hitbox samples (+100).</summary>
    [DefaultExecutionOrder(-20)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(JiangMenshenDriver), typeof(HitboxController))]
    public sealed class KuaihuolinEncounterDriver : MonoBehaviour
    {
        [SerializeField] private Transform[] _tables = Array.Empty<Transform>();
        [SerializeField] private Transform[] _brokenVats = Array.Empty<Transform>();
        [SerializeField] private Transform[] _guards = Array.Empty<Transform>();
        [SerializeField] private Transform[] _bowls = Array.Empty<Transform>();
        [SerializeField] private Transform[] _weapons = Array.Empty<Transform>();
        [SerializeField] private Transform _droppedStool = null;
        private const string SaveKey = "Xingzhe.Kuaihuolin.Progression.v1";
        private PlayerSaveData _save;
        [SerializeField] private bool _drunkSwayEnabled = true;
        [SerializeField] private bool _reducedMotion = false;
        private JiangMenshenDriver _boss;
        private PlayerCombatDriver _player;
        private CharacterController _motor;
        private HitboxController _playerBox;
        private HitboxController _bossBox;
        private float _strafe;
        private float _forward;
        private bool _restart;

        public KuaihuolinEncounter Encounter { get; private set; }
        public bool ReducedMotion => _reducedMotion;
        // A cue or RoundReset can arrive before LateUpdate publishes the dirty snapshot.
        public HudViewState Hud => CombatHudPresenter.Present(Encounter.Opening != null &&
            Encounter.Opening.Stage != OpeningStage.Boss ? Encounter.Opening.Capture() :
            CombatHudPresenter.Capture(Encounter.Player, Encounter.Boss), _drunkSwayEnabled, _reducedMotion);
        public event Action<HudViewState> HudChanged;

        private void Start()
        {
            _boss = GetComponent<JiangMenshenDriver>();
            _player = _boss.PlayerDriver;
            if (_player == null)
                throw new InvalidOperationException("Assign the player on JiangMenshenDriver.");
            _motor = _player.GetComponent<CharacterController>();
            _playerBox = _player.GetComponent<HitboxController>();
            _bossBox = _boss.GetComponent<HitboxController>();
            _playerBox.ResolveDuel = _bossBox.ResolveDuel = ResolveDuel;
            // Older scenes have no guard bindings and retain their direct duel entry point.
            if (_guards.Length == 2 && _guards[0] != null && _guards[1] != null)
                _save = PlayerSaveData.FromJson(PlayerPrefs.GetString(SaveKey, ""));
            Encounter = new KuaihuolinEncounter(_player.Machine, _boss.Machine, sceneDriven: true, save: _save);
            Encounter.Cues.Emitted += ApplyCue;
            Encounter.RoundReset += BindRound;
            Encounter.Finished += FinishRound;
            _player.SnapshotChanged += PublishHud;
            BindRound();
        }

        private void OnDestroy()
        {
            if (Encounter == null)
                return;
            Encounter.Cues.Emitted -= ApplyCue;
            Encounter.RoundReset -= BindRound;
            Encounter.Finished -= FinishRound;
            Encounter.Unsubscribe();
            if (_playerBox != null) _playerBox.ResolveDuel = null;
            if (_bossBox != null) _bossBox.ResolveDuel = null;
            if (_player != null)
                _player.SnapshotChanged -= PublishHud;
        }

        private void BindRound()
        {
            _restart = false;
            SetMovement(0f, 0f);
            Place(_player.transform, KuaihuolinLayout.PlayerSpawn, 0f);
            Place(_boss.transform, KuaihuolinLayout.BossSpawn, 180f);
            foreach (Transform table in _tables)
                if (table != null) table.gameObject.SetActive(true);
            foreach (Transform debris in _brokenVats)
                if (debris != null) debris.gameObject.SetActive(false);
            _player.BindRound(Encounter);
            _boss.BindRound(Encounter);
            if (Encounter.InOpening)
                Encounter.Player.ExecutionTarget = null;
            SyncChapter();
        }

        private static void Place(Transform actor, ArenaPoint point, float yaw)
        {
            CharacterController motor = actor.GetComponent<CharacterController>();
            bool enabled = motor != null && motor.enabled;
            if (enabled) motor.enabled = false;
            actor.position = new Vector3(point.X, 0f, point.Z);
            actor.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (enabled) motor.enabled = true;
        }

        private void ResolveDuel()
        {
            // Both hitboxes run at +100 in unspecified order. The first callback drains both once.
            using (Encounter.Cues.DeferDelivery())
                _playerBox.ResolvePending();
            if (!Encounter.IsComplete)
            {
                using (Encounter.Cues.DeferDelivery())
                    _bossBox.ResolvePending();
            }
        }

        private void FinishRound(EncounterOutcome outcome)
        {
            _playerBox.Close();
            _bossBox.Close();
            if (_save == null)
                return;
            try
            {
                PlayerPrefs.SetString(SaveKey, _save.ToJson());
                PlayerPrefs.Save();
            }
            catch (PlayerPrefsException error)
            {
                Debug.LogWarning("本次成长仅保留在内存中。 " + error.Message);
            }
        }

        private void ApplyCue(CombatCueEvent cue)
        {
            int index = cue.ObjectIndex;
            if (index < 0)
                return;
            if (cue.Type == CombatCueType.VatBroken)
            {
                _boss.HideVat(index);
                if (index < _brokenVats.Length && _brokenVats[index] != null)
                    _brokenVats[index].gameObject.SetActive(true);
            }
            if (cue.Type == CombatCueType.TableFlipped && index < _tables.Length && _tables[index] != null)
                _tables[index].gameObject.SetActive(false);
            if ((cue.Type == CombatCueType.PropPickedUp || cue.Type == CombatCueType.JarSmashed) && cue.Prop.HasValue)
                _boss.HidePickup(cue.Prop.Value, index);
        }

        private void PublishHud(CombatSnapshot snapshot) =>
            HudChanged?.Invoke(CombatHudPresenter.Present(snapshot, _drunkSwayEnabled, _reducedMotion));

        public void SetMotionPreferences(bool drunkSwayEnabled, bool reducedMotion)
        {
            _drunkSwayEnabled = drunkSwayEnabled;
            _reducedMotion = reducedMotion;
            if (Encounter != null)
                HudChanged?.Invoke(Hud);
        }

        public void SetMovement(float strafe, float forward)
        {
            _strafe = strafe;
            _forward = forward;
        }

        public void RequestRestart() => _restart = true;

#if ENABLE_LEGACY_INPUT_MANAGER
        private void Update()
        {
            SetMovement((Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0),
                (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0));
            if (Encounter.IsComplete && Input.GetKeyDown(KeyCode.Return))
                RequestRestart();
        }
#elif ENABLE_INPUT_SYSTEM
        private void Update()
        {
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (keys == null)
                return;
            SetMovement((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0),
                (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0));
            if (Encounter.IsComplete && keys.enterKey.wasPressedThisFrame)
                RequestRestart();
        }
#endif

        private void FixedUpdate()
        {
            if (_restart || Encounter.ResetPending)
                Encounter.Reset();
            if (Encounter.IsComplete)
                return;

            // The existing drivers advance their own machines. Never tick the pure simulator here.
            MovePlayer();
            Vector3 p = _player.transform.position;
            Vector3 b = _boss.transform.position;
            Encounter.BeginFrame(new ArenaPoint(p.x, p.z), new ArenaPoint(b.x, b.z));
            if (Encounter.OpeningFrame && !Encounter.InOpening && !Encounter.IsComplete)
                Encounter.Player.ExecutionTarget = _boss;
            SyncChapter();
        }

        private void SyncChapter()
        {
            WusanguowangOpening opening = Encounter.Opening;
            if (opening == null)
                return;
            for (int i = 0; i < _bowls.Length; i++)
                _bowls[i].gameObject.SetActive(opening.InShops && i >= opening.Bowls);
            for (int i = 0; i < _guards.Length; i++)
            {
                bool active = opening.Guard != null && opening.Guard.HasStool == (i == 1);
                _guards[i].gameObject.SetActive(active);
                if (!active)
                    continue;
                ArenaPoint at = opening.GuardPosition;
                _guards[i].position = new Vector3(at.X, 0f, at.Z);
                Vector3 toward = _player.transform.position - _guards[i].position;
                if (toward.sqrMagnitude > 0.001f)
                    _guards[i].forward = toward.normalized;
            }
            if (_droppedStool != null)
            {
                _droppedStool.gameObject.SetActive(Encounter.HasDroppedStool);
                ArenaPoint drop = Encounter.StoolDrop;
                _droppedStool.position = new Vector3(drop.X, 0f, drop.Z);
            }
            for (int i = 0; i < _weapons.Length; i++)
            {
                WeaponStyle style = i == 0 ? WeaponStyle.Staff : WeaponStyle.Blade;
                _weapons[i].gameObject.SetActive(!Encounter.Player.HasTemporaryWeapon &&
                    Encounter.Player.Loadout.Current == style);
            }
        }

        private void MovePlayer()
        {
            PlayerStateMachine player = Encounter.Player;
            if (_motor == null || !_motor.enabled || player.Hitstop.IsFrozen)
                return;
            Transform actor = _player.transform;
            Vector3 facing = _boss.transform.position - actor.position;
            if (Encounter.Opening?.Guard != null)
            {
                ArenaPoint guard = Encounter.Opening.GuardPosition;
                facing = new Vector3(guard.X, 0f, guard.Z) - actor.position;
            }
            facing.y = 0f;
            if (facing.sqrMagnitude > 0.001f)
                actor.forward = facing.normalized;

            float speed;
            switch (player.State)
            {
                case PlayerStateType.Locomotion: speed = 4f; break;
                case PlayerStateType.FeintDrunk: speed = 1.8f; break;
                case PlayerStateType.Drink: speed = 2.2f; break;
                case PlayerStateType.Dodge: speed = 6f; break;
                default: return;
            }

            Vector3 input = actor.right * _strafe + actor.forward * _forward;
            if (input.sqrMagnitude > 1f)
                input = input.normalized;
            if (input.sqrMagnitude > 0f)
                _motor.Move(input * (speed * PlayerStateMachine.FrameSeconds));
        }
    }
}

using System;
using UnityEngine;
using Xingzhe.Arena;
using Xingzhe.Combat;
using Xingzhe.Weapons;

namespace Xingzhe.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HitboxController), typeof(Hurtbox))]
    public sealed class PlayerCombatDriver : MonoBehaviour, IMeleeAttacker
    {
        [SerializeField] private AttackDataSO[] _attackOverrides = Array.Empty<AttackDataSO>();
        private HitboxController _hitbox;
        private bool _snapshotDirty = true;
        private string _bossName;
        private float _bossHp;
        private float _bossMaxHp = 1200f;
        private float _bossPosture;
        private int _bossPhase;
        private bool _unblockableWarning;
        private float _bossPostureMax;
        private float _suspicion;
        private bool? _canExecute;
        private KuaihuolinEncounter _encounter;

        public PlayerStateMachine Machine { get; private set; }
        public int TargetId { get; } = CombatTargetIds.Allocate();
        public CombatSnapshot Snapshot { get; private set; }
        public event Action<CombatSnapshot> SnapshotChanged;

        private void Awake()
        {
            Time.fixedDeltaTime = PlayerStateMachine.FrameSeconds;
            var catalog = new PlayerAttackCatalog();
            foreach (AttackDataSO data in _attackOverrides)
            {
                if (data == null)
                    continue;

                PlayerMove move = catalog.FindById(data.id);
                if (move == PlayerMove.None)
                    throw new ArgumentException("Unknown player attack ID: " + data.id);

                catalog.Override(new PlayerAttack(move, data.id,
                    data.startupFrames, data.activeFrames, data.recoveryFrames, data.cancelWindowFrame,
                    data.damage, data.postureDamage, data.courageDelta, data.drunkDelta,
                    data.isUnblockable, data.isParryable, data.hitstopFrames, data.knockbackDistance,
                    data.hasLowPoise, data.lowPoiseMinTier));
            }

            Machine = new PlayerStateMachine(TargetId, catalog: catalog);
            _hitbox = GetComponent<HitboxController>();
            GetComponent<Hurtbox>().Bind(this);
        }

        private void OnEnable()
        {
            _hitbox.HitConfirmed += OnHitConfirmed;
            _snapshotDirty = true;
        }

        private void OnDisable()
        {
            _hitbox.HitConfirmed -= OnHitConfirmed;
            _hitbox.Close();
        }

        internal void BindRound(KuaihuolinEncounter encounter)
        {
            _encounter = encounter;
            if (encounter != null)
                Machine = encounter.Player;
            _hitbox.ResetForRound();
            _snapshotDirty = true;
        }

        public void Press(PlayerCommand command)
        {
            if (_encounter?.IsComplete == true)
                return;
            if (_encounter?.Opening?.InShops == true)
            {
                if (command == PlayerCommand.Drink) _encounter.Opening.TryDrinkBowl();
                if (command == PlayerCommand.Interact) _encounter.Opening.StartWarmup();
                return;
            }
            Machine.Press(command);
        }

        private void SelectWeapon(bool staff, bool blade, bool toggle)
        {
            if (_encounter?.Opening == null || _encounter.IsComplete)
                return;
            if (_encounter.Opening.InShops)
            {
                if (staff || blade)
                    _encounter.Opening.SelectWeapon(staff ? WeaponStyle.Staff : WeaponStyle.Blade);
            }
            else if (toggle)
                Machine.TrySwitchWeapon();
        }
        public void Release(PlayerCommand command) => Machine.Release(command);
        public bool IsSwingActive(int swingId) => isActiveAndEnabled && _encounter?.IsComplete != true &&
                                                   Machine.IsSwingActive(swingId);

#if ENABLE_LEGACY_INPUT_MANAGER || ENABLE_INPUT_SYSTEM
        [SerializeField] private bool _readKeyboardAndMouse = true;

        // Capture edges between physics steps. Input System actions can call Press/Release directly.
        private void Update()
        {
            if (!_readKeyboardAndMouse)
                return;

#if ENABLE_LEGACY_INPUT_MANAGER
            SelectWeapon(Input.GetKeyDown(KeyCode.Alpha2), Input.GetKeyDown(KeyCode.Alpha3),
                Input.GetKeyDown(KeyCode.Tab));
            if (Input.GetMouseButtonDown(0)) Press(PlayerCommand.Light);
            if (Input.GetMouseButtonDown(1)) Press(PlayerCommand.Heavy);
            if (Input.GetKeyDown(KeyCode.F)) Press(PlayerCommand.Guard);
            if (Input.GetKeyUp(KeyCode.F)) Release(PlayerCommand.Guard);
            if (Input.GetKeyDown(KeyCode.Space)) Press(PlayerCommand.Dodge);
            if (Input.GetKeyDown(KeyCode.Q)) Press(PlayerCommand.FeintDrunk);
            if (Input.GetKeyUp(KeyCode.Q)) Release(PlayerCommand.FeintDrunk);
            if (Input.GetKeyDown(KeyCode.R) || Input.GetMouseButtonDown(2)) Press(PlayerCommand.Finisher);
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.C)) Press(PlayerCommand.Drink);
            if (Input.GetKeyDown(KeyCode.E)) Press(PlayerCommand.Interact);
#else
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (mouse?.leftButton.wasPressedThisFrame == true) Press(PlayerCommand.Light);
            if (mouse?.rightButton.wasPressedThisFrame == true) Press(PlayerCommand.Heavy);
            if (mouse?.middleButton.wasPressedThisFrame == true || keys?.rKey.wasPressedThisFrame == true)
                Press(PlayerCommand.Finisher);
            if (keys == null)
                return;
            SelectWeapon(keys.digit2Key.wasPressedThisFrame, keys.digit3Key.wasPressedThisFrame,
                keys.tabKey.wasPressedThisFrame);
            if (keys.fKey.wasPressedThisFrame) Press(PlayerCommand.Guard);
            if (keys.fKey.wasReleasedThisFrame) Release(PlayerCommand.Guard);
            if (keys.spaceKey.wasPressedThisFrame) Press(PlayerCommand.Dodge);
            if (keys.qKey.wasPressedThisFrame) Press(PlayerCommand.FeintDrunk);
            if (keys.qKey.wasReleasedThisFrame) Release(PlayerCommand.FeintDrunk);
            if (keys.digit1Key.wasPressedThisFrame || keys.cKey.wasPressedThisFrame) Press(PlayerCommand.Drink);
            if (keys.eKey.wasPressedThisFrame) Press(PlayerCommand.Interact);
#endif
        }
#endif

        private void FixedUpdate()
        {
            if (_encounter?.IsComplete == true || _encounter?.OpeningFrame == true ||
                !(_encounter?.TickPlayer() ?? Machine.TickFrame()))
                return;

            if (!Machine.UsesMeleeHitbox)
            {
                _hitbox.Close();
                return;
            }

            PlayerAttack attack = Machine.Attack;
            _hitbox.SampleFrame(Machine.SwingId, Machine.StateFrame, attack.StartupFrames,
                attack.ActiveFrames, Machine.CurrentHit);
        }

        private void OnHitConfirmed(IDamageable target) => Machine.ConfirmHit();

        public bool TryTakeDamage(DamageInfo hit, IDamageable attacker = null)
        {
            if (!isActiveAndEnabled || _encounter?.IsComplete == true ||
                _encounter?.IsChargeBlocked(hit) == true || !Machine.TryTakeDamage(hit, attacker))
                return false;

            // Death invalidates the boss's swing before the hitbox can send its normal confirmation.
            if (_encounter?.Outcome == EncounterOutcome.Defeat && attacker?.TargetId == _encounter.Boss.TargetId &&
                hit.attackerId == _encounter.Boss.TargetId)
                _encounter.Boss.ConfirmHit();

            if (!Machine.UsesMeleeHitbox)
                _hitbox.Close();
            return true;
        }

        public void SetBossStatus(string bossName, float hp, float posture, int phase, bool unblockableWarning,
            float postureMax = 0f, float suspicion = 0f, bool? canExecute = null, float maxHp = 1200f)
        {
            _snapshotDirty |= bossName != _bossName || hp != _bossHp || maxHp != _bossMaxHp || posture != _bossPosture ||
                              phase != _bossPhase || unblockableWarning != _unblockableWarning ||
                              postureMax != _bossPostureMax || suspicion != _suspicion || canExecute != _canExecute;
            _bossPostureMax = postureMax;
            _suspicion = suspicion;
            _canExecute = canExecute;
            _bossName = bossName;
            _bossHp = hp;
            _bossMaxHp = maxHp;
            _bossPosture = posture;
            _bossPhase = phase;
            _unblockableWarning = unblockableWarning;
        }

        // Coalesce all combat changes after physics and both sides of a counter have resolved.
        private void LateUpdate()
        {
            float pendingBleed = Machine.PendingBleed;
            if (!_snapshotDirty && Snapshot.playerHp == Machine.Hp && Snapshot.pendingBleed == pendingBleed &&
                Snapshot.playerPosture == Machine.Posture.Current && Snapshot.courage == Machine.Courage.Current &&
                Snapshot.drunk == Machine.Drunk && Snapshot.gourdCharges == Machine.GourdCharges &&
                Snapshot.weaponKind == Machine.WeaponKind && Snapshot.smashesRemaining == Machine.SmashesRemaining)
                return;

            Snapshot = CombatSnapshot.FromPlayer(Machine, _bossName, _bossHp, _bossPosture, _bossPhase,
                _unblockableWarning, _bossMaxHp, _bossPostureMax, _suspicion, _canExecute);
            _snapshotDirty = false;
            SnapshotChanged?.Invoke(Snapshot);
        }
    }
}

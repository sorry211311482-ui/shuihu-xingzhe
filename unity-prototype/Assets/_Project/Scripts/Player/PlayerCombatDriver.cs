using System;
using UnityEngine;
using Xingzhe.Combat;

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
        private float _bossPosture;
        private int _bossPhase;
        private bool _unblockableWarning;

        public PlayerStateMachine Machine { get; private set; }
        public int TargetId => GetInstanceID();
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

        public void Press(PlayerCommand command) => Machine.Press(command);
        public void Release(PlayerCommand command) => Machine.Release(command);
        public bool IsSwingActive(int swingId) => isActiveAndEnabled && Machine.IsSwingActive(swingId);

#if ENABLE_LEGACY_INPUT_MANAGER
        [SerializeField] private bool _readKeyboardAndMouse = true;

        // Capture edges between physics steps. Input System actions can call Press/Release directly.
        private void Update()
        {
            if (!_readKeyboardAndMouse)
                return;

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
        }
#endif

        private void FixedUpdate()
        {
            if (!Machine.TickFrame())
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
            if (!isActiveAndEnabled || !Machine.TryTakeDamage(hit, attacker))
                return false;

            if (!Machine.UsesMeleeHitbox)
                _hitbox.Close();
            return true;
        }

        public void SetBossStatus(string bossName, float hp, float posture, int phase, bool unblockableWarning)
        {
            _snapshotDirty |= bossName != _bossName || hp != _bossHp || posture != _bossPosture ||
                              phase != _bossPhase || unblockableWarning != _unblockableWarning;
            _bossName = bossName;
            _bossHp = hp;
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
                Snapshot.drunk == Machine.Drunk && Snapshot.gourdCharges == Machine.GourdCharges)
                return;

            Snapshot = new CombatSnapshot(Machine.Hp, pendingBleed, Machine.Posture.Current,
                Machine.Courage.Current, Machine.Drunk, Machine.Tier, Machine.GourdCharges,
                _bossName, _bossHp, _bossPosture, _bossPhase, _unblockableWarning);
            _snapshotDirty = false;
            SnapshotChanged?.Invoke(Snapshot);
        }
    }
}

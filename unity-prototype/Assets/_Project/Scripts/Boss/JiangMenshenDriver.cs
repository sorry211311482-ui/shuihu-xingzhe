using System;
using UnityEngine;
using Xingzhe.Combat;
using Xingzhe.Environment;
using Xingzhe.Player;

namespace Xingzhe.Boss
{
    // Publish before PlayerCombatDriver.LateUpdate coalesces this frame's snapshot.
    [DefaultExecutionOrder(-10)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HitboxController), typeof(Hurtbox))]
    public sealed class JiangMenshenDriver : MonoBehaviour, IMeleeAttacker, IExecutionTarget
    {
        private const float MeleeDistance = 1.5f;
        private const float ExecutionReach = 2f;
        private const int LaunchFrames = 12;

        [SerializeField] private PlayerCombatDriver _player = null;
        [SerializeField] private Collider[] _pillars = Array.Empty<Collider>();
        [SerializeField] private Hurtbox[] _wineVats = Array.Empty<Hurtbox>();
        [SerializeField] private Transform[] _stools = Array.Empty<Transform>();
        [SerializeField] private Transform[] _wineJars = Array.Empty<Transform>();

        private CharacterController _motor;
        private CharacterController _playerMotor;
        private HitboxController _hitbox;
        private PlayerStateMachine _boundPlayer;
        private float _slipDirection = 1f;
        private Vector3 _launchStep;
        private int _launchRemaining;
        private bool _movingFromKick;

        public JiangMenshenStateMachine Machine { get; private set; }
        public int TargetId => GetInstanceID();

        private void Awake()
        {
            Time.fixedDeltaTime = PlayerStateMachine.FrameSeconds;
            Machine = new JiangMenshenStateMachine(TargetId);
            _hitbox = GetComponent<HitboxController>();
            _motor = GetComponent<CharacterController>();
            GetComponent<Hurtbox>().Bind(this);
            foreach (Hurtbox vat in _wineVats)
                if (vat != null)
                    vat.Bind(new VatTarget(vat, Machine));
        }

        private void OnEnable()
        {
            _hitbox.HitConfirmed += OnHitConfirmed;
        }

        private void OnDisable()
        {
            _hitbox.HitConfirmed -= OnHitConfirmed;
            _hitbox.Close();
            BindPlayer(null);
            if (_player != null)
                _player.SetBossStatus(null, 0f, 0f, 0, false);
        }

        private void BindPlayer(PlayerStateMachine player)
        {
            if (_boundPlayer == player)
                return;
            if (_boundPlayer != null)
            {
                if (ReferenceEquals(_boundPlayer.ExecutionTarget, this))
                    _boundPlayer.ExecutionTarget = null;
                _boundPlayer.ExecutionApproach -= ApproachForExecution;
                _boundPlayer.PickupRequested -= PickUpNearest;
                _boundPlayer.PropThrown -= OnPropThrown;
            }

            _boundPlayer = player;
            _playerMotor = player == null ? null : _player.GetComponent<CharacterController>();
            if (player != null)
            {
                player.ExecutionTarget = this;
                player.ExecutionApproach += ApproachForExecution;
                player.PickupRequested += PickUpNearest;
                player.PropThrown += OnPropThrown;
            }
        }

        // The core owns the break window. The scene must also confirm contact after the approach.
        bool IExecutionTarget.CanExecute => Machine.CanExecute;
        int IExecutionTarget.ExecutionWindowId => Machine.ExecutionWindowId;
        bool IExecutionTarget.TryExecute() => _player != null &&
            (transform.position - _player.transform.position).sqrMagnitude <= ExecutionReach * ExecutionReach &&
            Machine.TryExecute();

        private void ApproachForExecution(int remainingSteps)
        {
            if (!ReferenceEquals(_boundPlayer.ExecutionTarget, this) || _playerMotor == null || !_playerMotor.enabled)
                return;

            Vector3 delta = transform.position - _player.transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude > MeleeDistance * MeleeDistance)
                _playerMotor.Move((delta - delta.normalized * MeleeDistance) * (1f / remainingSteps));
        }

        private void FixedUpdate()
        {
            BindPlayer(_player != null && _player.isActiveAndEnabled ? _player.Machine : null);
            bool hasTarget = _boundPlayer != null && _boundPlayer.Hp > 0f;
            _movingFromKick = false;
            SyncPosition();
            if (!Machine.TickFrame(hasTarget && _boundPlayer.WillBeBaiting, hasTarget))
                return;

            if (_motor != null && _motor.enabled)
            {
                if (_launchRemaining > 0)
                {
                    // Keep the flag through trigger dispatch, including the last step.
                    _movingFromKick = true;
                    _launchRemaining--;
                    _motor.Move(_launchStep);
                    SyncPosition();
                }
                else if (hasTarget)
                    Move();
            }

            if (Machine.Attack == null || Machine.StrikeParried)
                _hitbox.Close();
            else
                _hitbox.SampleFrame(Machine.SwingId, Machine.StrikeFrame, Machine.Strike.StartupFrames,
                    Machine.Strike.ActiveFrames, Machine.CurrentHit);
        }

        // Optional graybox motion. Lock the charge direction through startup and active frames.
        private void Move()
        {
            float speed = 0f;
            if (Machine.State == BossState.Slipping)
            {
                // An abrupt stop carries forward, a heavy impact pushes back.
                float remaining = 1f - (float)Machine.StateFrame / JiangMenshenStateMachine.SlipFrames;
                if (remaining > 0f)
                    speed = _slipDirection * 3f * remaining;
            }
            else if (Machine.State == BossState.Idle)
            {
                Vector3 delta = _player.transform.position - transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.001f)
                    transform.forward = delta.normalized;
                if (delta.sqrMagnitude > MeleeDistance * MeleeDistance)
                    speed = 2.5f;
            }
            else if (Machine.State == BossState.Retreat)
                speed = -1.5f;
            else if (Machine.Attack?.Move == BossMove.Charge && Machine.IsSwingActive(Machine.SwingId))
            {
                _slipDirection = 1f;
                speed = 12f;
            }

            if (speed != 0f)
            {
                _motor.Move(transform.forward * (speed * PlayerStateMachine.FrameSeconds));
                SyncPosition();
            }
        }

        private void SyncPosition() => Machine.SetPosition(transform.position.x, transform.position.z);

        private void OnControllerColliderHit(ControllerColliderHit hit) => OnArenaContact(hit.collider);
        private void OnTriggerEnter(Collider other) => OnArenaContact(other);

        private void OnArenaContact(Collider other)
        {
            bool charging = Machine.Attack?.Move == BossMove.Charge && Machine.IsSwingActive(Machine.SwingId);
            if (!isActiveAndEnabled || (!charging && !_movingFromKick))
                return;

            SyncPosition();
            if (charging && Array.IndexOf(_pillars, other) >= 0 && Machine.TryHitPillar())
            {
                _hitbox.Close();
                return;
            }
            Hurtbox vat = other.GetComponentInParent<Hurtbox>();
            if (vat != null && Array.IndexOf(_wineVats, vat) >= 0 && vat.TryGetTarget(out IDamageable target))
                target.TryTakeDamage(Machine.CurrentHit, this);
        }

        private void PickUpNearest()
        {
            Transform nearest = null;
            PropKind kind = PropKind.Stool;
            float bestSquared = 2f * 2f;
            foreach (Transform[] group in new[] { _stools, _wineJars })
            {
                foreach (Transform item in group)
                {
                    if (item == null || !item.gameObject.activeInHierarchy)
                        continue;
                    float distance = (item.position - _player.transform.position).sqrMagnitude;
                    if (distance > bestSquared)
                        continue;
                    nearest = item;
                    bestSquared = distance;
                    kind = group == _stools ? PropKind.Stool : PropKind.WineJar;
                }
            }
            if (nearest != null && _boundPlayer.TryEquipWeapon(new PropDurability(kind)))
                nearest.gameObject.SetActive(false);
        }

        // The graybox resolves a locked throw at release. The prop owns the single impact.
        private void OnPropThrown(PropDurability prop, DamageInfo hit)
        {
            SyncPosition();
            if (!Machine.TryHitWithProp(prop, hit))
                return;
            _boundPlayer.ConfirmThrowHit();
            if (Machine.Attack == null)
                _hitbox.Close();
        }

        private void OnHitConfirmed(IDamageable target) => Machine.ConfirmHit();

        public bool IsSwingActive(int swingId) => isActiveAndEnabled && Machine.IsSwingActive(swingId);

        public bool TryTakeDamage(DamageInfo hit, IDamageable attacker = null)
        {
            if (!isActiveAndEnabled)
                return false;
            SyncPosition();
            if (!Machine.TryTakeDamage(hit, attacker))
                return false;
            if (hit.kind == HitKind.Launch && _motor != null && _motor.enabled)
            {
                var source = attacker as Component;
                Vector3 away = source != null ? transform.position - source.transform.position : Vector3.zero;
                away.y = 0f;
                Vector3 direction = away.sqrMagnitude > 0.001f ? away.normalized : transform.forward * -1f;
                _launchStep = direction * (hit.knockbackDistance / LaunchFrames);
                _launchRemaining = LaunchFrames;
            }
            if (Machine.State == BossState.Slipping && hit.kind == HitKind.Heavy)
                _slipDirection = -1f;
            if (Machine.Attack == null || Machine.StrikeParried)
                _hitbox.Close();
            return true;
        }

        private void LateUpdate()
        {
            if (_player != null)
                _player.SetBossStatus("快活林 · 蒋忠（蒋门神）", Machine.Hp, Machine.Posture,
                    (int)Machine.CurrentPhase, Machine.UnblockableWarning);
        }

        private sealed class VatTarget : IDamageable
        {
            private readonly Hurtbox _box;
            private readonly WineVat _vat;
            private readonly JiangMenshenStateMachine _boss;

            public int TargetId => _box.GetInstanceID();

            public VatTarget(Hurtbox box, JiangMenshenStateMachine boss)
            {
                _box = box;
                _boss = boss;
                Vector3 position = box.transform.position;
                _vat = new WineVat(position.x, position.z);
            }

            public bool TryTakeDamage(DamageInfo hit, IDamageable attacker = null)
            {
                if (!_box.isActiveAndEnabled || !_boss.TryBreakVat(_vat))
                    return false;
                _box.gameObject.SetActive(false);
                return true;
            }
        }
    }
}

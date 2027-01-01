using System;
using UnityEngine;
using Xingzhe.Arena;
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
        private KuaihuolinEncounter _encounter;

        public JiangMenshenStateMachine Machine { get; private set; }
        internal PlayerCombatDriver PlayerDriver => _player;
        public int TargetId { get; } = CombatTargetIds.Allocate();

        private void Awake()
        {
            Time.fixedDeltaTime = PlayerStateMachine.FrameSeconds;
            Machine = new JiangMenshenStateMachine(TargetId);
            _hitbox = GetComponent<HitboxController>();
            _motor = GetComponent<CharacterController>();
            GetComponent<Hurtbox>().Bind(this);
            for (int i = 0; i < _wineVats.Length; i++)
                if (_wineVats[i] != null)
                    _wineVats[i].Bind(new VatTarget(_wineVats[i], this, i));
        }

        internal void BindRound(KuaihuolinEncounter encounter)
        {
            BindPlayer(null);
            _encounter = encounter;
            if (encounter != null)
            {
                Machine = encounter.Boss;
                foreach (Hurtbox vat in _wineVats)
                    if (vat != null) vat.gameObject.SetActive(true);
                foreach (Transform stool in _stools)
                    if (stool != null) stool.gameObject.SetActive(true);
                foreach (Transform jar in _wineJars)
                    if (jar != null) jar.gameObject.SetActive(true);
            }
            _launchRemaining = 0;
            _movingFromKick = false;
            _slipDirection = 1f;
            _hitbox.ResetForRound();
            BindPlayer(_player != null && _player.isActiveAndEnabled ? _player.Machine : null);
        }

        internal void HideVat(int index)
        {
            if ((uint)index < _wineVats.Length && _wineVats[index] != null)
                _wineVats[index].gameObject.SetActive(false);
        }

        internal void HidePickup(PropKind kind, int index)
        {
            Transform[] group = kind == PropKind.Stool ? _stools : _wineJars;
            if ((uint)index < group.Length && group[index] != null)
                group[index].gameObject.SetActive(false);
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
                if (_encounter == null)
                {
                    player.PickupRequested += PickUpNearest;
                    player.PropThrown += OnPropThrown;
                }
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
            if (_encounter?.IsComplete == true || _encounter?.OpeningFrame == true)
                return;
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

        private void SyncPosition()
        {
            Vector3 p = transform.position;
            if (_encounter != null)
                _encounter.SetPositions(_encounter.PlayerPosition, new ArenaPoint(p.x, p.z));
            else
                Machine.SetPosition(p.x, p.z);
        }

        private void OnControllerColliderHit(ControllerColliderHit hit) => OnArenaContact(hit.collider);
        private void OnTriggerEnter(Collider other) => OnArenaContact(other);

        private void OnArenaContact(Collider other)
        {
            bool charging = Machine.Attack?.Move == BossMove.Charge && Machine.IsSwingActive(Machine.SwingId);
            if (!isActiveAndEnabled || _encounter?.IsComplete == true || (!charging && !_movingFromKick))
                return;

            SyncPosition();
            int pillar = Array.IndexOf(_pillars, other);
            if (charging && pillar >= 0 && (_encounter?.ResolvePillarContact(pillar) ?? Machine.TryHitPillar()))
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

        public bool IsSwingActive(int swingId) => isActiveAndEnabled && _encounter?.IsComplete != true &&
                                                   Machine.IsSwingActive(swingId);

        public bool TryTakeDamage(DamageInfo hit, IDamageable attacker = null)
        {
            if (!isActiveAndEnabled || _encounter?.IsComplete == true || _encounter?.OpeningFrame == true)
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
                _launchStep = direction * (hit.knockbackDistance / KuaihuolinEncounter.LaunchFrames);
                _launchRemaining = KuaihuolinEncounter.LaunchFrames;
            }
            if (Machine.State == BossState.Slipping && hit.kind == HitKind.Heavy)
                _slipDirection = -1f;
            if (Machine.Attack == null || Machine.StrikeParried)
                _hitbox.Close();
            return true;
        }

        private void LateUpdate()
        {
            if (_player != null && _encounter?.Opening != null && _encounter.Opening.Stage != OpeningStage.Boss)
            {
                CombatSnapshot opening = _encounter.Opening.Capture();
                _player.SetBossStatus(opening.bossName, opening.bossHp, opening.bossPosture, 0, false,
                    opening.bossPostureMax, canExecute: opening.canExecute, maxHp: opening.bossMaxHp);
                return;
            }
            if (_player != null)
                _player.SetBossStatus("快活林 · 蒋忠（蒋门神）", Machine.Hp, Machine.Posture,
                    (int)Machine.CurrentPhase, Machine.UnblockableWarning, Machine.MaxPosture,
                    Machine.Suspicion, Machine.CanExecute);
        }

        private sealed class VatTarget : IEnvironmentTarget
        {
            private readonly Hurtbox _box;
            private readonly WineVat _vat;
            private readonly JiangMenshenDriver _owner;
            private readonly int _index;

            public int TargetId { get; } = CombatTargetIds.Allocate();

            public VatTarget(Hurtbox box, JiangMenshenDriver owner, int index)
            {
                _box = box;
                _owner = owner;
                _index = index;
                Vector3 position = box.transform.position;
                _vat = new WineVat(position.x, position.z);
            }

            public bool TryTakeDamage(DamageInfo hit, IDamageable attacker = null)
            {
                if (!_box.isActiveAndEnabled || !_owner.isActiveAndEnabled ||
                    !(_owner._encounter?.TryBreakVat(_index) ?? _owner.Machine.TryBreakVat(_vat)))
                    return false;
                // The encounter also accepts scripted contacts and hides the vat on its break cue.
                if (_owner._encounter == null)
                    _box.gameObject.SetActive(false);
                return true;
            }
        }
    }
}

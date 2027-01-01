using System;
using UnityEngine;

namespace Xingzhe.Combat
{
    // Resolve breakable scenery before combatants. It cannot grant on-hit combat rewards.
    internal interface IEnvironmentTarget : IDamageable { }

    // Sample physics after all default-order drivers have resolved this frame's defense.
    [DefaultExecutionOrder(100)]
    public sealed class HitboxController : MonoBehaviour
    {
        [SerializeField] private Vector3 _center = new Vector3(0f, 1f, 1f);
        [SerializeField] private Vector3 _size = new Vector3(1.2f, 1.4f, 1.5f);
        [SerializeField] private LayerMask _hurtboxLayers = ~0;

        private HitboxWindow _window = new HitboxWindow();
        private Collider[] _contacts = new Collider[16];
        private bool _inStartup;
        private bool _samplePending;
        private DamageInfo _hit;
        private IDamageable _attacker;
        internal Action ResolveDuel { get; set; }

        public bool IsActive => _window.IsActive;
        public event Action<IDamageable> HitConfirmed;

        private void Awake()
        {
            _attacker = GetComponentInParent<IDamageable>();
        }

        /// <summary>Submit at most one sample per fixed step. Frozen steps submit none.</summary>
        public void SampleFrame(int swingId, int frame, int startupFrames, int activeFrames, DamageInfo hit)
        {
            if (!isActiveAndEnabled)
                return;

            _window.SetFrame(swingId, frame, startupFrames, activeFrames);
            _inStartup = frame < startupFrames;
            _samplePending = IsActive;
            _hit = hit;
        }

        private void FixedUpdate()
        {
            if (!_samplePending)
                return;
            if (ResolveDuel != null)
                ResolveDuel();
            else
                ResolvePending();
        }

        internal void ResolvePending()
        {
            if (!_samplePending || !isActiveAndEnabled)
                return;

            _samplePending = false;
            int count = CollectContacts();
            // OverlapBox does not guarantee the vat comes before a heavy strike's other targets.
            ResolveContacts(count, environment: true);
            ResolveContacts(count, environment: false);
            Array.Clear(_contacts, 0, count);
        }

        private void ResolveContacts(int count, bool environment)
        {
            for (int i = 0; i < count && IsActive; i++)
            {
                Collider contact = _contacts[i];
                if (contact == null)
                    continue;

                Hurtbox hurtbox = contact.GetComponentInParent<Hurtbox>();
                if (hurtbox == null || !hurtbox.TryGetTarget(out IDamageable target) ||
                    (target is IEnvironmentTarget) != environment)
                    continue;

                bool hit = _window.TryHit(target, _hit, _attacker);
                if (hit && !environment && IsActive)
                    HitConfirmed?.Invoke(target);
            }
        }

        public void Close()
        {
            _window.Close();
            _inStartup = false;
            _samplePending = false;
        }

        // Swing IDs restart at one. A new round must forget the previous round's targets.
        internal void ResetForRound()
        {
            Close();
            _window = new HitboxWindow();
        }

        private void OnDisable()
        {
            Close();
        }

        private Vector3 WorldSize()
        {
            Vector3 size = Vector3.Scale(_size, transform.lossyScale);
            return new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        }

        private int CollectContacts()
        {
            Vector3 center = transform.TransformPoint(_center);
            Vector3 halfExtents = WorldSize() * 0.5f;
            Quaternion rotation = transform.rotation;
            while (true)
            {
                int count = Physics.OverlapBoxNonAlloc(
                    center, halfExtents, _contacts, rotation, _hurtboxLayers, QueryTriggerInteraction.Collide);
                if (count < _contacts.Length)
                    return count;

                // Grow only on saturation, before dispatching any contacts.
                _contacts = new Collider[_contacts.Length * 2];
            }
        }

        private void OnDrawGizmos()
        {
            Color oldColor = Gizmos.color;
            Matrix4x4 oldMatrix = Gizmos.matrix;
            Color color = _inStartup ? Color.yellow : Color.gray;
            Gizmos.color = IsActive ? Color.red : color;
            Gizmos.matrix = Matrix4x4.TRS(transform.TransformPoint(_center), transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, WorldSize());
            Gizmos.matrix = oldMatrix;
            Gizmos.color = oldColor;
        }
    }
}

using System;
using System.Collections.Generic;

namespace Xingzhe.Combat
{
    public interface IMeleeAttacker : IDamageable
    {
        bool IsSwingActive(int swingId);
    }

    public sealed class HitboxWindow
    {
        private readonly HashSet<int> _hitTargets = new HashSet<int>();
        private int? _swingId;

        public bool IsActive { get; private set; }

        /// <summary>Frames start at zero. Reuse a swing ID across all of its active frames.</summary>
        public void SetFrame(int swingId, int frame, int startupFrames, int activeFrames)
        {
            if (startupFrames < 0)
                throw new ArgumentOutOfRangeException(nameof(startupFrames));
            if (activeFrames < 0)
                throw new ArgumentOutOfRangeException(nameof(activeFrames));

            if (_swingId != swingId)
            {
                _swingId = swingId;
                _hitTargets.Clear();
            }

            IsActive = frame >= startupFrames && frame - startupFrames < activeFrames;
        }

        /// <summary>A counter counts as contact but can close this swing before the next target.</summary>
        public bool TryHit(IDamageable target, DamageInfo hit, IDamageable attacker = null)
        {
            if (!IsActive || target == null || target.TargetId == hit.attackerId)
                return false;

            var source = attacker as IMeleeAttacker;
            if (source != null && !source.IsSwingActive(_swingId.Value))
            {
                Close();
                return false;
            }

            // An evasion also consumes this swing's single attempt against the target.
            if (!_hitTargets.Add(target.TargetId))
                return false;

            bool contact = target.TryTakeDamage(hit, attacker);
            // Damage resolution is synchronous. A counter can interrupt the owner here.
            if (source != null && !source.IsSwingActive(_swingId.Value))
                Close();
            return contact;
        }

        public void Close()
        {
            // Disabling and re-enabling a component does not begin a new swing.
            // SetFrame clears the targets only when the swing ID changes.
            IsActive = false;
        }
    }
}

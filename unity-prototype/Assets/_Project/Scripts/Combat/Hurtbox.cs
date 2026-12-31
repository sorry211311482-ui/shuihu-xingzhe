using UnityEngine;

namespace Xingzhe.Combat
{
    [DisallowMultipleComponent]
    public sealed class Hurtbox : MonoBehaviour
    {
        [Tooltip("Optional IDamageable component. Defaults to the nearest owner in the parent chain.")]
        [SerializeField] private MonoBehaviour _owner = null;
        private IDamageable _target;

        public void Bind(IDamageable target)
        {
            _target = target;
        }

        public bool TryGetTarget(out IDamageable target)
        {
            if (_target == null)
                _target = _owner != null ? _owner as IDamageable : GetComponentInParent<IDamageable>();

            target = _target;
            if (target is Behaviour behaviour && (behaviour == null || !behaviour.isActiveAndEnabled))
                return false;

            return isActiveAndEnabled && target != null;
        }
    }
}

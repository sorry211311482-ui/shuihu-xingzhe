using System.Collections.Generic;
using UnityEngine;
using Xingzhe.Boss;
using Xingzhe.Player;

namespace Xingzhe.Presentation
{
    /// <summary>Property names on CombatAnimatorState are the exact controller parameter names.</summary>
    [DisallowMultipleComponent]
    public sealed class CombatAnimatorBridge : MonoBehaviour
    {
        private readonly Dictionary<string, AnimatorControllerParameterType> _parameters =
            new Dictionary<string, AnimatorControllerParameterType>();
        private PlayerCombatDriver _player;
        private JiangMenshenDriver _boss;
        private Animator _animator;
        private RuntimeAnimatorController _controller;

        private void OnEnable()
        {
            _player = GetComponent<PlayerCombatDriver>();
            _boss = GetComponent<JiangMenshenDriver>();
            _animator = GetComponentInChildren<Animator>(true);
            _controller = null;
        }

        // Drivers replace their machines on Reset. Read the current machine rather than caching it.
        private void Update()
        {
            if (_animator == null || !_animator.isActiveAndEnabled || _animator.runtimeAnimatorController == null)
                return;
            if (_controller != _animator.runtimeAnimatorController)
            {
                _controller = _animator.runtimeAnimatorController;
                _parameters.Clear();
                foreach (var p in _animator.parameters)
                    _parameters[p.name] = p.type;
            }

            if (_player != null && _player.Machine != null)
                Apply(CombatAnimatorState.Capture(_player.Machine));
            else if (_boss != null && _boss.Machine != null)
                Apply(CombatAnimatorState.Capture(_boss.Machine));
        }

        private void Apply(CombatAnimatorState value)
        {
            Integer(nameof(value.StateId), value.StateId);
            Integer(nameof(value.MoveId), value.MoveId);
            Integer(nameof(value.StateFrame), value.StateFrame);
            Integer(nameof(value.StrikeIndex), value.StrikeIndex);
            Integer(nameof(value.Phase), value.Phase);
            if (Has(nameof(value.Drunk01), AnimatorControllerParameterType.Float))
                _animator.SetFloat(nameof(value.Drunk01), value.Drunk01);
            Flag(nameof(value.Hitstop), value.Hitstop);
            Flag(nameof(value.Danger), value.Danger);
            Flag(nameof(value.Broken), value.Broken);
            Flag(nameof(value.Dead), value.Dead);
        }

        private bool Has(string name, AnimatorControllerParameterType type) =>
            _parameters.TryGetValue(name, out var actual) && actual == type;

        private void Integer(string name, int value)
        {
            if (Has(name, AnimatorControllerParameterType.Int))
                _animator.SetInteger(name, value);
        }

        private void Flag(string name, bool value)
        {
            if (Has(name, AnimatorControllerParameterType.Bool))
                _animator.SetBool(name, value);
        }
    }
}

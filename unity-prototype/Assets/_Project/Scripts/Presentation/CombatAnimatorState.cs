using System;
using Xingzhe.Boss;
using Xingzhe.Player;

namespace Xingzhe.Presentation
{
    /// <summary>One actor's animation sample. The controller belongs to that actor, so enum IDs are local.</summary>
    public readonly struct CombatAnimatorState
    {
        public int StateId { get; }
        public int MoveId { get; }
        public int StateFrame { get; }
        public int StrikeIndex { get; }
        public int Phase { get; }
        public float Drunk01 { get; }
        public bool Hitstop { get; }
        public bool Danger { get; }
        public bool Broken { get; }
        public bool Dead { get; }

        private CombatAnimatorState(int stateId, int moveId, int frame, int strikeIndex, int phase,
            float drunk01, bool hitstop, bool danger, bool broken, bool dead)
        {
            StateId = stateId;
            MoveId = moveId;
            StateFrame = frame;
            StrikeIndex = strikeIndex;
            Phase = phase;
            Drunk01 = drunk01;
            Hitstop = hitstop;
            Danger = danger;
            Broken = broken;
            Dead = dead;
        }

        public static CombatAnimatorState Capture(PlayerStateMachine player)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            return new CombatAnimatorState((int)player.State, (int)player.Attack.Move, player.StateFrame,
                0, 0, player.Drunk / DrunkSystem.MaxDrunk, player.Hitstop.IsFrozen, false,
                player.Posture.IsBroken, player.State == PlayerStateType.Dead);
        }

        public static CombatAnimatorState Capture(JiangMenshenStateMachine boss)
        {
            if (boss == null) throw new ArgumentNullException(nameof(boss));
            return new CombatAnimatorState((int)boss.State, (int)(boss.Attack?.Move ?? BossMove.None),
                boss.StateFrame, boss.StrikeIndex, (int)boss.CurrentPhase, 0f, boss.Hitstop.IsFrozen,
                boss.UnblockableWarning, boss.CanExecute, boss.State == BossState.Dead);
        }
    }
}

namespace Xingzhe.Combat
{
    public interface IDamageable
    {
        /// <summary>Stable combatant ID shared by every hurtbox belonging to this target.</summary>
        int TargetId { get; }

        /// <summary>Returns true for confirmed contact, including a block, and false for an evasion or invalid hit.</summary>
        bool TryTakeDamage(DamageInfo hit, IDamageable attacker = null);
    }
}

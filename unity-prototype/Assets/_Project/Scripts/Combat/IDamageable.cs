namespace Xingzhe.Combat
{
    // Ephemeral IDs for scene contacts only. Never persist an engine object identifier.
    internal static class CombatTargetIds
    {
        private static int _next;
        public static int Allocate() => System.Threading.Interlocked.Increment(ref _next);
    }

    public interface IDamageable
    {
        /// <summary>Stable combatant ID shared by every hurtbox belonging to this target.</summary>
        int TargetId { get; }

        /// <summary>Returns true for confirmed contact, including a block, and false for an evasion or invalid hit.</summary>
        bool TryTakeDamage(DamageInfo hit, IDamageable attacker = null);
    }
}

using Xingzhe.Player;

namespace Xingzhe.Combat
{
    public readonly struct CombatSnapshot
    {
        public readonly float playerHp;
        public readonly float pendingBleed;
        public readonly float playerPosture;
        public readonly float courage;
        public readonly float drunk;
        public readonly DrunkTier drunkTier;
        public readonly int gourdCharges;
        public readonly string bossName;
        public readonly float bossHp;
        public readonly float bossPosture;
        public readonly int bossPhase;
        public readonly bool unblockableWarning;

        public CombatSnapshot(
            float playerHp,
            float pendingBleed,
            float playerPosture,
            float courage,
            float drunk,
            DrunkTier drunkTier,
            int gourdCharges,
            string bossName,
            float bossHp,
            float bossPosture,
            int bossPhase,
            bool unblockableWarning)
        {
            this.playerHp = playerHp;
            this.pendingBleed = pendingBleed;
            this.playerPosture = playerPosture;
            this.courage = courage;
            this.drunk = drunk;
            this.drunkTier = drunkTier;
            this.gourdCharges = gourdCharges;
            this.bossName = bossName;
            this.bossHp = bossHp;
            this.bossPosture = bossPosture;
            this.bossPhase = bossPhase;
            this.unblockableWarning = unblockableWarning;
        }
    }
}

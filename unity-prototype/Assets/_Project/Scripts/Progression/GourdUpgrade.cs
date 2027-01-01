namespace Xingzhe.Progression
{
    public sealed class GourdUpgrade
    {
        public const int MaxLevel = 2;
        public int Level { get; private set; }
        public int Capacity => 4 + Level;
        public int HealPerSip => 35 + 5 * Level;

        /// <summary>Apply one 老窖酒引 from a first clear or a hidden cellar.</summary>
        public bool TryUpgrade()
        {
            if (Level == MaxLevel)
                return false;
            Level++;
            return true;
        }
    }
}

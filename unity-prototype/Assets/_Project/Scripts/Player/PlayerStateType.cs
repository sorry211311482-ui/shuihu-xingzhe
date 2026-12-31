namespace Xingzhe.Player
{
    // Highest priority first, matching the arbitration order in the combat specification.
    public enum PlayerStateType
    {
        Dead,
        Staggered,
        Finisher,
        CounterSuccess,
        GuardOrParry,
        Dodge,
        Attack,
        Drink,
        FeintDrunk,
        Locomotion
    }
}

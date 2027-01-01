using System;

namespace Xingzhe.Weapons
{
    /// <summary>Two slots. Select the single carried weapon before combat, then draw or stow it.</summary>
    public sealed class WeaponLoadout
    {
        public const int SwitchFrames = 12;
        public WeaponStyle Secondary { get; }
        public WeaponStyle Current { get; private set; }
        public bool StaffBroken { get; private set; }
        public int Cooldown { get; private set; }
        public event Action StaffBroke;

        public WeaponLoadout(WeaponStyle secondary = WeaponStyle.Staff)
        {
            if (secondary != WeaponStyle.Staff && secondary != WeaponStyle.Blade)
                throw new ArgumentOutOfRangeException(nameof(secondary));
            Secondary = secondary;
        }

        public bool TrySwitch()
        {
            if (Cooldown != 0 || StaffBroken)
                return false;
            Current = Current == WeaponStyle.Unarmed ? Secondary : WeaponStyle.Unarmed;
            Cooldown = SwitchFrames;
            return true;
        }

        public void TickFrame()
        {
            if (Cooldown > 0)
                Cooldown--;
        }

        public bool TryBreakStaff()
        {
            if (Current != WeaponStyle.Staff)
                return false;
            StaffBroken = true;
            Current = WeaponStyle.Unarmed;
            Cooldown = 0;
            StaffBroke?.Invoke();
            return true;
        }
    }
}

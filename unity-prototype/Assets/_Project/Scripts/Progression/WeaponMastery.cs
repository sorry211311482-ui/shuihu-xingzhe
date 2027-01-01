using System;
using System.Collections.Generic;
using Xingzhe.Weapons;

namespace Xingzhe.Progression
{
    public sealed class WeaponMastery
    {
        public const int MaxPoints = 100;
        public const int PointsPerLevel = 10;
        private readonly Dictionary<WeaponStyle, int> _points;

        public WeaponMastery() : this(0, 0, 0) { }

        internal WeaponMastery(int unarmed, int staff, int blade)
        {
            _points = new Dictionary<WeaponStyle, int>
            {
                { WeaponStyle.Unarmed, unarmed },
                { WeaponStyle.Staff, staff },
                { WeaponStyle.Blade, blade }
            };
        }

        public int Points(WeaponStyle style)
        {
            if (!_points.TryGetValue(style, out int value))
                throw new ArgumentOutOfRangeException(nameof(style));
            return value;
        }

        public int Level(WeaponStyle style) => Points(style) / PointsPerLevel;

        public void Gain(WeaponStyle style)
        {
            _points[style] = Math.Min(MaxPoints, Points(style) + 1);
        }
    }
}

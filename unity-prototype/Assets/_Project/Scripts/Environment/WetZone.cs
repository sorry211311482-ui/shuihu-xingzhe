using System;

namespace Xingzhe.Environment
{
    /// <summary>酒渍在场地 XZ 平面上的有效范围，按战斗时间推进。</summary>
    public sealed class WetZone
    {
        // 用双精度保存余量，避免反复减去 1/60f 让 12 秒的区域多留一帧。
        private double _remainingSeconds;

        public float X { get; }
        public float Z { get; }
        public float Radius { get; }
        public float RemainingSeconds => (float)_remainingSeconds;
        public bool IsExpired => _remainingSeconds <= 0d;

        public WetZone(float x, float z, float radius = 3f, float durationSeconds = 12f)
        {
            ValidatePosition(x, z);
            if (radius <= 0f || float.IsNaN(radius) || float.IsInfinity(radius))
                throw new ArgumentOutOfRangeException(nameof(radius));
            if (durationSeconds <= 0f || float.IsNaN(durationSeconds) || float.IsInfinity(durationSeconds))
                throw new ArgumentOutOfRangeException(nameof(durationSeconds));

            X = x;
            Z = z;
            Radius = radius;
            _remainingSeconds = durationSeconds;
        }

        public void Tick(float dt)
        {
            if (dt < 0f || float.IsNaN(dt) || float.IsInfinity(dt))
                throw new ArgumentOutOfRangeException(nameof(dt));
            _remainingSeconds = Math.Max(0d, _remainingSeconds - dt);
        }

        public bool Contains(float x, float z)
        {
            double dx = (double)x - X;
            double dz = (double)z - Z;
            return !IsExpired && dx * dx + dz * dz <= (double)Radius * Radius;
        }

        /// <summary>按事件查询。重击和急停同时发生时只额外结算一次。</summary>
        public float GetPostureBonus(float x, float z, bool heavyHit, bool abruptStop)
        {
            return (heavyHit || abruptStop) && Contains(x, z) ? 18f : 0f;
        }

        internal static void ValidatePosition(float x, float z)
        {
            if (float.IsNaN(x) || float.IsInfinity(x))
                throw new ArgumentOutOfRangeException(nameof(x));
            if (float.IsNaN(z) || float.IsInfinity(z))
                throw new ArgumentOutOfRangeException(nameof(z));
        }
    }
}

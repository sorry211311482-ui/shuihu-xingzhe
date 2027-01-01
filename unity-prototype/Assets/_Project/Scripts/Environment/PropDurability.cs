using System;

namespace Xingzhe.Environment
{
    public enum PropKind
    {
        Stool,
        WineJar
    }

    public sealed class PropDurability
    {
        private bool _impactPending;

        public PropKind Kind { get; }
        public int SmashesRemaining { get; private set; }
        public bool CanThrow { get; private set; } = true;

        public PropDurability(PropKind kind, bool throwableOnly = false)
        {
            if (kind != PropKind.Stool && kind != PropKind.WineJar)
                throw new ArgumentOutOfRangeException(nameof(kind));
            Kind = kind;
            SmashesRemaining = throwableOnly ? 0 : 3;
        }

        public bool TrySmash()
        {
            if (SmashesRemaining == 0)
                return false;
            SmashesRemaining--;
            return true;
        }

        /// <summary>砸击耗尽后仍可投掷一次，提前投掷则放弃剩余砸击。</summary>
        public bool TryThrow()
        {
            if (!CanThrow)
                return false;
            CanThrow = false;
            SmashesRemaining = 0;
            _impactPending = true;
            return true;
        }

        /// <summary>投掷后仅首个落点结算成功。木凳返回空区域，酒坛生成小片酒渍。</summary>
        public bool TryResolveImpact(float x, float z, out WetZone splash)
        {
            splash = null;
            if (!_impactPending)
                return false;

            if (Kind == PropKind.WineJar)
                splash = new WetZone(x, z, radius: 1.5f, durationSeconds: 5f);
            _impactPending = false;
            return true;
        }
    }
}

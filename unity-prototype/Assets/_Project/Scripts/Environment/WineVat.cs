namespace Xingzhe.Environment
{
    /// <summary>每个大酒缸独立记录破坏状态，生成的区域由场地持有并推进。</summary>
    public sealed class WineVat
    {
        private readonly float _x;
        private readonly float _z;

        public bool IsBroken { get; private set; }

        public WineVat(float x, float z)
        {
            WetZone.ValidatePosition(x, z);
            _x = x;
            _z = z;
        }

        public bool TryBreak(out WetZone zone)
        {
            if (IsBroken)
            {
                zone = null;
                return false;
            }

            zone = new WetZone(_x, _z);
            IsBroken = true;
            return true;
        }
    }
}

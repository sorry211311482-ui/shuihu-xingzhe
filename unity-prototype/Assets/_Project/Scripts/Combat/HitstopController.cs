using System;

namespace Xingzhe.Combat
{
    /// <summary>Local combat clock. Each 60 Hz step consumes at most one frozen frame.</summary>
    public sealed class HitstopController
    {
        public int RemainingFrames { get; private set; }
        public bool IsFrozen => RemainingFrames > 0;

        public void Request(int frames)
        {
            if (frames < 0)
                throw new ArgumentOutOfRangeException(nameof(frames));

            RemainingFrames = Math.Max(RemainingFrames, frames);
        }

        /// <returns>True if this entire step is frozen, including the last 1 to 0 step.</returns>
        public bool ConsumeFrozenFrame()
        {
            if (!IsFrozen)
                return false;

            RemainingFrames--;
            return true;
        }
    }
}

using System;
using System.Collections.Generic;

namespace Xingzhe.Progression
{
    public sealed class MoveUnlockSet
    {
        // The index is the chapter number minus one. Preserve this order in save format v1.
        private static readonly string[] ByChapter =
        {
            "wusong_iron_elbow_counter",
            "wusong_blade_reversal",
            "wusong_drunken_sidestep",
            "wusong_shackle_fury",
            "wusong_blade_sweep"
        };

        internal static int ChapterCount => ByChapter.Length;
        internal int ClearedMask { get; private set; }

        public IEnumerable<string> UnlockedIds
        {
            get
            {
                for (int i = 0; i < ByChapter.Length; i++)
                    if ((ClearedMask & (1 << i)) != 0)
                        yield return ByChapter[i];
            }
        }

        public bool IsUnlocked(string moveId)
        {
            int index = Array.IndexOf(ByChapter, moveId);
            return index >= 0 && (ClearedMask & (1 << index)) != 0;
        }

        internal bool UnlockChapter(int chapter)
        {
            if (chapter < 1 || chapter > ChapterCount)
                throw new ArgumentOutOfRangeException(nameof(chapter));
            int flag = 1 << (chapter - 1);
            if ((ClearedMask & flag) != 0)
                return false;
            ClearedMask |= flag;
            return true;
        }
    }
}

#if UNITY_5_3_OR_NEWER
using UnityEngine;

namespace Xingzhe.Arena
{
    public sealed partial class JingyanggangDriver
    {
        public ChapterStage CurrentChapterStage => run.Stage;
        public float CurrentWineAmount => run.Wine;

        // True while the player is on the Jingyanggang ridge (including the post-fight Hunter talk at z=44)
        // before descending to Yanggu Town (x=100) or Guandao Highway (x=260).
        public bool IsInJingyanggangZone =>
            !TownPreview &&
            (road == Road.Off || road == Road.Hunter) &&
            (Hero == null || Hero.position.x < 50f);
    }
}
#endif

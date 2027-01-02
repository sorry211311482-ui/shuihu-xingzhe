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

        public bool IsInGuandaoZone =>
            road == Road.Highway ||
            (Route != null && Route.gameObject.activeInHierarchy) ||
            (Hero != null && Hero.position.x > 180f);

        public bool IsInYangguZone => !IsInJingyanggangZone && !IsInGuandaoZone;

        public bool IsInYangguMarketRoad => road == Road.Market || StreetPreview;

        public bool IsInYangguIndoorZone =>
            IsInYangguZone && ((road == Road.Market && Inside) || (Hero != null && Hero.position.x >= 120f));
    }
}
#endif

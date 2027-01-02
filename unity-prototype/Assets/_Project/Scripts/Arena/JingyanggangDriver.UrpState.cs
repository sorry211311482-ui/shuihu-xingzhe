#if UNITY_5_3_OR_NEWER
using UnityEngine;

namespace Xingzhe.Arena
{
    public sealed partial class JingyanggangDriver
    {
        public ChapterStage CurrentChapterStage => run.Stage;
        public float CurrentWineAmount => run.Wine;

        // True while the player or active camera is on the Jingyanggang ridge (x < 65, including post-fight Hunter talk at z=44)
        // before descending to Yanggu Town (x=100..130) or Guandao Highway (x=260).
        public bool IsInJingyanggangZone =>
            (Hero != null && Hero.position.x < 65f) ||
            (!TownPreview && (road == Road.Off || road == Road.Hunter) && (Hero == null || Hero.position.x < 65f));

        public bool IsInGuandaoZone =>
            road == Road.Highway ||
            (Route != null && Route.gameObject.activeInHierarchy) ||
            (Hero != null && Hero.position.x > 180f);

        public bool IsInYangguZone =>
            !IsInJingyanggangZone &&
            !IsInGuandaoZone &&
            (Hero == null || (Hero.position.x >= 65f && Hero.position.x <= 180f)) &&
            (View == null || (View.position.x >= 65f && View.position.x <= 180f));

        public bool IsInYangguMarketRoad => road == Road.Market || StreetPreview;

        public bool IsInYangguIndoorZone =>
            IsInYangguZone && ((road == Road.Market && Inside) || (Hero != null && Hero.position.x >= 120f));
    }
}
#endif

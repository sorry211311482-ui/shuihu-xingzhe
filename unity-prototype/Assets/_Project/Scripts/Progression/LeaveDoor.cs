using System;

namespace Xingzhe.Progression
{
    // Keep Dinner as the checkpoint until the 30s morning departure finishes or is skipped.
    public sealed class LeaveDoor
    {
        public const float Duration = 30f;
        public const float CrackShotStart = 19f;
        public const float CrackShotEnd = 25f;

        public bool Playing { get; private set; }
        public float Time { get; private set; }

        public bool Begin(YangguJourney journey)
        {
            if (Playing || journey == null || !journey.RoadClear || journey.StreetStep != Street.Dinner)
                return false;
            Time = 0f;
            Playing = true;
            return true;
        }

        public bool Step(YangguJourney journey, float seconds, bool skip)
        {
            if (!Playing || journey == null) return false;
            Time += Math.Max(0f, seconds);
            if (!skip && Time < Duration) return false;
            Playing = false;
            return journey.AdvanceStreet(Street.Dinner);
        }

        public void Abort()
        {
            Playing = false;
            Time = 0f;
        }

        public string Subtitle
        {
            get
            {
                if (!Playing) return "";
                if (Time >= 1.0f && Time < 4.3f) return "差役：武都头！县里等着你领差呢！";
                if (Time >= 5.4f && Time < 8.7f) return "武松：哥哥，等我回来再出摊。";
                if (Time >= 10.5f && Time < 12.8f) return "武大：那你几时回？";
                if (Time >= 14.4f && Time < 17.8f) return "武松：办完就回。莫候我吃饭。";
                if (Time >= 19.5f && Time < 24.6f) return "武大：门给你留着。你夜里回来，敲门又怕吵我。";
                return "";
            }
        }
    }
}

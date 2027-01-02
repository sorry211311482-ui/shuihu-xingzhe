using System;

namespace Xingzhe.Progression
{
    // Keep Kitchen as the checkpoint until the 50s performance finishes or is skipped.
    public sealed class Chopsticks
    {
        public const float Duration = 50f;
        public const float T1StartTime = 46f;
        public const float UndeliveredVoiceEnd = 42.1f;
        public const float DeliveredVoiceEnd = 44.6f;

        public bool Playing { get; private set; }
        public float Time { get; private set; }
        public bool Delivered { get; private set; }

        public bool Begin(YangguJourney journey)
        {
            if (Playing || journey == null || !journey.RoadClear || journey.StreetStep != Street.Kitchen)
                return false;
            Time = 0f;
            // Accepted-but-undelivered errands must take the undelivered branch.
            Delivered = journey.Delivered;
            Playing = true;
            return true;
        }

        public bool Step(YangguJourney journey, float seconds, bool skip)
        {
            if (!Playing || journey == null) return false;
            Time += Math.Max(0f, seconds);
            if (!skip && Time < Duration) return false;
            Playing = false;
            return journey.AdvanceStreet(Street.Kitchen);
        }

        public void Abort()
        {
            Playing = false;
            Time = 0f;
        }

        public bool InT1Shot => Playing && Time >= T1StartTime;

        public bool WuDaSpeaking =>
            Playing && ((Time >= 11.0f && Time < 13.2f) ||
                        (Time >= 30.6f && Time < 32.4f) ||
                        (Time >= 40.8f && Time < (Delivered ? DeliveredVoiceEnd : UndeliveredVoiceEnd)));

        public bool WuDaChewing =>
            Playing && !Delivered && Time >= UndeliveredVoiceEnd && Time < T1StartTime;

        public string Subtitle
        {
            get
            {
                if (!Playing) return "";
                if (Time >= 5.7f && Time < 8.6f) return "武松：哥，你这只都磕了。";
                if (Time >= 11.0f && Time < 13.2f) return "武大：这边好着呢。";
                if (Time >= 15.6f && Time < 18.7f) return "潘金莲：碗有了，叫二叔拿手吃？";
                if (Time >= 25.5f && Time < 28.8f) return "武松：你怎知我今日回来？";
                if (Time >= 30.6f && Time < 32.4f) return "武大：我哪知道。";
                if (Time >= 34.5f && Time < 39.4f) return "潘金莲：这双筷子，他搬了两回家都没舍得使。";
                if (Time >= 40.8f && Time < 44.8f)
                    return Delivered ? "武大：明儿叫他再给你钉两颗掌钉。" : "武大：这只馅足。";
                return "";
            }
        }
    }
}

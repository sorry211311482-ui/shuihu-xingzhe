namespace Xingzhe.Progression
{
    // Keep Crowd as the checkpoint until the final shot or an explicit skip.
    public sealed class Reunion
    {
        public const float Duration=20;
        public bool Playing { get; private set; }
        public float Time { get; private set; }

        public bool Begin(YangguJourney journey)
        {
            if(Playing || journey.StreetStep!=Street.Crowd || !journey.RoadClear) return false;
            Time=0;
            Playing=true;
            return true;
        }

        public bool Step(YangguJourney journey,float seconds,bool skip)
        {
            if(!Playing) return false;
            Time+=System.Math.Max(0,seconds);
            if(!skip && Time<Duration) return false;
            Playing=false;
            return journey.AdvanceStreet(Street.Crowd);
        }

        public string Subtitle
        {
            get
            {
                if(!Playing || Time<.4f) return "";
                if(Time<2.4f) return "街坊    武二郎！";
                if(Time<4.7f) return "武大    二郎……";
                if(Time<5.5f) return "";
                if(Time<7.5f) return "武大    二郎！";
                if(Time<8.4f) return "";
                if(Time<10.3f) return "武松    哥哥？";
                if(Time<12.9f) return "武大    我叫你三条街了。";
                if(Time<15.9f) return "武松    满街都在叫，偏你这一声轻。";
                if(Time<17.8f) return "武大    那你还听得见？";
                return Time<19.6f ? "武松    听得见。" : "";
            }
        }
    }
}

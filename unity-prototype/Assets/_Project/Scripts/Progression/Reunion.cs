namespace Xingzhe.Progression
{
    // Keep Crowd as the checkpoint until the final shot or an explicit skip.
    public sealed class Reunion
    {
        public const float Duration=35;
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
                if(!Playing) return "";
                if(Time>=1.0f && Time<2.5f) return "街坊：武都头！";
                if(Time>=2.65f && Time<4.5f) return "街坊：打虎的那位！";
                if(Time>=5.1f && Time<6.5f) return "人声里：二郎。";
                if(Time>=9.5f && Time<10.95f) return "人声里：二郎！";
                if(Time>=17.2f && Time<18.8f) return "武松：哥哥？";
                if(Time>=21.1f && Time<23.75f) return "武大：我叫你三条街了。";
                if(Time>=25.5f && Time<27.4f) return "武大：手给我瞧瞧。";
                if(Time>=30.5f && Time<32.4f) return "武松：还挑得动。";
                return "";
            }
        }
    }
}

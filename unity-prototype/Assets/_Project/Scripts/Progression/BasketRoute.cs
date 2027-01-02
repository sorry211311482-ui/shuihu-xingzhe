namespace Xingzhe.Progression
{
    public enum BasketAction { None, Offer, Deliver, Unload }

    public static class BasketRoute
    {
        public static float Resume(YangguJourney journey)
            => journey.Delivered ? 64 : journey.Offered ? 60 : 57;

        public static BasketAction At(YangguJourney journey,float z)
        {
            if(journey.StreetStep!=Street.Carry) return BasketAction.None;
            if(z>=71) return BasketAction.Unload;
            if(z>=58 && z<=61 && !journey.Offered) return BasketAction.Offer;
            if(z>=63 && z<=65 && journey.Offered && !journey.Delivered) return BasketAction.Deliver;
            return BasketAction.None;
        }
    }
}

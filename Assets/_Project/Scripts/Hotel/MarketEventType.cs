using HotelTycoon.Core;

namespace HotelTycoon.Hotel
{
    public enum MarketEventType
    {
        None = 0,
        WeekendGetaway = 1,
        BusinessConference = 2,
        CityFestival = 3,
        HeavyStorm = 4
    }

    public static class MarketEventRules
    {
        public static decimal RateMultiplier(this MarketEventType marketEvent)
        {
            return marketEvent switch
            {
                MarketEventType.WeekendGetaway => 1.15m,
                MarketEventType.BusinessConference => 1.25m,
                MarketEventType.CityFestival => 1.35m,
                MarketEventType.HeavyStorm => 0.80m,
                _ => 1.00m
            };
        }

        public static float DemandMultiplier(this MarketEventType marketEvent)
        {
            return marketEvent switch
            {
                MarketEventType.WeekendGetaway => 1.20f,
                MarketEventType.BusinessConference => 1.30f,
                MarketEventType.CityFestival => 1.40f,
                MarketEventType.HeavyStorm => 0.70f,
                _ => 1.00f
            };
        }

        public static string LocalizationKey(this MarketEventType marketEvent)
        {
            return marketEvent switch
            {
                MarketEventType.WeekendGetaway => LocKeys.EventWeekendGetaway,
                MarketEventType.BusinessConference => LocKeys.EventBusinessConference,
                MarketEventType.CityFestival => LocKeys.EventCityFestival,
                MarketEventType.HeavyStorm => LocKeys.EventHeavyStorm,
                _ => LocKeys.EventNone
            };
        }
    }
}

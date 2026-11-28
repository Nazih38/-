using System;
using HotelTycoon.Core;

namespace HotelTycoon.Hotel
{
    public enum SeasonType
    {
        Low = 0,
        Shoulder = 1,
        Peak = 2
    }

    public static class SeasonRules
    {
        public const int DefaultDaysPerSeason = 7;

        public static SeasonType ForDay(int day, int daysPerSeason = DefaultDaysPerSeason)
        {
            int safeDay = Math.Max(1, day);
            int span = Math.Max(1, daysPerSeason);
            int cycleIndex = ((safeDay - 1) / span) % 3;

            // Days 1..7 start in Shoulder (1.00x) so early-game tutorial/MVP days stay neutral.
            return cycleIndex switch
            {
                0 => SeasonType.Shoulder,
                1 => SeasonType.Peak,
                _ => SeasonType.Low
            };
        }

        public static decimal RateMultiplier(this SeasonType season)
        {
            return season switch
            {
                SeasonType.Low => 0.85m,
                SeasonType.Peak => 1.30m,
                _ => 1.00m
            };
        }

        public static float DemandMultiplier(this SeasonType season)
        {
            return season switch
            {
                SeasonType.Low => 0.80f,
                SeasonType.Peak => 1.25f,
                _ => 1.00f
            };
        }

        public static string LocalizationKey(this SeasonType season)
        {
            return season switch
            {
                SeasonType.Low => LocKeys.SeasonLow,
                SeasonType.Peak => LocKeys.SeasonPeak,
                _ => LocKeys.SeasonShoulder
            };
        }
    }
}

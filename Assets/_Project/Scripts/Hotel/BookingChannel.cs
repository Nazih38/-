using HotelTycoon.Core;

namespace HotelTycoon.Hotel
{
    /// <summary>
    /// Where a reservation came from. Walk-ins keep the whole room rate; OTA bookings
    /// pay a commission that is deducted from the stay's cash and shown as its own
    /// line in the night audit.
    /// </summary>
    public enum BookingChannel
    {
        WalkIn = 0,
        OtaBookNow = 1
    }

    public static class BookingChannelRules
    {
        /// <summary>Commission taken by BookNow on room revenue (10%).</summary>
        public const decimal OtaCommissionRate = 0.10m;

        public static decimal CommissionRate(this BookingChannel channel)
        {
            return channel == BookingChannel.OtaBookNow ? OtaCommissionRate : 0m;
        }

        /// <summary>Commission on a gross amount, rounded to whole cents.</summary>
        public static decimal CommissionOn(this BookingChannel channel, decimal gross)
        {
            if (gross <= 0m)
            {
                return 0m;
            }

            return decimal.Round(gross * channel.CommissionRate(), 2, System.MidpointRounding.AwayFromZero);
        }

        public static string ToLocKey(this BookingChannel channel)
        {
            return channel == BookingChannel.OtaBookNow ? LocKeys.ChannelOta : LocKeys.ChannelWalkIn;
        }
    }
}

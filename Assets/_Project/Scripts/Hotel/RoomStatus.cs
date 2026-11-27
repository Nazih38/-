using HotelTycoon.Core;

namespace HotelTycoon.Hotel
{
    /// <summary>Lifecycle of a room. Only HotelManager should move rooms between states.</summary>
    public enum RoomStatus
    {
        Vacant = 0,
        Occupied = 1,
        NeedsCleaning = 2,
        UnderMaintenance = 3
    }

    public enum RoomType
    {
        Single = 0,
        Double = 1,
        Suite = 2
    }

    /// <summary>
    /// Maps domain enums to localization keys. UI code calls these instead of
    /// hard-coding English strings, so Arabic support comes for free.
    /// </summary>
    public static class RoomStatusExtensions
    {
        public static string ToLocKey(this RoomStatus status)
        {
            switch (status)
            {
                case RoomStatus.Occupied:
                    return LocKeys.RoomStatusOccupied;
                case RoomStatus.NeedsCleaning:
                    return LocKeys.RoomStatusNeedsCleaning;
                case RoomStatus.UnderMaintenance:
                    return LocKeys.RoomStatusUnderMaintenance;
                default:
                    return LocKeys.RoomStatusVacant;
            }
        }

        public static string ToLocKey(this RoomType roomType)
        {
            switch (roomType)
            {
                case RoomType.Single:
                    return LocKeys.RoomTypeSingle;
                case RoomType.Suite:
                    return LocKeys.RoomTypeSuite;
                default:
                    return LocKeys.RoomTypeDouble;
            }
        }
    }
}

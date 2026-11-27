using System;
using HotelTycoon.Core;

namespace HotelTycoon.Hotel
{
    /// <summary>
    /// Numbers produced by one night audit. A plain serializable payload so the
    /// audit UI (and later, analytics or newspapers) can consume it without pulling
    /// data out of HotelManager.
    /// </summary>
    [Serializable]
    public sealed class NightAuditReport
    {
        public int day;
        public int occupiedRooms;
        public int totalRooms;
        public int guestsInHouse;
        public int roomNights;
        public double roomRevenue;

        public decimal RoomRevenue => (decimal)roomRevenue;

        public float OccupancyRatio =>
            totalRooms <= 0 ? 0f : (float)occupiedRooms / totalRooms;

        public NightAuditReport()
        {
        }

        public NightAuditReport(int day, int occupiedRooms, int totalRooms, int guestsInHouse, int roomNights, decimal roomRevenue)
        {
            this.day = day;
            this.occupiedRooms = occupiedRooms;
            this.totalRooms = totalRooms;
            this.guestsInHouse = guestsInHouse;
            this.roomNights = roomNights;
            this.roomRevenue = (double)roomRevenue;
        }

        public string GetFormattedRevenue()
        {
            return CurrencyFormatter.Format(RoomRevenue);
        }
    }
}

using System;
using HotelTycoon.Core;
using UnityEngine;

namespace HotelTycoon.Hotel
{
    /// <summary>
    /// Numbers produced by one night audit. A plain serializable payload so the
    /// audit UI (and later, analytics or newspapers) can consume it without pulling
    /// data out of HotelManager.
    ///
    /// The KPI definitions follow hotel practice:
    ///   Occupancy = occupied rooms / sellable rooms (rooms out of order are excluded)
    ///   ADR       = room revenue / room nights sold
    ///   RevPAR    = room revenue / sellable rooms
    ///   Net       = room revenue + extras - maintenance - OTA commissions
    /// </summary>
    [Serializable]
    public sealed class NightAuditReport
    {
        public int day;
        public int occupiedRooms;
        public int totalRooms;

        [Tooltip("Rooms that could actually be sold tonight (all rooms minus out-of-order).")]
        public int sellableRooms;

        public int guestsInHouse;
        public int roomNights;
        public double roomRevenue;
        public double extrasRevenue;
        public double commission;
        public double maintenanceCosts;

        public decimal RoomRevenue => (decimal)roomRevenue;
        public decimal ExtrasRevenue => (decimal)extrasRevenue;
        public decimal Commission => (decimal)commission;
        public decimal MaintenanceCosts => (decimal)maintenanceCosts;

        /// <summary>Rooms that could be sold. Falls back to the room count for old payloads.</summary>
        public int SellableRooms => sellableRooms > 0 ? sellableRooms : totalRooms;

        public float OccupancyRatio =>
            SellableRooms <= 0 ? 0f : (float)occupiedRooms / SellableRooms;

        /// <summary>Average Daily Rate: what one sold room night actually earned.</summary>
        public decimal Adr => roomNights <= 0 ? 0m : RoomRevenue / roomNights;

        /// <summary>Revenue per available room, including rooms that stayed empty.</summary>
        public decimal RevPar => SellableRooms <= 0 ? 0m : RoomRevenue / SellableRooms;

        public decimal NetProfit => RoomRevenue + ExtrasRevenue - MaintenanceCosts - Commission;

        public NightAuditReport()
        {
        }

        public NightAuditReport(int day, int occupiedRooms, int totalRooms, int guestsInHouse, int roomNights,
            decimal roomRevenue)
            : this(day, occupiedRooms, totalRooms, totalRooms, guestsInHouse, roomNights, roomRevenue, 0m, 0m, 0m)
        {
        }

        public NightAuditReport(
            int day,
            int occupiedRooms,
            int totalRooms,
            int sellableRooms,
            int guestsInHouse,
            int roomNights,
            decimal roomRevenue,
            decimal extrasRevenue,
            decimal commission,
            decimal maintenanceCosts)
        {
            this.day = day;
            this.occupiedRooms = occupiedRooms;
            this.totalRooms = totalRooms;
            this.sellableRooms = sellableRooms;
            this.guestsInHouse = guestsInHouse;
            this.roomNights = roomNights;
            this.roomRevenue = (double)roomRevenue;
            this.extrasRevenue = (double)extrasRevenue;
            this.commission = (double)commission;
            this.maintenanceCosts = (double)maintenanceCosts;
        }

        public string GetFormattedRevenue()
        {
            return CurrencyFormatter.Format(RoomRevenue);
        }
    }
}

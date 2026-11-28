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
    ///   Net       = room revenue + extras - maintenance - commissions - payroll - utilities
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

        [Tooltip("Daily wages actually paid at this audit (Phase 3).")]
        public double payrollCosts;

        [Tooltip("Base utility fee plus per-occupied-room usage for the day (Phase 3).")]
        public double utilityCosts;

        public decimal RoomRevenue => (decimal)roomRevenue;
        public decimal ExtrasRevenue => (decimal)extrasRevenue;
        public decimal Commission => (decimal)commission;
        public decimal MaintenanceCosts => (decimal)maintenanceCosts;
        public decimal PayrollCosts => (decimal)payrollCosts;
        public decimal UtilityCosts => (decimal)utilityCosts;

        /// <summary>Every operating cost booked today, for a quick one-glance figure.</summary>
        public decimal TotalCosts => MaintenanceCosts + Commission + PayrollCosts + UtilityCosts;

        /// <summary>Rooms that could be sold. Falls back to the room count for old payloads.</summary>
        public int SellableRooms => sellableRooms > 0 ? sellableRooms : totalRooms;

        public float OccupancyRatio =>
            SellableRooms <= 0 ? 0f : (float)occupiedRooms / SellableRooms;

        /// <summary>Average Daily Rate: what one sold room night actually earned.</summary>
        public decimal Adr => roomNights <= 0 ? 0m : RoomRevenue / roomNights;

        /// <summary>Revenue per available room, including rooms that stayed empty.</summary>
        public decimal RevPar => SellableRooms <= 0 ? 0m : RoomRevenue / SellableRooms;

        public decimal NetProfit =>
            RoomRevenue + ExtrasRevenue - MaintenanceCosts - Commission - PayrollCosts - UtilityCosts;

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
            : this(day, occupiedRooms, totalRooms, sellableRooms, guestsInHouse, roomNights,
                roomRevenue, extrasRevenue, commission, maintenanceCosts, 0m, 0m)
        {
        }

        /// <summary>Full Phase 3 P&L constructor, including payroll and utilities.</summary>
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
            decimal maintenanceCosts,
            decimal payrollCosts,
            decimal utilityCosts)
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
            this.payrollCosts = (double)payrollCosts;
            this.utilityCosts = (double)utilityCosts;
        }

        public string GetFormattedRevenue()
        {
            return CurrencyFormatter.Format(RoomRevenue);
        }
    }
}

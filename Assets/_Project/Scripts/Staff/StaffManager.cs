using System;
using System.Collections.Generic;
using HotelTycoon.AI;
using HotelTycoon.Core;
using HotelTycoon.Hotel;
using HotelTycoon.Housekeeping;
using UnityEngine;

namespace HotelTycoon.Staff
{
    /// <summary>
    /// Owns hiring, firing and the daily payroll. It is wired by GameManager (the only
    /// composition root) and pushes each role's effect into the manager that owns it:
    ///
    ///   Housekeeper     -> HousekeepingManager: 50% faster cleaning, auto-inspection
    ///   Receptionist    -> HotelManager:        50% slower patience decay, auto check-in
    ///   MaintenanceTech -> HousekeepingManager: 50% faster repairs, $150 -> $100 call-out
    ///
    /// Money only ever moves through EconomyManager; this class never edits a balance
    /// by hand and never talks to the save file.
    /// </summary>
    public sealed class StaffManager : MonoBehaviour, ISaveable
    {
        [Header("Wages")]
        [Tooltip("Allow more than one person per role (debug). The design is one each.")]
        [SerializeField] private bool _allowDuplicateRoles;

        private readonly List<StaffData> _staff = new List<StaffData>();

        private HotelManager _hotel;
        private EconomyManager _economy;
        private HousekeepingManager _housekeeping;

        public IReadOnlyList<StaffData> Staff => _staff;
        public int StaffCount => _staff.Count;
        public int MaxStaff => StaffCatalog.MaxStaff;

        /// <summary>What the next 03:00 payroll will cost with the current roster.</summary>
        public decimal DailyPayroll
        {
            get
            {
                decimal total = 0m;
                for (int i = 0; i < _staff.Count; i++)
                {
                    if (_staff[i] != null)
                    {
                        total += _staff[i].DailyWage;
                    }
                }

                return total;
            }
        }

        public event Action<StaffData> StaffHired;
        public event Action<StaffData> StaffFired;
        public event Action StaffChanged;

        public void Initialize(HotelManager hotel, EconomyManager economy, HousekeepingManager housekeeping)
        {
            _hotel = hotel;
            _economy = economy;
            _housekeeping = housekeeping;

            ApplyEffects();
        }

        public bool IsHired(StaffRole role)
        {
            return Find(role) != null;
        }

        /// <summary>
        /// Hires one person for a role. Returns false when the role is invalid, already
        /// taken or the roster is full. There is no hiring fee: wages are the cost.
        /// </summary>
        public bool TryHire(StaffRole role)
        {
            StaffDefinition definition = StaffCatalog.DefinitionOf(role);
            if (definition == null || _staff.Count >= StaffCatalog.MaxStaff)
            {
                return false;
            }

            if (!_allowDuplicateRoles && IsHired(role))
            {
                return false;
            }

            StaffData hire = new StaffData(role, definition.DailyWage, _hotel != null ? _hotel.CurrentDay : 1);
            _staff.Add(hire);

            ApplyEffects();
            StaffHired?.Invoke(hire);
            StaffChanged?.Invoke();
            return true;
        }

        public bool TryFire(StaffRole role)
        {
            StaffData existing = Find(role);
            if (existing == null)
            {
                return false;
            }

            _staff.Remove(existing);

            ApplyEffects();
            StaffFired?.Invoke(existing);
            StaffChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Pays everyone at the 03:00 audit. Mandatory cost: it uses EconomyManager's
        /// ChargeUpTo so a hotel that cannot cover the wage bill pays what it has
        /// instead of silently keeping the money. Returns the amount actually paid.
        /// </summary>
        public decimal ProcessDailyPayroll()
        {
            decimal paid = 0m;

            for (int i = 0; i < _staff.Count; i++)
            {
                StaffData employee = _staff[i];
                if (employee == null)
                {
                    continue;
                }

                decimal wage = employee.DailyWage;
                if (wage <= 0m || _economy == null)
                {
                    continue;
                }

                paid += _economy.ChargeUpTo(wage, TransactionCategory.Payroll,
                    "Payroll · " + employee.LocKey);
            }

            return paid;
        }

        /// <summary>
        /// Receptionist automation. With a receptionist on the desk, every valid waiting
        /// guest is checked into a matching vacant room without the player clicking.
        /// All rules still run through HotelManager.TryCheckIn (blacklist, capacity,
        /// budget), so automation can never bypass a front-desk rule.
        /// </summary>
        public int ProcessFrontDeskQueue()
        {
            if (!IsHired(StaffRole.Receptionist) || _hotel == null || _hotel.WaitingGuestCount == 0)
            {
                return 0;
            }

            List<GuestData> waiting = new List<GuestData>();
            List<RoomController> vacant = new List<RoomController>();
            _hotel.CopyWaitingGuests(waiting);
            _hotel.CopyVacantRooms(vacant);

            int checkedIn = 0;

            for (int i = 0; i < waiting.Count; i++)
            {
                GuestData guest = waiting[i];
                RoomController room = FindRoomFor(guest, vacant);
                if (room == null)
                {
                    continue;
                }

                if (!_hotel.TryCheckIn(guest, room, out CheckInFailureReason _))
                {
                    continue;
                }

                vacant.Remove(room);
                checkedIn++;
            }

            return checkedIn;
        }

        /// <summary>Pushes the current roster into the managers that implement the effects.</summary>
        public void ApplyEffects()
        {
            bool housekeeper = IsHired(StaffRole.Housekeeper);
            bool receptionist = IsHired(StaffRole.Receptionist);
            bool technician = IsHired(StaffRole.MaintenanceTech);

            if (_housekeeping != null)
            {
                _housekeeping.SetHousekeeperHired(housekeeper);
                _housekeeping.SetMaintenanceTechHired(technician);
            }

            if (_hotel != null)
            {
                _hotel.SetReceptionistHired(receptionist);
            }
        }

        // ----- Queries -------------------------------------------------------

        private StaffData Find(StaffRole role)
        {
            for (int i = 0; i < _staff.Count; i++)
            {
                if (_staff[i] != null && _staff[i].Role == role)
                {
                    return _staff[i];
                }
            }

            return null;
        }

        private RoomController FindRoomFor(GuestData guest, List<RoomController> vacant)
        {
            if (guest == null)
            {
                return null;
            }

            for (int i = 0; i < vacant.Count; i++)
            {
                RoomController room = vacant[i];
                if (room == null || room.Status != RoomStatus.Vacant || !room.Data.isEnabled)
                {
                    continue;
                }

                if (room.MaxOccupancy < guest.partySize)
                {
                    continue;
                }

                if (_hotel.EffectiveGuestBudget(guest) < room.NightlyRate * guest.nights)
                {
                    continue;
                }

                return room;
            }

            return null;
        }

        // ----- Persistence ---------------------------------------------------

        public void WriteTo(HotelSaveData data)
        {
            data.staff.Clear();

            for (int i = 0; i < _staff.Count; i++)
            {
                if (_staff[i] != null)
                {
                    data.staff.Add(_staff[i]);
                }
            }
        }

        public void ReadFrom(HotelSaveData data)
        {
            _staff.Clear();

            if (data.staff != null)
            {
                for (int i = 0; i < data.staff.Count && _staff.Count < StaffCatalog.MaxStaff; i++)
                {
                    StaffData employee = data.staff[i];
                    if (employee == null)
                    {
                        continue;
                    }

                    employee.Sanitize();
                    if (employee.Role == StaffRole.None || IsHired(employee.Role))
                    {
                        continue;
                    }

                    _staff.Add(employee);
                }
            }

            ApplyEffects();
            StaffChanged?.Invoke();
        }
    }
}

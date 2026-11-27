using System;
using System.Collections.Generic;
using HotelTycoon.AI;
using HotelTycoon.Core;
using UnityEngine;

namespace HotelTycoon.Hotel
{
    public enum CheckInFailureReason
    {
        None = 0,
        NoGuest,
        NoRoom,
        RoomNotAvailable,
        PartyTooLarge,
        GuestNotWaiting,
        CannotAfford
    }

    /// <summary>
    /// Domain owner of rooms, occupancy and the guest ledger.
    ///
    /// It is the only class allowed to move a guest through check-in / check-out and
    /// the only one that raises revenue events; EconomyManager is wired to those events
    /// by GameManager. It has no UI, camera, input or save-file knowledge, which keeps
    /// it testable and keeps the front desk screens replaceable.
    /// </summary>
    public sealed class HotelManager : MonoBehaviour, ISaveable
    {
        [Header("Rooms")]
        [Tooltip("Parent of every RoomController. Defaults to this transform.")]
        [SerializeField] private Transform _roomsRoot;

        [Header("Rules")]
        [SerializeField, Min(1)] private int _maxGuestsInHouse = 8;

        private readonly List<RoomController> _rooms = new List<RoomController>();
        private readonly List<GuestAI> _arrivingGuests = new List<GuestAI>();
        private readonly List<GuestData> _waitingGuests = new List<GuestData>();
        private readonly Dictionary<string, GuestData> _activeGuests = new Dictionary<string, GuestData>();

        private decimal _roomRevenueSinceAudit;
        private int _roomNightsSinceAudit;

        public IReadOnlyList<RoomController> Rooms => _rooms;
        public int TotalRoomCount => _rooms.Count;
        public int VacantRoomCount { get; private set; }
        public int OccupiedRoomCount { get; private set; }
        public int GuestsInHouseCount { get; private set; }
        public int WaitingGuestCount => _waitingGuests.Count;
        public int MaxGuestsInHouse => _maxGuestsInHouse;

        public bool CanAcceptGuests => VacantRoomCount > 0 && GuestsInHouseCount < _maxGuestsInHouse;

        public float OccupancyRatio =>
            TotalRoomCount <= 0 ? 0f : (float)OccupiedRoomCount / TotalRoomCount;

        public decimal AverageNightlyRate
        {
            get
            {
                decimal total = 0m;
                int count = 0;

                for (int i = 0; i < _rooms.Count; i++)
                {
                    RoomController room = _rooms[i];
                    if (room != null && room.Data.isEnabled)
                    {
                        total += room.NightlyRate;
                        count++;
                    }
                }

                return count == 0 ? 0m : total / count;
            }
        }

        /// <summary>previousStatus, newStatus. Mirrors RoomController for non-UI listeners.</summary>
        public event Action<RoomController, RoomStatus, RoomStatus> RoomStatusChanged;

        /// <summary>A guest reached the hotel and is waiting (or was restored from a save).</summary>
        public event Action<GuestData> GuestRegistered;
        public event Action<GuestData, RoomController> GuestCheckedIn;
        public event Action<GuestData, RoomController> GuestCheckedOut;

        /// <summary>amount, description. GameManager forwards this to EconomyManager.</summary>
        public event Action<decimal, string> RevenueGenerated;

        public event Action<NightAuditReport> NightAuditCompleted;

        /// <summary>Room, issue localization key. GameManager forwards this to HousekeepingManager.</summary>
        public event Action<RoomController, string> MaintenanceRequested;

        /// <summary>Coarse "something changed" signal for UI refreshes (not per frame).</summary>
        public event Action HotelStateChanged;

        public void Initialize()
        {
            for (int i = 0; i < _rooms.Count; i++)
            {
                UnsubscribeRoom(_rooms[i]);
            }

            _rooms.Clear();
            Transform root = _roomsRoot != null ? _roomsRoot : transform;
            RoomController[] found = root.GetComponentsInChildren<RoomController>(true);

            for (int i = 0; i < found.Length; i++)
            {
                RoomController room = found[i];
                if (room == null)
                {
                    continue;
                }

                room.Data.EnsureId();
                SubscribeRoom(room);
                _rooms.Add(room);
            }

            _rooms.Sort((left, right) => string.CompareOrdinal(left.RoomNumber, right.RoomNumber));

            _activeGuests.Clear();
            _arrivingGuests.Clear();
            _waitingGuests.Clear();
            _roomRevenueSinceAudit = 0m;
            _roomNightsSinceAudit = 0;

            RefreshState();
        }

        private void SubscribeRoom(RoomController room)
        {
            room.StatusChanged += HandleRoomStatusChanged;
            room.MaintenanceRequested += HandleRoomMaintenanceRequested;
        }

        private void UnsubscribeRoom(RoomController room)
        {
            if (room == null)
            {
                return;
            }

            room.StatusChanged -= HandleRoomStatusChanged;
            room.MaintenanceRequested -= HandleRoomMaintenanceRequested;
        }

        // ----- Guest flow ----------------------------------------------------

        /// <summary>
        /// Called by GameManager when a spawned (or restored) guest reaches the lobby.
        /// Idempotent: restoring a save re-registers guests that were already in house.
        /// </summary>
        public void RegisterArrivingGuest(GuestAI guestAI)
        {
            if (guestAI == null || guestAI.Data == null)
            {
                return;
            }

            GuestData data = guestAI.Data;
            _activeGuests[data.guestId] = data;

            if (data.state == GuestState.Waiting && !_arrivingGuests.Contains(guestAI))
            {
                _arrivingGuests.Add(guestAI);
            }

            RefreshState();
            GuestRegistered?.Invoke(data);
        }

        /// <summary>Removes a guest from the books once its body has left the property.</summary>
        public void UnregisterGuest(GuestData guest)
        {
            if (guest == null)
            {
                return;
            }

            _activeGuests.Remove(guest.guestId);

            for (int i = _arrivingGuests.Count - 1; i >= 0; i--)
            {
                GuestAI ai = _arrivingGuests[i];
                if (ai == null || ai.Data == null || ai.Data.guestId == guest.guestId)
                {
                    _arrivingGuests.RemoveAt(i);
                }
            }

            RefreshState();
        }

        /// <summary>
        /// Validates and performs a front-desk check-in. The stay is prepaid: the full
        /// room charge (rate x nights) is posted immediately, so the night audit never
        /// double-charges an occupied room. Failures return a reason enum, never a
        /// player-facing English string, so the UI can localize it.
        /// </summary>
        public bool TryCheckIn(GuestData guest, RoomController room, out CheckInFailureReason failure)
        {
            failure = CheckInFailureReason.None;

            if (guest == null)
            {
                failure = CheckInFailureReason.NoGuest;
                return false;
            }

            if (room == null)
            {
                failure = CheckInFailureReason.NoRoom;
                return false;
            }

            if (guest.state != GuestState.Waiting)
            {
                failure = CheckInFailureReason.GuestNotWaiting;
                return false;
            }

            if (!room.Data.isEnabled || room.Status != RoomStatus.Vacant)
            {
                failure = CheckInFailureReason.RoomNotAvailable;
                return false;
            }

            if (room.MaxOccupancy < guest.partySize)
            {
                failure = CheckInFailureReason.PartyTooLarge;
                return false;
            }

            decimal stayTotal = room.NightlyRate * guest.nights;
            if ((decimal)guest.budget < stayTotal)
            {
                failure = CheckInFailureReason.CannotAfford;
                return false;
            }

            room.AssignGuest(guest);
            room.SetStatus(RoomStatus.Occupied);

            guest.state = GuestState.Staying;
            guest.roomId = room.RoomId;
            guest.totalPaid += (double)stayTotal;

            _roomRevenueSinceAudit += stayTotal;
            _roomNightsSinceAudit += Mathf.Max(1, guest.nights);

            RemoveArrivingGuest(guest.guestId);
            RefreshState();

            RevenueGenerated?.Invoke(stayTotal, $"Room {room.RoomNumber} · {guest.nights} night(s)");
            GuestCheckedIn?.Invoke(guest, room);
            return true;
        }

        /// <summary>Hourly schedule hook: sends due guests to checkout.</summary>
        public void ProcessScheduledCheckOuts(int day)
        {
            for (int i = _rooms.Count - 1; i >= 0; i--)
            {
                RoomController room = _rooms[i];
                GuestData guest = room.CurrentGuest;

                if (guest == null || guest.state != GuestState.Staying)
                {
                    continue;
                }

                if (day >= guest.departureDay)
                {
                    CheckOutRoom(room, guest);
                }
            }
        }

        /// <summary>Releases a room and queues it for housekeeping.</summary>
        public bool CheckOutRoom(RoomController room, GuestData guest)
        {
            if (room == null || guest == null || room.CurrentGuest != guest)
            {
                return false;
            }

            guest.state = GuestState.CheckingOut;
            room.ClearGuest();
            room.SetStatus(RoomStatus.NeedsCleaning);

            GuestCheckedOut?.Invoke(guest, room);
            RefreshState();
            return true;
        }

        // ----- Night audit ---------------------------------------------------

        /// <summary>
        /// Builds the nightly report from state that accumulated since the previous
        /// audit. Charges were taken at check-in, so this is a read-and-report step.
        /// </summary>
        public void RunNightAudit(int day)
        {
            RefreshState();

            NightAuditReport report = new NightAuditReport(
                day,
                OccupiedRoomCount,
                TotalRoomCount,
                GuestsInHouseCount,
                _roomNightsSinceAudit,
                _roomRevenueSinceAudit);

            _roomNightsSinceAudit = 0;
            _roomRevenueSinceAudit = 0m;

            NightAuditCompleted?.Invoke(report);
        }

        // ----- Maintenance ---------------------------------------------------

        private void HandleRoomMaintenanceRequested(RoomController room, string issueKey)
        {
            if (room == null || room.Status == RoomStatus.Occupied || room.Status == RoomStatus.UnderMaintenance)
            {
                return;
            }

            // HousekeepingManager performs the affordability check and then flips status.
            MaintenanceRequested?.Invoke(room, issueKey);
        }

        // ----- Queries for UI -------------------------------------------------

        public bool TryGetRoom(string roomId, out RoomController room)
        {
            room = null;
            if (string.IsNullOrEmpty(roomId))
            {
                return false;
            }

            for (int i = 0; i < _rooms.Count; i++)
            {
                if (_rooms[i] != null && _rooms[i].RoomId == roomId)
                {
                    room = _rooms[i];
                    return true;
                }
            }

            return false;
        }

        public void CopyWaitingGuests(List<GuestData> target)
        {
            if (target == null)
            {
                return;
            }

            target.Clear();
            target.AddRange(_waitingGuests);
        }

        public void CopyVacantRooms(List<RoomController> target)
        {
            if (target == null)
            {
                return;
            }

            target.Clear();
            for (int i = 0; i < _rooms.Count; i++)
            {
                RoomController room = _rooms[i];
                if (room != null && room.IsAvailable && room.Data.isEnabled)
                {
                    target.Add(room);
                }
            }
        }

        // ----- Internal ------------------------------------------------------

        private void HandleRoomStatusChanged(RoomController room, RoomStatus previous, RoomStatus current)
        {
            RoomStatusChanged?.Invoke(room, previous, current);
            RefreshState();
        }

        private void RemoveArrivingGuest(string guestId)
        {
            for (int i = _arrivingGuests.Count - 1; i >= 0; i--)
            {
                GuestAI ai = _arrivingGuests[i];
                if (ai == null || ai.Data == null || ai.Data.guestId == guestId)
                {
                    _arrivingGuests.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Recomputes cached counts and the waiting list. Called on state transitions only,
        /// so the UI reads cheap properties instead of scanning rooms every frame.
        /// </summary>
        private void RefreshState()
        {
            int occupied = 0;
            int vacant = 0;

            for (int i = 0; i < _rooms.Count; i++)
            {
                RoomController room = _rooms[i];
                if (room == null)
                {
                    continue;
                }

                if (room.Status == RoomStatus.Occupied)
                {
                    occupied++;
                }
                else if (room.Status == RoomStatus.Vacant)
                {
                    vacant++;
                }
            }

            int guestsInHouse = 0;
            foreach (KeyValuePair<string, GuestData> pair in _activeGuests)
            {
                GuestData guest = pair.Value;
                if (guest != null && (guest.state == GuestState.Staying || guest.state == GuestState.CheckingOut))
                {
                    guestsInHouse++;
                }
            }

            OccupiedRoomCount = occupied;
            VacantRoomCount = vacant;
            GuestsInHouseCount = guestsInHouse;

            _waitingGuests.Clear();
            for (int i = _arrivingGuests.Count - 1; i >= 0; i--)
            {
                GuestAI ai = _arrivingGuests[i];
                if (ai == null || ai.Data == null)
                {
                    _arrivingGuests.RemoveAt(i);
                    continue;
                }

                if (ai.Data.state == GuestState.Waiting)
                {
                    _waitingGuests.Add(ai.Data);
                }
                else
                {
                    _arrivingGuests.RemoveAt(i);
                }
            }

            HotelStateChanged?.Invoke();
        }

        // ----- Persistence ---------------------------------------------------

        public void WriteTo(HotelSaveData data)
        {
            data.rooms.Clear();
            for (int i = 0; i < _rooms.Count; i++)
            {
                RoomController room = _rooms[i];
                if (room != null)
                {
                    data.rooms.Add(room.CaptureState());
                }
            }

            data.guests.Clear();
            foreach (KeyValuePair<string, GuestData> pair in _activeGuests)
            {
                if (pair.Value != null && pair.Value.state != GuestState.Departed)
                {
                    data.guests.Add(pair.Value);
                }
            }

            // The audit window is part of the day's books, not a UI detail.
            data.roomRevenueSinceAudit = (double)_roomRevenueSinceAudit;
            data.roomNightsSinceAudit = _roomNightsSinceAudit;
        }

        public void ReadFrom(HotelSaveData data)
        {
            _activeGuests.Clear();
            _arrivingGuests.Clear();
            _waitingGuests.Clear();

            _roomRevenueSinceAudit = (decimal)data.roomRevenueSinceAudit;
            _roomNightsSinceAudit = Mathf.Max(0, data.roomNightsSinceAudit);

            if (data.rooms != null)
            {
                for (int i = 0; i < data.rooms.Count; i++)
                {
                    RoomSaveState saved = data.rooms[i];
                    RoomController room = FindRoomForSaveState(saved);
                    if (room != null)
                    {
                        room.ApplyState(saved, null);
                    }
                }
            }

            if (data.guests != null)
            {
                for (int i = 0; i < data.guests.Count; i++)
                {
                    GuestData guest = data.guests[i];
                    if (guest == null || guest.state == GuestState.Departed)
                    {
                        continue;
                    }

                    _activeGuests[guest.guestId] = guest;

                    if (guest.state == GuestState.Staying && TryGetRoom(guest.roomId, out RoomController room))
                    {
                        room.AssignGuest(guest);
                        if (room.Status != RoomStatus.Occupied)
                        {
                            room.SetStatus(RoomStatus.Occupied);
                        }
                    }
                }
            }

            // A saved "Occupied" room with no surviving guest is inconsistent: send it to
            // housekeeping instead of leaving a permanently blocked room.
            for (int i = 0; i < _rooms.Count; i++)
            {
                RoomController room = _rooms[i];
                if (room != null && room.Status == RoomStatus.Occupied && room.CurrentGuest == null)
                {
                    room.SetStatus(RoomStatus.NeedsCleaning);
                }
            }

            RefreshState();
        }

        private RoomController FindRoomForSaveState(RoomSaveState saved)
        {
            if (saved == null)
            {
                return null;
            }

            for (int i = 0; i < _rooms.Count; i++)
            {
                RoomController room = _rooms[i];
                if (room == null)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(saved.roomId) && room.RoomId == saved.roomId)
                {
                    return room;
                }

                if (!string.IsNullOrEmpty(saved.roomNumber) && room.RoomNumber == saved.roomNumber)
                {
                    return room;
                }
            }

            return null;
        }
    }
}

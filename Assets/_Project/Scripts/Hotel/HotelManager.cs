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
        CannotAfford,

        /// <summary>The front desk refused this guest on purpose.</summary>
        GuestBlacklisted
    }

    public enum LostItemReturnResult
    {
        Returned = 0,
        NotFound = 1,
        AlreadyReturned = 2
    }

    /// <summary>
    /// Domain owner of rooms, occupancy, guest folios and the guest ledger.
    ///
    /// It is the only class allowed to move a guest through check-in / check-out and
    /// the only one that raises revenue events; EconomyManager is wired to those events
    /// by GameManager. It has no UI, camera, input or save-file knowledge, which keeps
    /// it testable and keeps the front desk screens replaceable.
    /// </summary>
    public sealed class HotelManager : MonoBehaviour, ISaveable
    {
        /// <summary>Reputation needed before the floor 2 expansion can be bought.</summary>
        public const float FloorTwoRequiredStars = 3.5f;

        [Header("Rooms")]
        [Tooltip("Parent of every RoomController. Defaults to this transform.")]
        [SerializeField] private Transform _roomsRoot;

        [Header("Rules")]
        [SerializeField, Min(1)] private int _maxGuestsInHouse = 8;

        [Header("Folios")]
        [Tooltip("Chance per in-game hour that an in-house guest posts an extra charge.")]
        [SerializeField, Range(0f, 1f)] private float _extraChargeChancePerHour = 0.35f;

        [Tooltip("Hard cap on extras per stay so one guest cannot run up an infinite bill.")]
        [SerializeField, Min(1)] private int _maxExtrasPerStay = 3;

        [Header("Lost & found")]
        [Tooltip("Reward for returning a lost item to its owner.")]
        [SerializeField, Min(0)] private double _lostItemTip = 30d;

        [Header("Reputation")]
        [Tooltip("How many recent reviews feed the rolling star rating.")]
        [SerializeField, Min(1)] private int _reviewWindow = 20;

        [Header("Daily utilities (Phase 3)")]
        [Tooltip("Flat daily utility fee charged at the 03:00 audit.")]
        [SerializeField, Min(0)] private double _utilityBaseCost = 40d;

        [Tooltip("Extra utility cost for every occupied room.")]
        [SerializeField, Min(0)] private double _utilityPerOccupiedRoom = 10d;

        private readonly List<RoomController> _rooms = new List<RoomController>();
        private readonly List<GuestAI> _arrivingGuests = new List<GuestAI>();
        private readonly List<GuestData> _waitingGuests = new List<GuestData>();
        private readonly Dictionary<string, GuestData> _activeGuests = new Dictionary<string, GuestData>();
        private readonly Dictionary<string, FolioData> _folios = new Dictionary<string, FolioData>();
        private readonly List<LostItemData> _lostItems = new List<LostItemData>();
        private readonly List<GuestReview> _reviews = new List<GuestReview>();
        private readonly List<BlacklistEntry> _blacklist = new List<BlacklistEntry>();

        private decimal _roomRevenueSinceAudit;
        private decimal _extrasSinceAudit;
        private decimal _commissionSinceAudit;
        private decimal _maintenanceSinceAudit;
        private decimal _payrollSinceAudit;
        private decimal _utilitiesSinceAudit;
        private int _roomNightsSinceAudit;

        private bool _receptionistHired;
        private bool _floorTwoUnlocked;

        // Phase 4 modifiers. PricingManager and EventManager push them in; the hotel
        // applies them to rooms and check-in rules, so neither manager touches a guest.
        private decimal _priceMultiplier = 1m;
        private float _guestBudgetMultiplier = 1f;

        private decimal _starRatingBonus;
        private float _starRating = 3f;
        private int _currentDay = 1;

        public IReadOnlyList<RoomController> Rooms => _rooms;

        /// <summary>Every room built in the scene, including the locked expansion wing.</summary>
        public int BuiltRoomCount => _rooms.Count;

        /// <summary>Rooms the hotel can actually sell tonight (locked wing excluded).</summary>
        public int TotalRoomCount
        {
            get
            {
                int enabled = 0;
                for (int i = 0; i < _rooms.Count; i++)
                {
                    if (_rooms[i] != null && _rooms[i].Data.isEnabled)
                    {
                        enabled++;
                    }
                }

                return enabled;
            }
        }
        public int VacantRoomCount { get; private set; }
        public int OccupiedRoomCount { get; private set; }
        public int GuestsInHouseCount { get; private set; }
        public int WaitingGuestCount => _waitingGuests.Count;
        public int MaxGuestsInHouse => _maxGuestsInHouse;

        /// <summary>Rooms that can be sold tonight; out-of-order rooms are excluded.</summary>
        public int SellableRoomCount { get; private set; }

        public int CurrentDay => _currentDay;

        public bool CanAcceptGuests => VacantRoomCount > 0 && GuestsInHouseCount < _maxGuestsInHouse;

        public float OccupancyRatio =>
            SellableRoomCount <= 0 ? 0f : (float)OccupiedRoomCount / SellableRoomCount;

        public decimal RoomRevenueSinceAudit => _roomRevenueSinceAudit;
        public decimal ExtrasSinceAudit => _extrasSinceAudit;
        public decimal CommissionSinceAudit => _commissionSinceAudit;
        public decimal MaintenanceSinceAudit => _maintenanceSinceAudit;
        public decimal PayrollSinceAudit => _payrollSinceAudit;
        public decimal UtilitiesSinceAudit => _utilitiesSinceAudit;

        /// <summary>Utility bill the next audit will book, based on tonight's occupancy.</summary>
        public decimal PendingUtilities =>
            (decimal)_utilityBaseCost + (decimal)_utilityPerOccupiedRoom * OccupiedRoomCount;

        /// <summary>True once the floor 2 expansion has been bought.</summary>
        public bool IsFloorTwoUnlocked => _floorTwoUnlocked;

        public bool MeetsFloorTwoStarRequirement => _starRating >= FloorTwoRequiredStars;

        public bool HasLockedExpansionRooms
        {
            get
            {
                for (int i = 0; i < _rooms.Count; i++)
                {
                    RoomController room = _rooms[i];
                    if (room != null && room.Data.isExpansionWing && !room.Data.isEnabled)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public bool CanUnlockFloorTwo =>
            !_floorTwoUnlocked && MeetsFloorTwoStarRequirement && HasLockedExpansionRooms;

        /// <summary>Guests wait twice as long when a receptionist is on the desk.</summary>
        public float PatienceMultiplier => _receptionistHired ? 2f : 1f;

        /// <summary>Hotel-wide price stance applied to every room (1 = rack rate).</summary>
        public decimal PriceMultiplier => _priceMultiplier;

        /// <summary>Tourist-wave budget boost for the current day (1 = normal).</summary>
        public float GuestBudgetMultiplier => _guestBudgetMultiplier;

        /// <summary>What this guest can actually spend today, wave boost included.</summary>
        public decimal EffectiveGuestBudget(GuestData guest)
        {
            return guest == null ? 0m : (decimal)guest.budget * (decimal)_guestBudgetMultiplier;
        }

        /// <summary>Floor of the first occupied room, or 1. Used to aim a noise penalty.</summary>
        public int FirstOccupiedFloor
        {
            get
            {
                for (int i = 0; i < _rooms.Count; i++)
                {
                    RoomController room = _rooms[i];
                    if (room != null && room.Status == RoomStatus.Occupied)
                    {
                        return room.Data.floor;
                    }
                }

                return 1;
            }
        }

        /// <summary>Rolling 1.0 - 5.0 reputation, driven by the last reviews plus tips.</summary>
        public float StarRating => _starRating;

        public IReadOnlyList<GuestReview> Reviews => _reviews;
        public IReadOnlyList<LostItemData> LostItems => _lostItems;
        public IReadOnlyList<BlacklistEntry> Blacklist => _blacklist;

        /// <summary>Tip paid for returning a lost item, in dollars.</summary>
        public decimal LostItemTip => (decimal)_lostItemTip;

        public int OpenLostItemCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _lostItems.Count; i++)
                {
                    if (_lostItems[i] != null && !_lostItems[i].returned)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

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
                        // Upgraded rooms command a higher rate, so guest budgets follow it.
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

        /// <summary>amount, description. OTA commission taken from the stay's cash.</summary>
        public event Action<decimal, string> CommissionCharged;

        /// <summary>amount, description. A returned lost item earns a tip.</summary>
        public event Action<decimal, string> TipReceived;

        /// <summary>guest, total extras. Posted when a folio is settled at check-out.</summary>
        public event Action<GuestData, decimal> FolioSettled;

        /// <summary>guest, extra type, amount. Fired when an incidental is posted.</summary>
        public event Action<GuestData, ExtraChargeType, decimal> ExtraChargePosted;

        public event Action<GuestReview> ReviewReceived;
        public event Action<float> StarRatingChanged;

        public event Action<LostItemData> LostItemRegistered;
        public event Action<LostItemData> LostItemReturned;

        public event Action<GuestData> GuestBlacklistedByDesk;
        public event Action<RoomController> RoomInspected;

        /// <summary>room, upgrade. Fired after UpgradeManager has already taken payment.</summary>
        public event Action<RoomController, RoomUpgradeType> RoomUpgraded;

        /// <summary>Raised once when the floor 2 expansion opens its extra rooms.</summary>
        public event Action FloorTwoUnlocked;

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
            _folios.Clear();
            _lostItems.Clear();
            _reviews.Clear();
            _blacklist.Clear();
            _roomRevenueSinceAudit = 0m;
            _extrasSinceAudit = 0m;
            _commissionSinceAudit = 0m;
            _maintenanceSinceAudit = 0m;
            _payrollSinceAudit = 0m;
            _utilitiesSinceAudit = 0m;
            _roomNightsSinceAudit = 0;
            _starRatingBonus = 0m;
            _starRating = 3f;
            _currentDay = 1;
            _receptionistHired = false;
            _floorTwoUnlocked = false;

            SetPriceMultiplier(1m);
            _guestBudgetMultiplier = 1f;

            RefreshState();
            RecalculateStarRating();
        }

        /// <summary>
        /// Applies a hotel-wide price to every room, including the locked expansion wing
        /// so it opens already priced correctly.
        /// </summary>
        public void SetPriceMultiplier(decimal multiplier)
        {
            _priceMultiplier = multiplier > 0m ? multiplier : 1m;

            for (int i = 0; i < _rooms.Count; i++)
            {
                if (_rooms[i] != null)
                {
                    _rooms[i].SetPriceMultiplier(_priceMultiplier);
                }
            }

            HotelStateChanged?.Invoke();
        }

        /// <summary>Pushed in by EventManager for a tourist wave, reset the next day.</summary>
        public void SetGuestBudgetMultiplier(float multiplier)
        {
            _guestBudgetMultiplier = multiplier > 0f ? multiplier : 1f;
        }

        /// <summary>
        /// Applies a satisfaction change to every guest currently in house. Rooms are the
        /// source of truth, so a guest that was checked in directly is still reached.
        /// </summary>
        public int ApplySatisfactionToAllInHouse(float delta)
        {
            int affected = 0;

            for (int i = 0; i < _rooms.Count; i++)
            {
                RoomController room = _rooms[i];
                if (room == null || room.Status != RoomStatus.Occupied)
                {
                    continue;
                }

                GuestData guest = room.CurrentGuest;
                if (guest != null && guest.state == GuestState.Staying)
                {
                    guest.AdjustSatisfaction(delta);
                    affected++;
                }
            }

            return affected;
        }

        /// <summary>Applies a satisfaction change to every guest staying on one floor.</summary>
        public int ApplySatisfactionToFloor(int floor, float delta)
        {
            int affected = 0;

            for (int i = 0; i < _rooms.Count; i++)
            {
                RoomController room = _rooms[i];
                if (room == null || room.Status != RoomStatus.Occupied || room.Data.floor != floor)
                {
                    continue;
                }

                GuestData guest = room.CurrentGuest;
                if (guest != null && guest.state == GuestState.Staying)
                {
                    guest.AdjustSatisfaction(delta);
                    affected++;
                }
            }

            return affected;
        }

        /// <summary>Posts a review that was not generated by a normal checkout (inspector).</summary>
        public void AddBonusReview(GuestData guest, int stars, string commentKey)
        {
            if (guest == null)
            {
                return;
            }

            GuestReview review = new GuestReview(
                guest.guestId,
                guest.fullName,
                Mathf.Clamp(stars, 1, 5),
                _currentDay,
                guest.isVip,
                guest.channel == BookingChannel.OtaBookNow,
                true);

            review.commentKey = commentKey;
            RegisterReview(review);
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
        /// True when this guest may not be checked in. Guests are matched by id and by
        /// name, so a blacklisted person cannot return under a fresh guest record.
        /// </summary>
        public bool IsBlacklisted(GuestData guest)
        {
            if (guest == null)
            {
                return false;
            }

            if (guest.isBlacklisted)
            {
                return true;
            }

            for (int i = 0; i < _blacklist.Count; i++)
            {
                BlacklistEntry entry = _blacklist[i];
                if (entry == null)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(entry.guestId) && entry.guestId == guest.guestId)
                {
                    return true;
                }

                if (!string.IsNullOrEmpty(entry.guestName) && entry.guestName == guest.fullName)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Refuses a guest permanently. A waiting guest is sent away immediately and the
        /// refusal survives save/load.
        /// </summary>
        public bool BlacklistGuest(GuestData guest)
        {
            if (guest == null || IsBlacklisted(guest))
            {
                return false;
            }

            guest.isBlacklisted = true;
            _blacklist.Add(new BlacklistEntry
            {
                guestId = guest.guestId,
                guestName = guest.fullName,
                day = _currentDay
            });

            // A guest already at the desk is turned away on the spot.
            if (guest.state == GuestState.Waiting)
            {
                guest.state = GuestState.CheckingOut;
                RemoveArrivingGuest(guest.guestId);
            }

            RefreshState();
            GuestBlacklistedByDesk?.Invoke(guest);
            return true;
        }

        /// <summary>
        /// True when the room satisfies what the guest asked for. Pure function so the
        /// front desk can preview a match before confirming the check-in.
        /// </summary>
        public static bool MatchesPreference(GuestPreference preference, RoomController room)
        {
            if (room == null)
            {
                return false;
            }

            switch (preference)
            {
                case GuestPreference.HighFloor:
                    return room.Data.floor >= 2;
                case GuestPreference.QuietRoom:
                    return room.Type == RoomType.Single;
                case GuestPreference.SuiteOnly:
                    return room.Type == RoomType.Suite;
                default:
                    return true;
            }
        }

        /// <summary>
        /// Validates and performs a front-desk check-in. The stay is prepaid: the full
        /// room charge (rate x nights) is posted immediately, so the night audit never
        /// double-charges an occupied room. OTA commission is taken from that cash at the
        /// same moment but reported separately. Failures return a reason enum, never a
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

            if (IsBlacklisted(guest))
            {
                failure = CheckInFailureReason.GuestBlacklisted;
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
            if (EffectiveGuestBudget(guest) < stayTotal)
            {
                failure = CheckInFailureReason.CannotAfford;
                return false;
            }

            // Preference match is decided before the guest is assigned, because assigning
            // the guest consumes the inspection flag the bonus depends on.
            guest.preferenceMatched = MatchesPreference(guest.preference, room);
            guest.roomWasInspected = room.IsInspected;

            ApplyPreferenceSatisfaction(guest);

            if (guest.roomWasInspected)
            {
                guest.AdjustSatisfaction(8f);
            }

            // Room upgrades are permanent comfort: every guest feels them at check-in,
            // so the bonus reaches the review and the rolling star rating.
            float upgradeBonus = room.UpgradeSatisfactionBonus;
            if (upgradeBonus > 0f)
            {
                guest.AdjustSatisfaction(upgradeBonus);
            }

            // Phase 4: value for money. A premium rate stings a little, a discount pleases.
            float priceMood = PricingCatalog.SatisfactionDeltaOf(room.PriceMultiplier);
            if (priceMood != 0f)
            {
                guest.AdjustSatisfaction(priceMood);
            }

            room.AssignGuest(guest);
            room.SetStatus(RoomStatus.Occupied);

            guest.state = GuestState.Staying;
            guest.roomId = room.RoomId;
            guest.totalPaid += (double)stayTotal;

            decimal commission = guest.channel.CommissionOn(stayTotal);

            _roomRevenueSinceAudit += stayTotal;
            _commissionSinceAudit += commission;
            _roomNightsSinceAudit += Mathf.Max(1, guest.nights);

            OpenFolio(guest, room);

            RemoveArrivingGuest(guest.guestId);
            RefreshState();

            RevenueGenerated?.Invoke(stayTotal, $"Room {room.RoomNumber} · {guest.nights} night(s)");

            if (commission > 0m)
            {
                CommissionCharged?.Invoke(commission, $"OTA commission · room {room.RoomNumber}");
            }

            GuestCheckedIn?.Invoke(guest, room);
            return true;
        }

        private static void ApplyPreferenceSatisfaction(GuestData guest)
        {
            if (guest == null || guest.preference == GuestPreference.None)
            {
                return;
            }

            if (guest.preferenceMatched)
            {
                guest.AdjustSatisfaction(guest.isVip ? 14f : 6f);
            }
            else
            {
                guest.AdjustSatisfaction(guest.isVip ? -18f : -4f);
            }
        }

        /// <summary>Hourly schedule hook: sends due guests to checkout.</summary>
        public void ProcessScheduledCheckOuts(int day)
        {
            _currentDay = Mathf.Max(1, day);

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

            // Extras are settled automatically, separately from the prepaid room revenue.
            SettleFolio(guest);

            RegisterReview(BuildReview(guest, room));

            room.ClearGuest();
            room.SetStatus(RoomStatus.NeedsCleaning);

            GuestCheckedOut?.Invoke(guest, room);
            RefreshState();
            return true;
        }

        // ----- Folios --------------------------------------------------------

        public FolioData GetFolio(string guestId)
        {
            return !string.IsNullOrEmpty(guestId) && _folios.TryGetValue(guestId, out FolioData folio) ? folio : null;
        }

        private void OpenFolio(GuestData guest, RoomController room)
        {
            FolioData folio = new FolioData
            {
                guestId = guest.guestId,
                roomNumber = room != null ? room.RoomNumber : string.Empty
            };

            folio.EnsureId();
            _folios[guest.guestId] = folio;
        }

        /// <summary>Posts one incidental to the guest's folio. Returns the amount charged.</summary>
        public decimal PostExtraCharge(GuestData guest, ExtraChargeType type)
        {
            if (guest == null || guest.state != GuestState.Staying)
            {
                return 0m;
            }

            if (!_folios.TryGetValue(guest.guestId, out FolioData folio) || folio == null)
            {
                return 0m;
            }

            if (folio.ChargeCount >= _maxExtrasPerStay)
            {
                return 0m;
            }

            decimal amount = ExtraChargeCatalog.PriceOf(type);
            if (amount <= 0m)
            {
                return 0m;
            }

            folio.Post(type, amount, _currentDay);
            ExtraChargePosted?.Invoke(guest, type, amount);
            return amount;
        }

        /// <summary>
        /// Random incidentals for one in-game hour. Called from the clock event wired by
        /// GameManager. Returns how many charges were posted (useful for tests/logs).
        /// </summary>
        public int ProcessHourlyExtraCharges(int hour)
        {
            if (_extraChargeChancePerHour <= 0f)
            {
                return 0;
            }

            int posted = 0;
            List<GuestData> staying = new List<GuestData>();

            foreach (KeyValuePair<string, GuestData> pair in _activeGuests)
            {
                if (pair.Value != null && pair.Value.state == GuestState.Staying)
                {
                    staying.Add(pair.Value);
                }
            }

            for (int i = 0; i < staying.Count; i++)
            {
                if (UnityEngine.Random.value > _extraChargeChancePerHour)
                {
                    continue;
                }

                ExtraChargeType type = ExtraChargeCatalog.All[
                    UnityEngine.Random.Range(0, ExtraChargeCatalog.All.Count)];

                if (PostExtraCharge(staying[i], type) > 0m)
                {
                    posted++;
                }
            }

            return posted;
        }

        private decimal SettleFolio(GuestData guest)
        {
            if (guest == null || !_folios.TryGetValue(guest.guestId, out FolioData folio) || folio == null)
            {
                return 0m;
            }

            decimal total = folio.Settle();
            _folios.Remove(guest.guestId);

            if (total > 0m)
            {
                _extrasSinceAudit += total;
                FolioSettled?.Invoke(guest, total);
            }

            return total;
        }

        // ----- Reviews & reputation ------------------------------------------

        /// <summary>
        /// Turns the stay into a 1-5 star review. VIPs swing harder on their preference,
        /// and an inspected room lifts the score for everyone.
        /// </summary>
        public GuestReview BuildReview(GuestData guest, RoomController room)
        {
            if (guest == null)
            {
                return null;
            }

            float score = guest.satisfaction;

            if (guest.isVip)
            {
                score += guest.preferenceMatched ? 12f : -20f;
            }
            else if (guest.preferenceMatched && guest.preference != GuestPreference.None)
            {
                score += 6f;
            }

            if (guest.roomWasInspected)
            {
                score += 8f;
            }

            int stars = Mathf.Clamp(Mathf.RoundToInt(score / 20f), 1, 5);

            return new GuestReview(
                guest.guestId,
                guest.fullName,
                stars,
                _currentDay,
                guest.isVip,
                guest.channel == BookingChannel.OtaBookNow,
                guest.preferenceMatched);
        }

        private void RegisterReview(GuestReview review)
        {
            if (review == null)
            {
                return;
            }

            _reviews.Insert(0, review);

            int cap = Mathf.Max(1, _reviewWindow) * 2;
            while (_reviews.Count > cap)
            {
                _reviews.RemoveAt(_reviews.Count - 1);
            }

            RecalculateStarRating();
            ReviewReceived?.Invoke(review);
        }

        private void RecalculateStarRating()
        {
            int window = Mathf.Clamp(_reviews.Count, 0, Mathf.Max(1, _reviewWindow));
            float sum = 0f;

            for (int i = 0; i < window; i++)
            {
                sum += _reviews[i].stars;
            }

            float average = window == 0 ? 3f : sum / window;
            float rating = Mathf.Clamp(average + (float)_starRatingBonus, 1f, 5f);

            if (Mathf.Abs(rating - _starRating) < 0.0005f && window > 0)
            {
                _starRating = rating;
                return;
            }

            _starRating = rating;
            StarRatingChanged?.Invoke(_starRating);
        }

        // ----- Lost & found --------------------------------------------------

        public void RegisterLostItem(LostItemData item)
        {
            if (item == null)
            {
                return;
            }

            item.EnsureId();

            for (int i = 0; i < _lostItems.Count; i++)
            {
                if (_lostItems[i] != null && _lostItems[i].itemId == item.itemId)
                {
                    return;
                }
            }

            _lostItems.Add(item);
            LostItemRegistered?.Invoke(item);
        }

        /// <summary>
        /// Returns an item to its owner: the guest tips the hotel and leaves a five star
        /// note, which lifts the rolling rating.
        /// </summary>
        public LostItemReturnResult ReturnLostItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return LostItemReturnResult.NotFound;
            }

            for (int i = 0; i < _lostItems.Count; i++)
            {
                LostItemData item = _lostItems[i];
                if (item == null || item.itemId != itemId)
                {
                    continue;
                }

                if (item.returned)
                {
                    return LostItemReturnResult.AlreadyReturned;
                }

                item.returned = true;

                decimal tip = (decimal)_lostItemTip;
                if (tip > 0m)
                {
                    TipReceived?.Invoke(tip, $"Lost item returned · room {item.roomNumber}");
                }

                GuestReview review = new GuestReview(
                    item.guestId,
                    item.guestName,
                    5,
                    _currentDay,
                    false,
                    false,
                    true);

                review.commentKey = LocKeys.ReviewLostItemReturned;
                RegisterReview(review);

                LostItemReturned?.Invoke(item);
                return LostItemReturnResult.Returned;
            }

            return LostItemReturnResult.NotFound;
        }

        // ----- Progression ---------------------------------------------------

        /// <summary>
        /// Installs an upgrade that UpgradeManager has already paid for. Returns false
        /// for a duplicate, an unknown type or a room that is closed to sales.
        /// </summary>
        public bool ApplyRoomUpgrade(RoomController room, RoomUpgradeType type)
        {
            if (room == null || !room.Data.isEnabled || !room.ApplyUpgrade(type))
            {
                return false;
            }

            RefreshState();
            RoomUpgraded?.Invoke(room, type);
            return true;
        }

        /// <summary>
        /// Opens the floor 2 wing: every expansion room becomes sellable, so occupancy,
        /// ADR, RevPAR, housekeeping and the save file all pick them up automatically.
        /// The star requirement and the payment are checked before this is called.
        /// </summary>
        public bool UnlockFloorTwo()
        {
            if (_floorTwoUnlocked)
            {
                return false;
            }

            bool opened = false;
            for (int i = 0; i < _rooms.Count; i++)
            {
                RoomController room = _rooms[i];
                if (room != null && room.Data.isExpansionWing)
                {
                    room.SetEnabled(true);
                    opened = true;
                }
            }

            if (!opened)
            {
                return false;
            }

            _floorTwoUnlocked = true;

            // Expansion rooms were built before the price stance existed, so reapply it.
            SetPriceMultiplier(_priceMultiplier);

            RefreshState();
            FloorTwoUnlocked?.Invoke();
            return true;
        }

        // ----- Inspection ----------------------------------------------------

        /// <summary>Marks a clean room as inspected, ready for the next arrival.</summary>
        public bool TryInspectRoom(RoomController room)
        {
            if (room == null || !room.Data.isEnabled || room.Status != RoomStatus.Vacant)
            {
                return false;
            }

            if (!room.MarkInspected())
            {
                return false;
            }

            RoomInspected?.Invoke(room);
            RefreshState();
            return true;
        }

        // ----- Night audit ---------------------------------------------------

        /// <summary>
        /// Builds the nightly report from state that accumulated since the previous
        /// audit. Charges were taken at check-in (and at check-out for extras), so this
        /// is a read-and-report step that also publishes the real PMS KPIs.
        /// </summary>
        public NightAuditReport RunNightAudit(int day)
        {
            _currentDay = Mathf.Max(1, day);
            RefreshState();

            NightAuditReport report = new NightAuditReport(
                day,
                OccupiedRoomCount,
                TotalRoomCount,
                SellableRoomCount,
                GuestsInHouseCount,
                _roomNightsSinceAudit,
                _roomRevenueSinceAudit,
                _extrasSinceAudit,
                _commissionSinceAudit,
                _maintenanceSinceAudit,
                _payrollSinceAudit,
                _utilitiesSinceAudit);

            _roomNightsSinceAudit = 0;
            _roomRevenueSinceAudit = 0m;
            _extrasSinceAudit = 0m;
            _commissionSinceAudit = 0m;
            _maintenanceSinceAudit = 0m;
            _payrollSinceAudit = 0m;
            _utilitiesSinceAudit = 0m;

            NightAuditCompleted?.Invoke(report);
            return report;
        }

        /// <summary>Payroll paid by StaffManager for this audit window.</summary>
        public void RecordPayroll(decimal amount)
        {
            if (amount > 0m)
            {
                _payrollSinceAudit += amount;
            }
        }

        /// <summary>Utility bill charged by GameManager for this audit window.</summary>
        public void RecordUtilities(decimal amount)
        {
            if (amount > 0m)
            {
                _utilitiesSinceAudit += amount;
            }
        }

        /// <summary>Pushed by StaffManager: a receptionist slows patience decay by half.</summary>
        public void SetReceptionistHired(bool hired)
        {
            _receptionistHired = hired;
        }

        /// <summary>
        /// Economy reports maintenance spend here so the audit can show a real P&L.
        /// Called by GameManager from the transaction stream; it never moves money.
        /// </summary>
        public void RecordMaintenanceSpend(decimal amount)
        {
            if (amount > 0m)
            {
                _maintenanceSinceAudit += amount;
            }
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

        /// <summary>Copies outstanding lost items for the front desk list.</summary>
        public void CopyOpenLostItems(List<LostItemData> target)
        {
            if (target == null)
            {
                return;
            }

            target.Clear();

            for (int i = 0; i < _lostItems.Count; i++)
            {
                LostItemData item = _lostItems[i];
                if (item != null && !item.returned)
                {
                    target.Add(item);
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
            int sellable = 0;

            for (int i = 0; i < _rooms.Count; i++)
            {
                RoomController room = _rooms[i];
                if (room == null)
                {
                    continue;
                }

                // Locked rooms (floor 2 wing before it opens) exist in the scene but are
                // not part of the hotel's capacity, so demand never outruns real rooms.
                if (room.Data.isEnabled)
                {
                    if (room.Status == RoomStatus.Occupied)
                    {
                        occupied++;
                    }
                    else if (room.Status == RoomStatus.Vacant)
                    {
                        vacant++;
                    }
                }

                // Occupancy and RevPAR only consider rooms that could actually be sold.
                if (room.Data.isEnabled && room.Status != RoomStatus.UnderMaintenance)
                {
                    sellable++;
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
            SellableRoomCount = sellable;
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
            data.extrasRevenueSinceAudit = (double)_extrasSinceAudit;
            data.commissionSinceAudit = (double)_commissionSinceAudit;
            data.maintenanceSinceAudit = (double)_maintenanceSinceAudit;
            data.payrollSinceAudit = (double)_payrollSinceAudit;
            data.utilitiesSinceAudit = (double)_utilitiesSinceAudit;
            data.floorTwoUnlocked = _floorTwoUnlocked;

            data.folios.Clear();
            foreach (KeyValuePair<string, FolioData> pair in _folios)
            {
                if (pair.Value != null && !pair.Value.settled)
                {
                    data.folios.Add(pair.Value);
                }
            }

            data.lostItems.Clear();
            data.lostItems.AddRange(_lostItems);

            data.reviews.Clear();
            data.reviews.AddRange(_reviews);

            data.blacklist.Clear();
            data.blacklist.AddRange(_blacklist);

            data.starRating = _starRating;
            data.starRatingBonus = (double)_starRatingBonus;
        }

        public void ReadFrom(HotelSaveData data)
        {
            _activeGuests.Clear();
            _arrivingGuests.Clear();
            _waitingGuests.Clear();
            _folios.Clear();
            _lostItems.Clear();
            _reviews.Clear();
            _blacklist.Clear();

            _roomRevenueSinceAudit = (decimal)data.roomRevenueSinceAudit;
            _roomNightsSinceAudit = Mathf.Max(0, data.roomNightsSinceAudit);
            _extrasSinceAudit = (decimal)data.extrasRevenueSinceAudit;
            _commissionSinceAudit = (decimal)data.commissionSinceAudit;
            _maintenanceSinceAudit = (decimal)data.maintenanceSinceAudit;
            _payrollSinceAudit = (decimal)data.payrollSinceAudit;
            _utilitiesSinceAudit = (decimal)data.utilitiesSinceAudit;
            _currentDay = Mathf.Max(1, data.day);

            // Floor 2 state is restored from the save; v1/v2 saves leave it locked.
            _floorTwoUnlocked = data.floorTwoUnlocked;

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

            // Rooms in the expansion wing follow the unlocked flag, never a stale scene default.
            for (int i = 0; i < _rooms.Count; i++)
            {
                RoomController room = _rooms[i];
                if (room != null && room.Data.isExpansionWing)
                {
                    room.SetEnabled(_floorTwoUnlocked);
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

            if (data.folios != null)
            {
                for (int i = 0; i < data.folios.Count; i++)
                {
                    FolioData folio = data.folios[i];
                    if (folio != null && !string.IsNullOrEmpty(folio.guestId) && !folio.settled)
                    {
                        folio.EnsureId();
                        _folios[folio.guestId] = folio;
                    }
                }
            }

            if (data.lostItems != null)
            {
                for (int i = 0; i < data.lostItems.Count; i++)
                {
                    if (data.lostItems[i] != null)
                    {
                        data.lostItems[i].EnsureId();
                        _lostItems.Add(data.lostItems[i]);
                    }
                }
            }

            if (data.reviews != null)
            {
                for (int i = 0; i < data.reviews.Count; i++)
                {
                    if (data.reviews[i] != null)
                    {
                        _reviews.Add(data.reviews[i]);
                    }
                }
            }

            if (data.blacklist != null)
            {
                for (int i = 0; i < data.blacklist.Count; i++)
                {
                    if (data.blacklist[i] != null)
                    {
                        _blacklist.Add(data.blacklist[i]);
                    }
                }
            }

            _starRatingBonus = (decimal)data.starRatingBonus;

            // Phase 4 modifiers are owned by their managers; a load starts neutral and
            // PricingManager/EventManager reapply the saved stance right after this.
            SetPriceMultiplier(1m);
            _guestBudgetMultiplier = 1f;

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

            // Guests saved with the old flag set keep their blacklisted status.
            foreach (KeyValuePair<string, GuestData> pair in _activeGuests)
            {
                if (pair.Value != null && pair.Value.isBlacklisted && !HasBlacklistEntry(pair.Value))
                {
                    _blacklist.Add(new BlacklistEntry
                    {
                        guestId = pair.Value.guestId,
                        guestName = pair.Value.fullName,
                        day = _currentDay
                    });
                }
            }

            RefreshState();
            RecalculateStarRating();
        }

        private bool HasBlacklistEntry(GuestData guest)
        {
            for (int i = 0; i < _blacklist.Count; i++)
            {
                BlacklistEntry entry = _blacklist[i];
                if (entry != null && (entry.guestId == guest.guestId || entry.guestName == guest.fullName))
                {
                    return true;
                }
            }

            return false;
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

using System.Globalization;
using HotelTycoon.AI;
using HotelTycoon.Audio;
using HotelTycoon.Events;
using HotelTycoon.Hotel;
using HotelTycoon.Housekeeping;
using HotelTycoon.Interaction;
using HotelTycoon.Progression;
using HotelTycoon.Staff;
using HotelTycoon.UI;
using UnityEngine;

namespace HotelTycoon.Core
{
    /// <summary>
    /// The composition root: the only class that knows every manager. It initializes
    /// them in dependency order, then connects them exclusively through events:
    ///
    ///   TimeManager  --NightAudit/Checkout-->  GameManager  -->  HotelManager
    ///   HotelManager --RevenueGenerated---->  GameManager  -->  EconomyManager
    ///   HotelManager --RoomStatusChanged--->  HousekeepingManager
    ///   HotelManager --MaintenanceRequested->  HousekeepingManager (after affordability check)
    ///   GuestSpawner --GuestArrived/Left--->  HotelManager
    ///
    /// Managers never reference each other directly, so each one can be tested or
    /// replaced in isolation.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        [Header("Core managers")]
        [SerializeField] private TimeManager _time;
        [SerializeField] private EconomyManager _economy;
        [SerializeField] private SaveLoadManager _saveLoad;
        [SerializeField] private LocalizationManager _localization;

        [Header("Gameplay managers")]
        [SerializeField] private HotelManager _hotel;
        [SerializeField] private HousekeepingManager _housekeeping;
        [SerializeField] private GuestSpawner _spawner;
        [SerializeField] private StaffManager _staff;
        [SerializeField] private UpgradeManager _upgrades;

        [Header("Phase 4 managers")]
        [SerializeField] private PricingManager _pricing;
        [SerializeField] private EventManager _events;
        [SerializeField] private MilestoneManager _milestones;
        [SerializeField] private AudioManager _audio;

        [Header("Player & UI")]
        [SerializeField] private PlayerInteraction _playerInteraction;
        [SerializeField] private HUDManager _hud;
        [SerializeField] private FrontDeskUI _frontDeskUI;
        [SerializeField] private NightAuditUI _nightAuditUI;
        [SerializeField] private ManagementUI _managementUI;

        [Header("Flow")]
        [SerializeField] private bool _loadSaveOnStart = true;
        [SerializeField] private bool _autoSaveOnQuit = true;

        private bool _eventsWired;
        private bool _suppressNotifications;

        private void Awake()
        {
            ValidateReferences();
        }

        private void Start()
        {
            InitializeSystems();
            WireEvents();

            bool loaded = _loadSaveOnStart && LoadGame();
            if (!loaded)
            {
                StartNewGame();
            }
        }

        private void OnApplicationQuit()
        {
            if (_autoSaveOnQuit)
            {
                SaveGame();
            }
        }

        private void OnDestroy()
        {
            UnwireEvents();
        }

        private void InitializeSystems()
        {
            if (_localization != null)
            {
                _localization.Initialize();
            }

            if (_time != null)
            {
                _time.Initialize();
            }

            if (_economy != null)
            {
                _economy.Initialize();
            }

            if (_hotel != null)
            {
                _hotel.Initialize();
            }

            if (_housekeeping != null)
            {
                _housekeeping.Initialize(_hotel, _economy);
            }

            if (_staff != null)
            {
                _staff.Initialize(_hotel, _economy, _housekeeping);
            }

            if (_upgrades != null)
            {
                _upgrades.Initialize(_hotel, _economy);
            }

            if (_spawner != null)
            {
                _spawner.Initialize(_hotel, _time);
            }

            if (_pricing != null)
            {
                _pricing.Initialize(_hotel, _spawner);
            }

            if (_events != null)
            {
                _events.Initialize(_hotel, _economy, _spawner);
            }

            if (_milestones != null)
            {
                _milestones.Initialize(_economy, _hotel);
            }

            if (_audio != null)
            {
                _audio.Initialize();
            }

            if (_playerInteraction != null)
            {
                _playerInteraction.Initialize(_localization);
            }

            if (_hud != null)
            {
                _hud.Initialize(_time, _economy, _hotel, _housekeeping, _playerInteraction,
                    _localization, _events);
            }

            if (_frontDeskUI != null)
            {
                _frontDeskUI.Initialize(_hotel, _localization);
            }

            if (_nightAuditUI != null)
            {
                _nightAuditUI.Initialize(_hotel, _time, _localization);
            }

            if (_managementUI != null)
            {
                _managementUI.Initialize(_hotel, _upgrades, _staff, _economy, _localization, _playerInteraction != null
                    ? _playerInteraction.GetComponent<FirstPersonController>()
                    : null, _pricing, _milestones, _audio);
            }
        }

        private void WireEvents()
        {
            if (_eventsWired)
            {
                return;
            }

            _eventsWired = true;

            if (_time != null)
            {
                _time.NightAuditTriggered += HandleNightAuditTriggered;
                _time.HourChanged += HandleHourChanged;
                _time.DayChanged += HandleDayChanged;

                if (_hotel != null)
                {
                    _time.CheckoutTimeTriggered += _hotel.ProcessScheduledCheckOuts;
                }
            }

            if (_economy != null && _hotel != null)
            {
                _economy.TransactionRecorded += HandleTransactionRecorded;
            }

            if (_hotel != null)
            {
                _hotel.RevenueGenerated += HandleRevenueGenerated;
                _hotel.GuestRegistered += HandleGuestRegistered;
                _hotel.GuestCheckedIn += HandleGuestCheckedIn;
                _hotel.GuestCheckedOut += HandleGuestCheckedOut;
                _hotel.MaintenanceRequested += HandleMaintenanceRequested;
                _hotel.CommissionCharged += HandleCommissionCharged;
                _hotel.TipReceived += HandleTipReceived;
                _hotel.FolioSettled += HandleFolioSettled;
                _hotel.ExtraChargePosted += HandleExtraChargePosted;
                _hotel.ReviewReceived += HandleReviewReceived;
                _hotel.StarRatingChanged += HandleStarRatingChanged;
                _hotel.LostItemRegistered += HandleLostItemRegistered;
                _hotel.LostItemReturned += HandleLostItemReturned;
                _hotel.GuestBlacklistedByDesk += HandleGuestBlacklisted;
                _hotel.RoomInspected += HandleRoomInspected;

                if (_housekeeping != null)
                {
                    _hotel.RoomStatusChanged += _housekeeping.OnRoomStatusChanged;
                }
            }

            if (_spawner != null && _hotel != null)
            {
                _spawner.GuestArrived += _hotel.RegisterArrivingGuest;
                _spawner.GuestDeparted += _hotel.UnregisterGuest;
            }

            if (_staff != null)
            {
                _staff.StaffHired += HandleStaffHired;
                _staff.StaffFired += HandleStaffFired;
            }

            if (_upgrades != null)
            {
                _upgrades.RoomUpgraded += HandleRoomUpgraded;
            }

            if (_hotel != null)
            {
                _hotel.FloorTwoUnlocked += HandleFloorTwoUnlocked;
            }

            if (_housekeeping != null)
            {
                _housekeeping.CleaningQueued += HandleCleaningQueued;
                _housekeeping.CleaningCompleted += HandleCleaningCompleted;
                _housekeeping.MaintenanceStarted += HandleMaintenanceStarted;
                _housekeeping.MaintenanceCompleted += HandleMaintenanceCompleted;

                if (_hotel != null)
                {
                    _housekeeping.LostItemFound += _hotel.RegisterLostItem;
                }
            }

            if (_events != null)
            {
                _events.EventTriggered += HandleEventTriggered;
                _events.OutcomeReported += HandleEventOutcome;
            }

            if (_milestones != null)
            {
                _milestones.MilestoneCompleted += HandleMilestoneCompleted;
            }

            if (_pricing != null)
            {
                _pricing.PriceChanged += HandlePriceChanged;
            }

            if (_audio != null)
            {
                _audio.MuteChanged += HandleMuteChanged;
            }
        }

        private void UnwireEvents()
        {
            if (!_eventsWired)
            {
                return;
            }

            _eventsWired = false;

            if (_time != null)
            {
                _time.NightAuditTriggered -= HandleNightAuditTriggered;
                _time.HourChanged -= HandleHourChanged;
                _time.DayChanged -= HandleDayChanged;

                if (_hotel != null)
                {
                    _time.CheckoutTimeTriggered -= _hotel.ProcessScheduledCheckOuts;
                }
            }

            if (_economy != null && _hotel != null)
            {
                _economy.TransactionRecorded -= HandleTransactionRecorded;
            }

            if (_hotel != null)
            {
                _hotel.RevenueGenerated -= HandleRevenueGenerated;
                _hotel.GuestRegistered -= HandleGuestRegistered;
                _hotel.GuestCheckedIn -= HandleGuestCheckedIn;
                _hotel.GuestCheckedOut -= HandleGuestCheckedOut;
                _hotel.MaintenanceRequested -= HandleMaintenanceRequested;
                _hotel.CommissionCharged -= HandleCommissionCharged;
                _hotel.TipReceived -= HandleTipReceived;
                _hotel.FolioSettled -= HandleFolioSettled;
                _hotel.ExtraChargePosted -= HandleExtraChargePosted;
                _hotel.ReviewReceived -= HandleReviewReceived;
                _hotel.StarRatingChanged -= HandleStarRatingChanged;
                _hotel.LostItemRegistered -= HandleLostItemRegistered;
                _hotel.LostItemReturned -= HandleLostItemReturned;
                _hotel.GuestBlacklistedByDesk -= HandleGuestBlacklisted;
                _hotel.RoomInspected -= HandleRoomInspected;

                if (_housekeeping != null)
                {
                    _hotel.RoomStatusChanged -= _housekeeping.OnRoomStatusChanged;
                }
            }

            if (_spawner != null && _hotel != null)
            {
                _spawner.GuestArrived -= _hotel.RegisterArrivingGuest;
                _spawner.GuestDeparted -= _hotel.UnregisterGuest;
            }

            if (_staff != null)
            {
                _staff.StaffHired -= HandleStaffHired;
                _staff.StaffFired -= HandleStaffFired;
            }

            if (_upgrades != null)
            {
                _upgrades.RoomUpgraded -= HandleRoomUpgraded;
            }

            if (_hotel != null)
            {
                _hotel.FloorTwoUnlocked -= HandleFloorTwoUnlocked;
            }

            if (_housekeeping != null)
            {
                _housekeeping.CleaningQueued -= HandleCleaningQueued;
                _housekeeping.CleaningCompleted -= HandleCleaningCompleted;
                _housekeeping.MaintenanceStarted -= HandleMaintenanceStarted;
                _housekeeping.MaintenanceCompleted -= HandleMaintenanceCompleted;

                if (_hotel != null)
                {
                    _housekeeping.LostItemFound -= _hotel.RegisterLostItem;
                }
            }

            if (_events != null)
            {
                _events.EventTriggered -= HandleEventTriggered;
                _events.OutcomeReported -= HandleEventOutcome;
            }

            if (_milestones != null)
            {
                _milestones.MilestoneCompleted -= HandleMilestoneCompleted;
            }

            if (_pricing != null)
            {
                _pricing.PriceChanged -= HandlePriceChanged;
            }

            if (_audio != null)
            {
                _audio.MuteChanged -= HandleMuteChanged;
            }
        }

        // ----- Game flow -----------------------------------------------------

        private void StartNewGame()
        {
            if (_spawner != null)
            {
                _spawner.BeginSpawning();
            }
        }

        /// <summary>Serializes every manager through the ISaveable contract.</summary>
        public void SaveGame()
        {
            if (_saveLoad == null)
            {
                return;
            }

            HotelSaveData data = new HotelSaveData();

            if (_time != null)
            {
                _time.WriteTo(data);
            }

            if (_economy != null)
            {
                _economy.WriteTo(data);
            }

            if (_localization != null)
            {
                _localization.WriteTo(data);
            }

            if (_hotel != null)
            {
                _hotel.WriteTo(data);
            }

            if (_staff != null)
            {
                _staff.WriteTo(data);
            }

            if (_upgrades != null)
            {
                _upgrades.WriteTo(data);
            }

            if (_pricing != null)
            {
                _pricing.WriteTo(data);
            }

            if (_events != null)
            {
                _events.WriteTo(data);
            }

            if (_milestones != null)
            {
                _milestones.WriteTo(data);
            }

            if (_audio != null)
            {
                _audio.WriteTo(data);
            }

            _saveLoad.Save(data);
            Notify(LocKeys.NoticeSaved);
        }

        /// <summary>Loads a save if present, then restores guest bodies.</summary>
        public bool LoadGame()
        {
            if (_saveLoad == null)
            {
                return false;
            }

            HotelSaveData data = _saveLoad.Load();
            if (data == null)
            {
                return false;
            }

            _suppressNotifications = true;

            try
            {
                if (_time != null)
                {
                    _time.ReadFrom(data);
                }

                if (_economy != null)
                {
                    _economy.ReadFrom(data);
                }

                if (_localization != null)
                {
                    _localization.ReadFrom(data);
                }

                if (_hotel != null)
                {
                    _hotel.ReadFrom(data);
                }

                // The roster re-applies its effects on load, so a saved receptionist keeps
                // her patience bonus and a saved technician keeps the repair discount.
                if (_staff != null)
                {
                    _staff.ReadFrom(data);
                }

                if (_upgrades != null)
                {
                    _upgrades.ReadFrom(data);
                }

                // Pricing and events reapply their saved stance on top of a neutral hotel.
                if (_pricing != null)
                {
                    _pricing.ReadFrom(data);
                }

                if (_events != null)
                {
                    _events.ReadFrom(data);
                }

                if (_milestones != null)
                {
                    _milestones.ReadFrom(data);
                }

                if (_audio != null)
                {
                    _audio.ReadFrom(data);
                }

                if (_spawner != null)
                {
                    if (data.guests != null)
                    {
                        for (int i = 0; i < data.guests.Count; i++)
                        {
                            GuestData guest = data.guests[i];
                            if (guest != null && guest.state != GuestState.Departed)
                            {
                                _spawner.RestoreGuest(guest);
                            }
                        }
                    }

                    // Guests whose checkout time already passed while the save was closed
                    // should leave immediately instead of overstaying a full day.
                    if (_hotel != null && _time != null && _time.Hour >= _time.CheckoutHour)
                    {
                        _hotel.ProcessScheduledCheckOuts(_time.Day);
                    }

                    _spawner.BeginSpawning();
                }
            }
            finally
            {
                _suppressNotifications = false;
            }

            Notify(LocKeys.NoticeLoaded);
            return true;
        }

        // ----- Event handlers -------------------------------------------------

        private void HandleNightAuditTriggered(int day)
        {
            if (_hotel == null)
            {
                return;
            }

            PlayCue(SoundCue.AuditChime);

            // Operating costs are booked before the report is built so the night audit
            // shows a complete P&L: utilities (base + per occupied room) then payroll.
            decimal utilities = _hotel.PendingUtilities;
            decimal utilitiesCharged = 0m;
            if (utilities > 0m && _economy != null)
            {
                utilitiesCharged = _economy.ChargeUpTo(utilities, TransactionCategory.Utilities,
                    "Daily utilities");
            }

            _hotel.RecordUtilities(utilitiesCharged);

            decimal payroll = _staff != null ? _staff.ProcessDailyPayroll() : 0m;
            _hotel.RecordPayroll(payroll);

            _hotel.RunNightAudit(day);

            if (payroll > 0m)
            {
                Notify(LocKeys.NoticePayroll, CurrencyFormatter.Format(payroll));
            }

            // Pause only when the report can actually be dismissed.
            if (_nightAuditUI != null && _time != null)
            {
                _time.Pause();
            }
        }

        private void HandleRevenueGenerated(decimal amount, string description)
        {
            if (_economy != null)
            {
                _economy.AddRevenue(amount, TransactionCategory.RoomRevenue, description);
            }
        }

        /// <summary>
        /// The clock is the only thing that knows an hour passed; the hotel decides what
        /// that means for folios. This keeps HotelManager free of a TimeManager reference.
        /// </summary>
        private void HandleHourChanged(int hour)
        {
            if (_hotel == null)
            {
                return;
            }

            _hotel.ProcessHourlyExtraCharges(hour);

            // A receptionist works the queue on her own, once per in-game hour.
            if (_staff != null)
            {
                _staff.ProcessFrontDeskQueue();
            }

            // Noise complaints expire on a strict in-game deadline.
            if (_events != null && _time != null)
            {
                _events.Tick(_time.Day, hour);
            }
        }

        /// <summary>
        /// Midnight roll: at most one random event per hotel day, and yesterday's
        /// temporary modifiers (tourist wave) expire here.
        /// </summary>
        private void HandleDayChanged(int day)
        {
            if (_events != null)
            {
                _events.BeginDay(day);
            }
        }

        private void HandleEventTriggered(HotelEventData data)
        {
            if (data == null)
            {
                return;
            }

            PlayCue(SoundCue.Notification);

            HotelEventDefinition definition = EventCatalog.DefinitionOf(data.Type);
            if (definition != null)
            {
                Notify(LocKeys.NoticeEventTriggered, Label(definition.TitleKey));
            }
        }

        private void HandleEventOutcome(string key, decimal amount)
        {
            if (amount > 0m)
            {
                Notify(key, CurrencyFormatter.Format(amount));
            }
            else
            {
                Notify(key);
            }
        }

        private void HandleMilestoneCompleted(MilestoneData data)
        {
            if (data == null || data.Definition == null)
            {
                return;
            }

            PlayCue(SoundCue.Notification);
            Notify(LocKeys.NoticeMilestone,
                Label(data.Definition.TitleKey),
                CurrencyFormatter.Format(data.Definition.Reward));
        }

        private void HandlePriceChanged(int step, decimal multiplier)
        {
            if (_localization == null)
            {
                return;
            }

            Notify(LocKeys.NoticePriceChanged, _localization.Get(PricingCatalog.StepLocKey(step)));
        }

        private void HandleMuteChanged(bool muted)
        {
            Notify(muted ? LocKeys.NoticeAudioMuted : LocKeys.NoticeAudioUnmuted);
        }

        private void PlayCue(SoundCue cue)
        {
            if (_audio != null)
            {
                _audio.Play(cue);
            }
        }

        /// <summary>
        /// Mirrors maintenance spend into the hotel books so the audit can show a real
        /// net profit. It never moves money: EconomyManager already did that.
        /// </summary>
        private void HandleTransactionRecorded(TransactionRecord record)
        {
            PlayCue(SoundCue.CashRegister);

            if (_hotel == null || record.Category != TransactionCategory.Maintenance || record.Amount >= 0m)
            {
                return;
            }

            _hotel.RecordMaintenanceSpend(-record.Amount);
        }

        private void HandleCommissionCharged(decimal amount, string description)
        {
            if (_economy != null)
            {
                _economy.TrySpend(amount, TransactionCategory.Commission, description);
            }
        }

        private void HandleTipReceived(decimal amount, string description)
        {
            if (_economy != null)
            {
                _economy.AddRevenue(amount, TransactionCategory.Other, description);
            }
        }

        private void HandleFolioSettled(GuestData guest, decimal total)
        {
            if (guest == null || total <= 0m)
            {
                return;
            }

            if (_economy != null)
            {
                _economy.AddRevenue(total, TransactionCategory.ExtraRevenue,
                    $"Folio · {guest.fullName}");
            }

            Notify(LocKeys.NoticeFolioSettled, guest.fullName, CurrencyFormatter.Format(total));
        }

        private void HandleExtraChargePosted(GuestData guest, ExtraChargeType type, decimal amount)
        {
            Notify(LocKeys.NoticeExtraCharge, Label(type.ToLocKey()), CurrencyFormatter.Format(amount));
        }

        private void HandleReviewReceived(GuestReview review)
        {
            if (review != null)
            {
                Notify(LocKeys.NoticeReviewReceived, review.guestName, review.stars);
            }
        }

        private void HandleStarRatingChanged(float stars)
        {
            Notify(LocKeys.NoticeStarsChanged,
                stars.ToString("0.0", CultureInfo.InvariantCulture));

            if (_milestones != null)
            {
                _milestones.RecordStarRating(stars);
            }
        }

        private void HandleLostItemRegistered(LostItemData item)
        {
            if (item != null)
            {
                Notify(LocKeys.NoticeLostItemFound, Label(item.ToLocKey()), item.roomNumber);
            }
        }

        private void HandleLostItemReturned(LostItemData item)
        {
            if (item == null)
            {
                return;
            }

            decimal tip = _hotel != null ? _hotel.LostItemTip : 0m;
            Notify(LocKeys.NoticeLostItemReturned, Label(item.ToLocKey()),
                CurrencyFormatter.Format(tip));
        }

        private void HandleGuestBlacklisted(GuestData guest)
        {
            if (guest != null)
            {
                Notify(LocKeys.NoticeBlacklisted, guest.fullName);
            }
        }

        private void HandleRoomInspected(RoomController room)
        {
            if (room != null)
            {
                Notify(LocKeys.NoticeInspected, room.RoomNumber);
            }

            if (_milestones != null)
            {
                _milestones.RecordInspection();
            }
        }

        private void HandleStaffHired(StaffData employee)
        {
            if (employee != null)
            {
                Notify(LocKeys.NoticeStaffHired, Label(employee.LocKey));
            }

            if (_milestones != null)
            {
                _milestones.RecordHire();
            }
        }

        private void HandleStaffFired(StaffData employee)
        {
            if (employee != null)
            {
                Notify(LocKeys.NoticeStaffFired, Label(employee.LocKey));
            }
        }

        private void HandleRoomUpgraded(RoomController room, RoomUpgradeType type)
        {
            if (room != null)
            {
                Notify(LocKeys.NoticeRoomUpgraded,
                    Label(RoomUpgradeCatalog.LocKeyOf(type)), room.RoomNumber);
            }

            if (_milestones != null)
            {
                _milestones.RecordUpgrade();
            }
        }

        private void HandleFloorTwoUnlocked()
        {
            Notify(LocKeys.NoticeFloorTwo);

            if (_milestones != null)
            {
                _milestones.RecordFloorTwo();
            }
        }

        /// <summary>Resolves a localization key for use as an argument inside a toast.</summary>
        private string Label(string key)
        {
            return _localization != null ? _localization.Get(key) : key;
        }

        private void HandleMaintenanceRequested(RoomController room, string issueKey)
        {
            if (_housekeeping == null)
            {
                return;
            }

            MaintenanceRequestResult result = _housekeeping.TryQueueMaintenance(room, issueKey);

            switch (result)
            {
                case MaintenanceRequestResult.CannotAfford:
                    Notify(LocKeys.NoticeMaintenanceUnaffordable);
                    break;
                case MaintenanceRequestResult.Unavailable:
                    Notify(LocKeys.NoticeMaintenanceUnavailable);
                    break;
            }
        }

        private void HandleGuestRegistered(GuestData guest)
        {
            PlayCue(SoundCue.ReceptionBell);

            if (guest != null)
            {
                Notify(LocKeys.NoticeGuestArrived, guest.fullName);
            }
        }

        private void HandleGuestCheckedIn(GuestData guest, RoomController room)
        {
            if (_milestones != null)
            {
                _milestones.RecordCheckIn();
            }
        }

        private void HandleGuestCheckedOut(GuestData guest, RoomController room)
        {
            if (guest != null && room != null)
            {
                Notify(LocKeys.NoticeGuestCheckedOut, guest.fullName, room.RoomNumber);
            }

            // The quality inspector's verdict is decided at checkout.
            if (_events != null)
            {
                _events.HandleGuestCheckedOut(guest, room);
            }
        }

        private void HandleCleaningQueued(CleaningTask task)
        {
            if (task != null)
            {
                Notify(LocKeys.NoticeCleaningQueued, task.roomNumber);
            }
        }

        private void HandleCleaningCompleted(CleaningTask task)
        {
            PlayCue(SoundCue.TaskComplete);

            if (task != null)
            {
                Notify(LocKeys.NoticeCleaningDone, task.roomNumber);
            }
        }

        private void HandleMaintenanceStarted(MaintenanceTask task)
        {
            if (task != null)
            {
                Notify(LocKeys.NoticeMaintenanceStarted, task.roomNumber);
            }
        }

        private void HandleMaintenanceCompleted(MaintenanceTask task)
        {
            PlayCue(SoundCue.TaskComplete);

            if (task != null)
            {
                Notify(LocKeys.NoticeMaintenanceDone, task.roomNumber);
            }
        }

        /// <summary>Localizes a key and forwards it to the HUD toast area.</summary>
        private void Notify(string key, params object[] args)
        {
            if (_suppressNotifications || _hud == null || _localization == null)
            {
                return;
            }

            _hud.ShowNotification(_localization.Get(key, args));
        }

        private void ValidateReferences()
        {
            if (_time == null) Debug.LogError("[GameManager] TimeManager is not assigned.", this);
            if (_economy == null) Debug.LogError("[GameManager] EconomyManager is not assigned.", this);
            if (_saveLoad == null) Debug.LogError("[GameManager] SaveLoadManager is not assigned.", this);
            if (_localization == null) Debug.LogError("[GameManager] LocalizationManager is not assigned.", this);
            if (_hotel == null) Debug.LogError("[GameManager] HotelManager is not assigned.", this);
            if (_housekeeping == null) Debug.LogError("[GameManager] HousekeepingManager is not assigned.", this);
            if (_spawner == null) Debug.LogError("[GameManager] GuestSpawner is not assigned.", this);
        }
    }
}

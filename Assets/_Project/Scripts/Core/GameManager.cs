using HotelTycoon.AI;
using HotelTycoon.Hotel;
using HotelTycoon.Housekeeping;
using HotelTycoon.Interaction;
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

        [Header("Player & UI")]
        [SerializeField] private PlayerInteraction _playerInteraction;
        [SerializeField] private HUDManager _hud;
        [SerializeField] private FrontDeskUI _frontDeskUI;
        [SerializeField] private NightAuditUI _nightAuditUI;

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

            if (_spawner != null)
            {
                _spawner.Initialize(_hotel, _time);
            }

            if (_playerInteraction != null)
            {
                _playerInteraction.Initialize(_localization);
            }

            if (_hud != null)
            {
                _hud.Initialize(_time, _economy, _hotel, _housekeeping, _playerInteraction, _localization);
            }

            if (_frontDeskUI != null)
            {
                _frontDeskUI.Initialize(_hotel, _localization);
            }

            if (_nightAuditUI != null)
            {
                _nightAuditUI.Initialize(_hotel, _time, _localization);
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

                if (_hotel != null)
                {
                    _time.CheckoutTimeTriggered += _hotel.ProcessScheduledCheckOuts;
                }
            }

            if (_hotel != null)
            {
                _hotel.RevenueGenerated += HandleRevenueGenerated;
                _hotel.GuestRegistered += HandleGuestRegistered;
                _hotel.GuestCheckedOut += HandleGuestCheckedOut;
                _hotel.MaintenanceRequested += HandleMaintenanceRequested;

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

            if (_housekeeping != null)
            {
                _housekeeping.CleaningQueued += HandleCleaningQueued;
                _housekeeping.CleaningCompleted += HandleCleaningCompleted;
                _housekeeping.MaintenanceStarted += HandleMaintenanceStarted;
                _housekeeping.MaintenanceCompleted += HandleMaintenanceCompleted;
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

                if (_hotel != null)
                {
                    _time.CheckoutTimeTriggered -= _hotel.ProcessScheduledCheckOuts;
                }
            }

            if (_hotel != null)
            {
                _hotel.RevenueGenerated -= HandleRevenueGenerated;
                _hotel.GuestRegistered -= HandleGuestRegistered;
                _hotel.GuestCheckedOut -= HandleGuestCheckedOut;
                _hotel.MaintenanceRequested -= HandleMaintenanceRequested;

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

            if (_housekeeping != null)
            {
                _housekeeping.CleaningQueued -= HandleCleaningQueued;
                _housekeeping.CleaningCompleted -= HandleCleaningCompleted;
                _housekeeping.MaintenanceStarted -= HandleMaintenanceStarted;
                _housekeeping.MaintenanceCompleted -= HandleMaintenanceCompleted;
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

            _hotel.RunNightAudit(day);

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
            if (guest != null)
            {
                Notify(LocKeys.NoticeGuestArrived, guest.fullName);
            }
        }

        private void HandleGuestCheckedOut(GuestData guest, RoomController room)
        {
            if (guest != null && room != null)
            {
                Notify(LocKeys.NoticeGuestCheckedOut, guest.fullName, room.RoomNumber);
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

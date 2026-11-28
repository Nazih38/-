using System;
using System.Collections;
using System.Collections.Generic;
using HotelTycoon.Core;
using HotelTycoon.Hotel;
using UnityEngine;

namespace HotelTycoon.Housekeeping
{
    public enum MaintenanceRequestResult
    {
        Queued = 0,
        Unavailable = 1,
        CannotAfford = 2
    }

    /// <summary>
    /// Owns cleaning and maintenance jobs. It listens to room status changes (wired by
    /// GameManager), turns "NeedsCleaning" into a timed job, and returns the room to
    /// "Vacant" when the job finishes.
    ///
    /// All jobs are advanced by ONE coroutine, which keeps simulation cost flat and
    /// independent of how many rooms the hotel has.
    /// </summary>
    public sealed class HousekeepingManager : MonoBehaviour
    {
        [Header("Cleaning")]
        [SerializeField, Min(1f)] private float _cleaningDurationSeconds = 25f;

        [Header("Maintenance")]
        [SerializeField, Min(1f)] private float _maintenanceDurationSeconds = 45f;
        [SerializeField, Min(0f)] private double _maintenanceCalloutCost = 150d;

        [Tooltip("Call-out price once a Maintenance Tech is on staff (Phase 3).")]
        [SerializeField, Min(0f)] private double _maintenanceTechCalloutCost = 100d;

        [Header("Staff effects (Phase 3)")]
        [Tooltip("Housekeeper: half the cleaning time and an automatic inspection.")]
        [SerializeField, Range(0.1f, 1f)] private float _housekeeperCleaningScale = 0.5f;

        [Tooltip("Maintenance Tech: half the repair time.")]
        [SerializeField, Range(0.1f, 1f)] private float _maintenanceTechDurationScale = 0.5f;

        [Header("Lost & found")]
        [Tooltip("Chance that cleaning a room turns up something the last guest left behind.")]
        [SerializeField, Range(0f, 1f)] private float _lostItemChance = 0.25f;

        private readonly List<CleaningTask> _cleaningTasks = new List<CleaningTask>();
        private readonly List<MaintenanceTask> _maintenanceTasks = new List<MaintenanceTask>();

        private HotelManager _hotel;
        private EconomyManager _economy;
        private bool _housekeeperHired;
        private bool _maintenanceTechHired;

        public IReadOnlyList<CleaningTask> CleaningTasks => _cleaningTasks;
        public IReadOnlyList<MaintenanceTask> MaintenanceTasks => _maintenanceTasks;
        public int PendingCleaningCount => _cleaningTasks.Count;
        public int PendingMaintenanceCount => _maintenanceTasks.Count;
        public bool HousekeeperHired => _housekeeperHired;
        public bool MaintenanceTechHired => _maintenanceTechHired;

        /// <summary>Base call-out price, before any staff discount.</summary>
        public decimal MaintenanceCalloutCost => EffectiveMaintenanceCalloutCost;

        public decimal EffectiveMaintenanceCalloutCost =>
            (decimal)(_maintenanceTechHired ? _maintenanceTechCalloutCost : _maintenanceCalloutCost);

        public float EffectiveCleaningDuration =>
            _cleaningDurationSeconds * (_housekeeperHired ? _housekeeperCleaningScale : 1f);

        public float EffectiveMaintenanceDuration =>
            _maintenanceDurationSeconds * (_maintenanceTechHired ? _maintenanceTechDurationScale : 1f);

        /// <summary>Pushed by StaffManager when the roster changes.</summary>
        public void SetHousekeeperHired(bool hired)
        {
            if (_housekeeperHired == hired)
            {
                return;
            }

            _housekeeperHired = hired;
            HousekeepingChanged?.Invoke();
        }

        public void SetMaintenanceTechHired(bool hired)
        {
            if (_maintenanceTechHired == hired)
            {
                return;
            }

            _maintenanceTechHired = hired;
            HousekeepingChanged?.Invoke();
        }

        public event Action<CleaningTask> CleaningQueued;
        public event Action<CleaningTask> CleaningCompleted;
        public event Action<MaintenanceTask> MaintenanceStarted;
        public event Action<MaintenanceTask> MaintenanceCompleted;

        /// <summary>Something was found while cleaning. GameManager forwards it to the hotel.</summary>
        public event Action<LostItemData> LostItemFound;

        public event Action HousekeepingChanged;

        public void Initialize(HotelManager hotel, EconomyManager economy)
        {
            _hotel = hotel;
            _economy = economy;

            // Catch rooms that were already dirty (or out of order) in the authored scene.
            if (_hotel != null)
            {
                IReadOnlyList<RoomController> rooms = _hotel.Rooms;
                for (int i = 0; i < rooms.Count; i++)
                {
                    RoomController room = rooms[i];
                    if (room == null)
                    {
                        continue;
                    }

                    if (room.Status == RoomStatus.NeedsCleaning)
                    {
                        QueueCleaning(room);
                    }
                    else if (room.Status == RoomStatus.UnderMaintenance)
                    {
                        RestoreMaintenanceTask(room);
                    }
                }
            }

            StartCoroutine(TaskTicker());
        }

        /// <summary>Hotel event handler: a dirty room gets a cleaning job; a restored repair keeps going.</summary>
        public void OnRoomStatusChanged(RoomController room, RoomStatus previous, RoomStatus current)
        {
            if (current == RoomStatus.NeedsCleaning)
            {
                QueueCleaning(room);
                return;
            }

            // Job progress is not persisted. Without this, a room saved mid-repair would be
            // restored as UnderMaintenance with no task and would stay out of service forever.
            if (current == RoomStatus.UnderMaintenance && room != null && !HasMaintenanceTask(room.RoomId))
            {
                RestoreMaintenanceTask(room);
            }
        }

        /// <summary>
        /// Re-creates the job for a room that was already out of order when the game loaded.
        /// The call-out fee was paid before saving, so restoring is free.
        /// </summary>
        private void RestoreMaintenanceTask(RoomController room)
        {
            MaintenanceTask task = new MaintenanceTask(
                room.RoomId,
                room.RoomNumber,
                LocKeys.MaintenanceGuestReported,
                EffectiveMaintenanceDuration,
                0d);

            _maintenanceTasks.Add(task);
            MaintenanceStarted?.Invoke(task);
            HousekeepingChanged?.Invoke();
        }

        public void QueueCleaning(RoomController room)
        {
            if (room == null || HasCleaningTask(room.RoomId))
            {
                return;
            }

            CleaningTask task = new CleaningTask(room.RoomId, room.RoomNumber, EffectiveCleaningDuration);
            _cleaningTasks.Add(task);

            CleaningQueued?.Invoke(task);
            HousekeepingChanged?.Invoke();
        }

        /// <summary>
        /// Charges the call-out fee first, then takes the room out of service. If the
        /// hotel cannot pay, nothing changes and the caller gets a reason to localize.
        /// </summary>
        public MaintenanceRequestResult TryQueueMaintenance(RoomController room, string issueKey)
        {
            if (room == null ||
                room.Status == RoomStatus.Occupied ||
                room.Status == RoomStatus.UnderMaintenance ||
                HasMaintenanceTask(room.RoomId))
            {
                return MaintenanceRequestResult.Unavailable;
            }

            decimal cost = EffectiveMaintenanceCalloutCost;

            if (_economy != null &&
                !_economy.TrySpend(cost, TransactionCategory.Maintenance, $"Maintenance · room {room.RoomNumber}"))
            {
                return MaintenanceRequestResult.CannotAfford;
            }

            // The task is registered before the status change so the status listener sees
            // an existing job and never queues a second, free one.
            MaintenanceTask task = new MaintenanceTask(
                room.RoomId,
                room.RoomNumber,
                issueKey,
                EffectiveMaintenanceDuration,
                (double)cost);

            _maintenanceTasks.Add(task);
            room.SetStatus(RoomStatus.UnderMaintenance);

            MaintenanceStarted?.Invoke(task);
            HousekeepingChanged?.Invoke();
            return MaintenanceRequestResult.Queued;
        }

        private IEnumerator TaskTicker()
        {
            while (true)
            {
                float deltaTime = Time.deltaTime;
                TickTasks(deltaTime);
                yield return null;
            }
        }

        private void TickTasks(float deltaTime)
        {
            for (int i = _cleaningTasks.Count - 1; i >= 0; i--)
            {
                CleaningTask task = _cleaningTasks[i];
                task.Tick(deltaTime);

                if (!task.IsComplete)
                {
                    continue;
                }

                _cleaningTasks.RemoveAt(i);

                RoomController room = ResolveRoom(task.roomId);
                if (room != null && room.Status == RoomStatus.NeedsCleaning)
                {
                    room.SetStatus(RoomStatus.Vacant);

                    // A housekeeper does the supervisor's walk-through as well, so the
                    // room is ready for the +8 inspection bonus with no player action.
                    if (_housekeeperHired && _hotel != null)
                    {
                        _hotel.TryInspectRoom(room);
                    }
                }

                TryFindLostItem(room, task);

                CleaningCompleted?.Invoke(task);
                HousekeepingChanged?.Invoke();
            }

            for (int i = _maintenanceTasks.Count - 1; i >= 0; i--)
            {
                MaintenanceTask task = _maintenanceTasks[i];
                task.Tick(deltaTime);

                if (!task.IsComplete)
                {
                    continue;
                }

                _maintenanceTasks.RemoveAt(i);

                RoomController room = ResolveRoom(task.roomId);
                if (room != null && room.Status == RoomStatus.UnderMaintenance)
                {
                    room.SetStatus(RoomStatus.Vacant);
                }

                MaintenanceCompleted?.Invoke(task);
                HousekeepingChanged?.Invoke();
            }
        }

        /// <summary>
        /// Roll for a left-behind item as the room is turned over. Only rooms whose last
        /// guest is known can produce one, so a freshly built scene never invents items.
        /// </summary>
        private void TryFindLostItem(RoomController room, CleaningTask task)
        {
            if (room == null || _lostItemChance <= 0f || string.IsNullOrEmpty(room.LastGuestName))
            {
                return;
            }

            if (UnityEngine.Random.value > _lostItemChance)
            {
                return;
            }

            LostItemType type = LostItemCatalog.All[
                UnityEngine.Random.Range(0, LostItemCatalog.All.Count)];

            LostItemData item = new LostItemData(
                type,
                room.RoomNumber,
                room.LastGuestId,
                room.LastGuestName,
                _hotel != null ? _hotel.CurrentDay : 1);

            LostItemFound?.Invoke(item);
        }

        private bool HasCleaningTask(string roomId)
        {
            for (int i = 0; i < _cleaningTasks.Count; i++)
            {
                if (_cleaningTasks[i].roomId == roomId)
                {
                    return true;
                }
            }

            return false;
        }

        private bool HasMaintenanceTask(string roomId)
        {
            for (int i = 0; i < _maintenanceTasks.Count; i++)
            {
                if (_maintenanceTasks[i].roomId == roomId)
                {
                    return true;
                }
            }

            return false;
        }

        private RoomController ResolveRoom(string roomId)
        {
            return _hotel != null && _hotel.TryGetRoom(roomId, out RoomController room) ? room : null;
        }
    }
}

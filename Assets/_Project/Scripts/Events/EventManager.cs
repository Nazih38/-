using System;
using System.Collections.Generic;
using HotelTycoon.AI;
using HotelTycoon.Core;
using HotelTycoon.Hotel;
using UnityEngine;

namespace HotelTycoon.Events
{
    /// <summary>
    /// Owns the random daily event: at most one per hotel day, rolled at midnight with a
    /// configurable chance. It never reads the clock or the hotel books directly: the
    /// composition root calls <see cref="BeginDay"/> and <see cref="Tick"/>, and this
    /// class only talks to the managers it was handed in Initialize.
    ///
    /// Temporary modifiers (tourist wave) are reset at the start of every day, so a
    /// saved game can never keep a boost alive forever.
    /// </summary>
    public sealed class EventManager : MonoBehaviour, ISaveable
    {
        [Header("Roll")]
        [Tooltip("Chance that a hotel day starts with an event once the first day is behind us.")]
        [SerializeField, Range(0f, 1f)] private float _chance = 0.4f;

        [Tooltip("Day 1 is a calm tutorial day; events can start from this day.")]
        [SerializeField, Min(1)] private int _firstEventDay = 2;

        [Header("Power outage")]
        [Tooltip("Price of the emergency generator that avoids the satisfaction penalty.")]
        [SerializeField, Min(0)] private double _generatorCost = 120d;

        [Tooltip("Satisfaction every in-house guest loses when the hotel waits it out.")]
        [SerializeField] private float _outageSatisfactionPenalty = -10f;

        [Header("Tourist wave")]
        [Tooltip("Arrival-rate multiplier for the current day.")]
        [SerializeField, Min(0.1f)] private float _waveArrivalBoost = 1.5f;

        [Tooltip("Guest budget multiplier for the current day.")]
        [SerializeField, Min(0.1f)] private float _waveBudgetBoost = 1.2f;

        [Header("Noise complaint")]
        [Tooltip("Satisfaction lost by guests on the same floor when the complaint is ignored.")]
        [SerializeField] private float _noiseSatisfactionPenalty = -12f;

        [Tooltip("In-game hours the player has to settle the complaint before it expires.")]
        [SerializeField, Min(1)] private int _noiseDeadlineHours = 2;

        [Header("Quality inspector")]
        [Tooltip("Grant paid when the inspector stays in an inspected, upgraded room.")]
        [SerializeField, Min(0)] private double _inspectorGrant = 250d;

        private HotelManager _hotel;
        private EconomyManager _economy;
        private GuestSpawner _spawner;

        private HotelEventData _active;
        private int _lastEventDay;
        private int _currentDay = 1;
        private int _currentHour;

        /// <summary>Allows the QA harness and debug tools to suppress the midnight roll.</summary>
        public bool AutoTriggerEnabled { get; set; } = true;

        public HotelEventData ActiveEvent => _active;
        public bool HasPendingEvent => _active != null && _active.state == (int)HotelEventState.Pending;

        public decimal GeneratorCost => (decimal)_generatorCost;
        public decimal InspectorGrant => (decimal)_inspectorGrant;
        public float WaveArrivalBoost => _waveArrivalBoost;
        public float WaveBudgetBoost => _waveBudgetBoost;
        public float OutageSatisfactionPenalty => _outageSatisfactionPenalty;
        public float NoiseSatisfactionPenalty => _noiseSatisfactionPenalty;
        public int LastEventDay => _lastEventDay;

        /// <summary>Raised when a new event becomes the active banner.</summary>
        public event Action<HotelEventData> EventTriggered;

        /// <summary>event, choice, applied. Applied is false when payment failed.</summary>
        public event Action<HotelEventData, EventChoice, bool> EventResolved;

        /// <summary>Raised when an ignored complaint ran out of time.</summary>
        public event Action<HotelEventData> EventExpired;

        /// <summary>Raised when there is no longer an event to show.</summary>
        public event Action EventCleared;

        /// <summary>Localization key plus an optional cash amount for a toast.</summary>
        public event Action<string, decimal> OutcomeReported;

        public void Initialize(HotelManager hotel, EconomyManager economy, GuestSpawner spawner)
        {
            _hotel = hotel;
            _economy = economy;
            _spawner = spawner;

            _active = null;
            _lastEventDay = 0;
            _currentDay = hotel != null ? Mathf.Max(1, hotel.CurrentDay) : 1;
            _currentHour = 0;

            ResetTemporaryModifiers();
        }

        // ----- Day roll ------------------------------------------------------

        /// <summary>
        /// Starts a hotel day. Expires yesterday's pending event, clears the temporary
        /// modifiers, then rolls today's event. Returns true when an event was triggered.
        /// </summary>
        public bool BeginDay(int day)
        {
            _currentDay = Mathf.Max(1, day);

            ResetTemporaryModifiers();

            if (HasPendingEvent)
            {
                ExpireActive();
            }
            else if (_active != null && _active.state == (int)HotelEventState.Resolved)
            {
                _active = null;
                EventCleared?.Invoke();
            }

            if (!AutoTriggerEnabled || _currentDay < _firstEventDay || _currentDay == _lastEventDay)
            {
                return false;
            }

            if (UnityEngine.Random.value > _chance)
            {
                return false;
            }

            return TriggerEvent(EventCatalog.At(UnityEngine.Random.Range(0, EventCatalog.Count)));
        }

        /// <summary>Forces one event regardless of the roll (used by tests and debug tools).</summary>
        public bool TriggerEvent(EventType type)
        {
            if (HasPendingEvent)
            {
                return false;
            }

            HotelEventDefinition definition = EventCatalog.DefinitionOf(type);
            if (definition == null)
            {
                return false;
            }

            _active = new HotelEventData
            {
                type = (int)type,
                state = (int)HotelEventState.Pending,
                choice = (int)EventChoice.None,
                day = _currentDay,
                deadlineTotalHours = _currentDay * 24 + _currentHour + _noiseDeadlineHours,
                floor = _hotel != null ? _hotel.FirstOccupiedFloor : 1
            };

            _lastEventDay = _currentDay;

            switch (type)
            {
                case EventType.TouristWave:
                    if (_hotel != null)
                    {
                        _hotel.SetGuestBudgetMultiplier(_waveBudgetBoost);
                    }

                    if (_spawner != null)
                    {
                        _spawner.SetEventArrivalMultiplier(_waveArrivalBoost);
                    }

                    break;

                case EventType.QualityInspector:
                    SpawnInspector();
                    break;
            }

            EventTriggered?.Invoke(_active);
            return true;
        }

        /// <summary>Resolves the pending event with the player's choice.</summary>
        public EventResolutionResult Resolve(EventChoice choice)
        {
            if (_active == null)
            {
                return EventResolutionResult.NoEvent;
            }

            if (_active.state != (int)HotelEventState.Pending)
            {
                return EventResolutionResult.AlreadyResolved;
            }

            HotelEventDefinition definition = EventCatalog.DefinitionOf(_active.Type);
            if (definition == null || (choice != definition.FirstChoice && choice != definition.SecondChoice))
            {
                return EventResolutionResult.WrongChoice;
            }

            EventResolutionResult result = EventResolutionResult.Resolved;

            switch (_active.Type)
            {
                case EventType.PowerOutage:
                    if (choice == EventChoice.PayGenerator)
                    {
                        bool paid = _economy != null && _economy.TrySpend(
                            (decimal)_generatorCost,
                            TransactionCategory.Bonus,
                            "Emergency generator");

                        if (paid)
                        {
                            ReportOutcome(LocKeys.NoticeGeneratorPaid, (decimal)_generatorCost);
                        }
                        else
                        {
                            ApplyOutagePenalty();
                            result = EventResolutionResult.CouldNotAfford;
                        }
                    }
                    else
                    {
                        ApplyOutagePenalty();
                    }

                    break;

                case EventType.NoiseComplaint:
                    if (choice == EventChoice.IgnoreNoise)
                    {
                        ApplyNoisePenalty();
                    }
                    else
                    {
                        ReportOutcome(LocKeys.NoticeNoiseHandled, 0m);
                    }

                    break;

                case EventType.TouristWave:
                    ReportOutcome(LocKeys.NoticeTouristWave, 0m);
                    break;
            }

            _active.state = (int)HotelEventState.Resolved;
            _active.choice = (int)choice;

            EventResolved?.Invoke(_active, choice, result == EventResolutionResult.Resolved);
            return result;
        }

        /// <summary>Hourly hook. Ignored noise complaints expire after their deadline.</summary>
        public void Tick(int day, int hour)
        {
            _currentDay = Mathf.Max(1, day);
            _currentHour = Mathf.Clamp(hour, 0, 23);

            if (!HasPendingEvent || _active.Type != EventType.NoiseComplaint)
            {
                return;
            }

            if (_currentDay * 24 + _currentHour < _active.deadlineTotalHours)
            {
                return;
            }

            ApplyNoisePenalty();
            _active.state = (int)HotelEventState.Expired;
            _active.choice = (int)EventChoice.IgnoreNoise;

            EventExpired?.Invoke(_active);
        }

        /// <summary>Drops the current event and its modifiers without consequences.</summary>
        public void Clear()
        {
            ResetTemporaryModifiers();
            _active = null;
            EventCleared?.Invoke();
        }

        /// <summary>
        /// Checkout hook: the inspector's verdict is decided by the room it received.
        /// Awards the grant for an inspected room that owns at least one upgrade.
        /// </summary>
        public void HandleGuestCheckedOut(GuestData guest, RoomController room)
        {
            if (guest == null || !guest.isInspector)
            {
                return;
            }

            bool granted = room != null && guest.roomWasInspected && room.UpgradeCount > 0;

            if (granted)
            {
                if (_economy != null)
                {
                    _economy.AddRevenue((decimal)_inspectorGrant, TransactionCategory.Bonus,
                        "Excellence grant");
                }

                if (_hotel != null)
                {
                    _hotel.AddBonusReview(guest, 5, LocKeys.ReviewInspectorGrant);
                }

                ReportOutcome(LocKeys.NoticeInspectorGrant, (decimal)_inspectorGrant);
            }
            else
            {
                if (_hotel != null)
                {
                    _hotel.AddBonusReview(guest, 3, LocKeys.ReviewInspectorNoGrant);
                }

                ReportOutcome(LocKeys.NoticeInspectorNoGrant, 0m);
            }

            if (HasPendingEvent && _active.Type == EventType.QualityInspector)
            {
                _active.state = (int)HotelEventState.Resolved;
                _active.choice = (int)EventChoice.Acknowledge;
                EventResolved?.Invoke(_active, EventChoice.Acknowledge, true);
            }
        }

        // ----- Internals -----------------------------------------------------

        private void SpawnInspector()
        {
            if (_spawner == null)
            {
                return;
            }

            GuestData inspector = _spawner.SpawnInspector();
            if (inspector != null)
            {
                _active.inspectorGuestId = inspector.guestId;
                ReportOutcome(LocKeys.NoticeInspectorArrived, 0m);
            }
        }

        private void ApplyOutagePenalty()
        {
            if (_hotel != null)
            {
                _hotel.ApplySatisfactionToAllInHouse(_outageSatisfactionPenalty);
            }

            ReportOutcome(LocKeys.NoticeOutagePenalty, 0m);
        }

        private void ApplyNoisePenalty()
        {
            if (_hotel != null)
            {
                _hotel.ApplySatisfactionToFloor(_active != null ? _active.floor : 1,
                    _noiseSatisfactionPenalty);
            }

            ReportOutcome(LocKeys.NoticeNoisePenalty, 0m);
        }

        private void ExpireActive()
        {
            if (_active == null)
            {
                return;
            }

            if (_active.Type == EventType.NoiseComplaint)
            {
                ApplyNoisePenalty();
            }

            _active.state = (int)HotelEventState.Expired;
            _active.choice = (int)EventChoice.IgnoreNoise;
            EventExpired?.Invoke(_active);
        }

        private void ResetTemporaryModifiers()
        {
            if (_hotel != null)
            {
                _hotel.SetGuestBudgetMultiplier(1f);
            }

            if (_spawner != null)
            {
                _spawner.SetEventArrivalMultiplier(1f);
            }
        }

        private void ReportOutcome(string key, decimal amount)
        {
            OutcomeReported?.Invoke(key, amount);
        }

        // ----- Persistence ---------------------------------------------------

        public void WriteTo(HotelSaveData data)
        {
            data.activeEvent = _active;
            data.lastEventDay = _lastEventDay;
        }

        public void ReadFrom(HotelSaveData data)
        {
            _active = data.activeEvent;
            _lastEventDay = Mathf.Max(0, data.lastEventDay);
            _currentDay = _hotel != null ? Mathf.Max(1, _hotel.CurrentDay) : Mathf.Max(1, data.day);
            _currentHour = 0;

            if (_active != null && _active.Type == EventType.None)
            {
                _active = null;
            }

            ResetTemporaryModifiers();

            // A tourist wave saved mid-day keeps its boost until the next midnight.
            if (HasPendingEvent && _active.Type == EventType.TouristWave)
            {
                if (_hotel != null)
                {
                    _hotel.SetGuestBudgetMultiplier(_waveBudgetBoost);
                }

                if (_spawner != null)
                {
                    _spawner.SetEventArrivalMultiplier(_waveArrivalBoost);
                }
            }
        }
    }
}

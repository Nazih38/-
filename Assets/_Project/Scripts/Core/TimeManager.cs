using System;
using System.Collections;
using UnityEngine;

namespace HotelTycoon.Core
{
    public enum GameSpeed
    {
        Paused = 0,
        Normal = 1,
        Fast = 2,
        Ultra = 3
    }

    /// <summary>
    /// Owns the in-game clock and the hotel schedule. It drives everything from a
    /// single coroutine (one Wait per frame instead of per-object Update calls) and
    /// only broadcasts events when a value actually changes.
    ///
    /// No other manager polls the clock: they subscribe to HourChanged,
    /// NightAuditTriggered or CheckoutTimeTriggered.
    /// </summary>
    public sealed class TimeManager : MonoBehaviour, ISaveable
    {
        [Header("Starting clock")]
        [SerializeField, Min(1)] private int _startDay = 1;
        [SerializeField, Range(0, 23)] private int _startHour = 8;
        [SerializeField, Range(0, 59)] private int _startMinute = 0;

        [Header("Pacing")]
        [Tooltip("Real seconds needed to advance one in-game minute at normal speed.")]
        [SerializeField, Min(0.01f)] private float _realSecondsPerGameMinute = 1f;

        [SerializeField] private GameSpeed _startSpeed = GameSpeed.Normal;

        [Tooltip("Multiplier per GameSpeed value: Paused, Normal, Fast, Ultra.")]
        [SerializeField] private float[] _speedMultipliers = { 0f, 1f, 4f, 12f };

        [Header("Hotel schedule")]
        [SerializeField, Range(0, 23)] private int _nightAuditHour = 3;
        [SerializeField, Range(0, 23)] private int _checkoutHour = 11;

        public int Day { get; private set; }
        public int Hour { get; private set; }
        public int Minute { get; private set; }

        public int NightAuditHour => _nightAuditHour;
        public int CheckoutHour => _checkoutHour;
        public GameSpeed Speed => _speed;
        public bool IsPaused => _speed == GameSpeed.Paused;
        public float RealSecondsPerGameMinute => _realSecondsPerGameMinute;

        /// <summary>Raised once per in-game minute (UI should read properties, not allocate).</summary>
        public event Action ClockTicked;
        public event Action<int> HourChanged;
        public event Action<int> DayChanged;
        public event Action<GameSpeed> SpeedChanged;

        /// <summary>Raised when the clock reaches the audit hour.</summary>
        public event Action<int> NightAuditTriggered;

        /// <summary>Raised when the clock reaches checkout time.</summary>
        public event Action<int> CheckoutTimeTriggered;

        private GameSpeed _speed;
        private GameSpeed _speedBeforePause = GameSpeed.Normal;
        private float _minuteAccumulator;

        public void Initialize()
        {
            Day = Mathf.Max(1, _startDay);
            Hour = Mathf.Clamp(_startHour, 0, 23);
            Minute = Mathf.Clamp(_startMinute, 0, 59);
            _speed = _startSpeed == GameSpeed.Paused ? GameSpeed.Normal : _startSpeed;
            _speedBeforePause = _speed;
            _minuteAccumulator = 0f;

            // One coroutine ages the whole world; no Update() allocations anywhere.
            StartCoroutine(TickRoutine());

            SpeedChanged?.Invoke(_speed);
            ClockTicked?.Invoke();
        }

        private IEnumerator TickRoutine()
        {
            while (true)
            {
                if (!IsPaused)
                {
                    float multiplier = GetMultiplier(_speed);
                    _minuteAccumulator += Time.deltaTime * multiplier;

                    // Guard against huge frame spikes teleporting the clock forward.
                    int safety = 0;
                    while (_minuteAccumulator >= _realSecondsPerGameMinute && safety < 60)
                    {
                        _minuteAccumulator -= _realSecondsPerGameMinute;
                        AdvanceOneMinute();
                        safety++;
                    }
                }

                yield return null;
            }
        }

        private void AdvanceOneMinute()
        {
            Minute++;
            if (Minute >= 60)
            {
                Minute = 0;
                Hour++;

                if (Hour >= 24)
                {
                    Hour = 0;
                    Day++;
                    DayChanged?.Invoke(Day);
                }

                HourChanged?.Invoke(Hour);

                if (Hour == _nightAuditHour)
                {
                    NightAuditTriggered?.Invoke(Day);
                }

                if (Hour == _checkoutHour)
                {
                    CheckoutTimeTriggered?.Invoke(Day);
                }
            }

            ClockTicked?.Invoke();
        }

        private float GetMultiplier(GameSpeed speed)
        {
            int index = (int)speed;
            return index >= 0 && index < _speedMultipliers.Length ? _speedMultipliers[index] : 1f;
        }

        public void SetSpeed(GameSpeed speed)
        {
            if (!IsPaused && speed == GameSpeed.Paused)
            {
                _speedBeforePause = _speed;
            }

            _speed = speed;
            SpeedChanged?.Invoke(_speed);
        }

        public void Pause()
        {
            if (!IsPaused)
            {
                SetSpeed(GameSpeed.Paused);
            }
        }

        public void Resume()
        {
            if (!IsPaused)
            {
                return;
            }

            GameSpeed target = _speedBeforePause == GameSpeed.Paused ? GameSpeed.Normal : _speedBeforePause;
            SetSpeed(target);
        }

        /// <summary>Moves the clock directly (used by save/load and debug tooling).</summary>
        public void SetTime(int day, int hour, int minute)
        {
            Day = Mathf.Max(1, day);
            Hour = Mathf.Clamp(hour, 0, 23);
            Minute = Mathf.Clamp(minute, 0, 59);
            _minuteAccumulator = 0f;
            ClockTicked?.Invoke();
        }

        public void WriteTo(HotelSaveData data)
        {
            data.day = Day;
            data.hour = Hour;
            data.minute = Minute;
        }

        public void ReadFrom(HotelSaveData data)
        {
            SetTime(data.day, data.hour, data.minute);
        }
    }
}

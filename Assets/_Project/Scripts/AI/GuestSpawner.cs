using System;
using System.Collections;
using HotelTycoon.Core;
using HotelTycoon.Hotel;
using UnityEngine;

namespace HotelTycoon.AI
{
    /// <summary>
    /// Creates guest bodies on a schedule and wires each one to the hotel. Keeps a
    /// hard cap on live guests and only spawns when the hotel can actually take them,
    /// which protects both performance and the front-desk queue.
    ///
    /// It raises GuestArrived/GuestDeparted; GameManager forwards those to
    /// HotelManager and Housekeeping, so the spawner never references those systems.
    /// </summary>
    public sealed class GuestSpawner : MonoBehaviour
    {
        [Header("Prefab & navigation points")]
        [SerializeField] private GuestAI _guestPrefab;
        [SerializeField] private Transform _spawnPoint;
        [SerializeField] private Transform _frontDeskPoint;
        [SerializeField] private Transform _exitPoint;

        [Header("Pacing")]
        [SerializeField, Min(1f)] private float _secondsBetweenGuests = 18f;
        [SerializeField, Min(0f)] private float _firstGuestDelaySeconds = 8f;
        [SerializeField, Min(1)] private int _maxActiveGuests = 6;

        [Header("Name pools")]
        [SerializeField] private string[] _firstNames =
        {
            "Layla", "Omar", "Sara", "Yousef", "Nora", "Khalid", "Maya", "Tariq"
        };

        [SerializeField] private string[] _lastNames =
        {
            "Hassan", "Mansour", "Sultan", "Rahman", "Farouk", "Nasser", "Haddad", "Karim"
        };

        [Header("Guest profile")]
        [SerializeField, Min(1)] private int _maxNights = 3;
        [SerializeField, Min(1)] private int _maxPartySize = 3;

        [Header("Phase 2 profile mix")]
        [Tooltip("Share of arrivals that are VIPs. VIPs pay more and care about preferences.")]
        [SerializeField, Range(0f, 1f)] private float _vipChance = 0.2f;

        [Tooltip("Share of arrivals booked through an OTA (10% commission).")]
        [SerializeField, Range(0f, 1f)] private float _otaChance = 0.4f;

        [Tooltip("How much more a VIP is willing to spend on the room.")]
        [SerializeField, Min(1f)] private float _vipBudgetMultiplier = 1.5f;

        [Header("Reputation pacing")]
        [Tooltip("Arrival interval multiplier at 1 star and at 5 stars. Reputation drives demand.")]
        [SerializeField] private float _intervalAtOneStar = 1.35f;
        [SerializeField] private float _intervalAtFiveStars = 0.75f;

        private HotelManager _hotel;
        private TimeManager _time;
        private Coroutine _spawnRoutine;
        private bool _spawning;
        private int _activeGuestCount;

        // Phase 4: demand modifiers. The event manager owns the wave boost, the pricing
        // manager owns the discount/premium effect, and the spawner simply multiplies them.
        private float _eventArrivalMultiplier = 1f;
        private float _priceArrivalMultiplier = 1f;

        public event Action<GuestAI> GuestArrived;
        public event Action<GuestData> GuestDeparted;

        public void Initialize(HotelManager hotel, TimeManager time)
        {
            _hotel = hotel;
            _time = time;
            _eventArrivalMultiplier = 1f;
            _priceArrivalMultiplier = 1f;
        }

        /// <summary>Combined demand multiplier for the current day (1 = normal).</summary>
        public float ArrivalRateMultiplier =>
            Mathf.Max(0.1f, _eventArrivalMultiplier * _priceArrivalMultiplier);

        /// <summary>Set by EventManager for a tourist wave, reset to 1 at the next day.</summary>
        public void SetEventArrivalMultiplier(float multiplier)
        {
            _eventArrivalMultiplier = Mathf.Clamp(multiplier, 0.1f, 5f);
        }

        /// <summary>Set by PricingManager: discounts fill rooms faster, premium slows them.</summary>
        public void SetPriceArrivalMultiplier(float multiplier)
        {
            _priceArrivalMultiplier = Mathf.Clamp(multiplier, 0.1f, 5f);
        }

        public void BeginSpawning()
        {
            if (_spawning)
            {
                return;
            }

            _spawning = true;
            _spawnRoutine = StartCoroutine(SpawnRoutine());
        }

        public void StopSpawning()
        {
            _spawning = false;

            if (_spawnRoutine != null)
            {
                StopCoroutine(_spawnRoutine);
                _spawnRoutine = null;
            }
        }

        private IEnumerator SpawnRoutine()
        {
            if (_firstGuestDelaySeconds > 0f)
            {
                yield return new WaitForSeconds(_firstGuestDelaySeconds);
            }

            while (_spawning)
            {
                if (CanSpawn())
                {
                    SpawnGuest();
                }

                yield return new WaitForSeconds(EffectiveSpawnInterval);
            }
        }

        /// <summary>
        /// Reputation drives demand: a five star hotel fills faster than a one star one.
        /// Read once per spawn instead of every frame.
        /// </summary>
        public float EffectiveSpawnInterval
        {
            get
            {
                float stars = _hotel != null ? Mathf.Clamp(_hotel.StarRating, 1f, 5f) : 3f;
                float t = (stars - 1f) / 4f;
                float multiplier = Mathf.Lerp(_intervalAtOneStar, _intervalAtFiveStars, t);
                return Mathf.Max(1f, _secondsBetweenGuests * multiplier / ArrivalRateMultiplier);
            }
        }

        private bool CanSpawn()
        {
            if (_guestPrefab == null)
            {
                return false;
            }

            if (_activeGuestCount >= _maxActiveGuests)
            {
                return false;
            }

            return _hotel != null && _hotel.CanAcceptGuests;
        }

        /// <summary>Creates a random guest right now (also useful from debug UI).</summary>
        public GuestAI SpawnGuest()
        {
            if (_guestPrefab == null)
            {
                return null;
            }

            GuestData guest = BuildRandomGuest();
            return SpawnAt(guest, SpawnPosition);
        }

        /// <summary>
        /// Spawns the quality inspector for the random event: a VIP whose verdict depends
        /// on the room it receives. Returns the guest data so the event can track it.
        /// </summary>
        public GuestData SpawnInspector()
        {
            if (_guestPrefab == null)
            {
                return null;
            }

            int arrivalDay = _time != null ? _time.Day : 1;

            GuestData guest = new GuestData
            {
                guestId = Guid.NewGuid().ToString("N"),
                fullName = "Inspector Vale",
                partySize = 1,
                nights = 1,
                budget = 5000f,
                satisfaction = 85f,
                state = GuestState.Waiting,
                roomId = string.Empty,
                arrivalDay = arrivalDay,
                departureDay = arrivalDay + 1,
                isVip = true,
                isInspector = true,
                preference = GuestPreference.None,
                channel = BookingChannel.WalkIn
            };

            SpawnAt(guest, SpawnPosition);
            return guest;
        }

        /// <summary>
        /// Re-creates the visual body for a guest loaded from a save. In-house guests
        /// reappear at their room; waiting guests reappear at the entrance.
        /// </summary>
        public void RestoreGuest(GuestData guest)
        {
            if (guest == null || _guestPrefab == null)
            {
                return;
            }

            Vector3 position = SpawnPosition;

            if (guest.state == GuestState.Staying &&
                _hotel != null &&
                _hotel.TryGetRoom(guest.roomId, out RoomController room) &&
                room != null)
            {
                position = room.InteractionPoint;
            }

            SpawnAt(guest, position);
        }

        private GuestAI SpawnAt(GuestData guest, Vector3 position)
        {
            if (guest == null || _guestPrefab == null)
            {
                return null;
            }

            guest.EnsureId();
            GuestAI guestAI = Instantiate(_guestPrefab, position, Quaternion.identity);
            _activeGuestCount++;

            guestAI.Initialize(guest, _hotel, FrontDeskPosition, ExitPosition);
            guestAI.Departed += HandleGuestDeparted;

            GuestArrived?.Invoke(guestAI);
            return guestAI;
        }

        private GuestData BuildRandomGuest()
        {
            int nights = UnityEngine.Random.Range(1, Mathf.Max(1, _maxNights) + 1);
            int partySize = UnityEngine.Random.Range(1, Mathf.Max(1, _maxPartySize) + 1);
            int arrivalDay = _time != null ? _time.Day : 1;

            decimal averageRate = _hotel != null ? _hotel.AverageNightlyRate : 100m;
            float budget = (float)averageRate * nights * UnityEngine.Random.Range(1.05f, 1.6f);

            bool isVip = UnityEngine.Random.value < _vipChance;
            GuestPreference preference = PickPreference(isVip);
            BookingChannel channel = UnityEngine.Random.value < _otaChance
                ? BookingChannel.OtaBookNow
                : BookingChannel.WalkIn;

            // VIPs are willing to pay well above the rack rate, which is what lets the
            // player justify holding the suite for them.
            if (isVip)
            {
                budget *= _vipBudgetMultiplier;
            }

            return new GuestData
            {
                guestId = Guid.NewGuid().ToString("N"),
                fullName = BuildName(),
                partySize = partySize,
                nights = nights,
                budget = budget,
                satisfaction = UnityEngine.Random.Range(65f, 95f),
                state = GuestState.Waiting,
                roomId = string.Empty,
                arrivalDay = arrivalDay,
                departureDay = arrivalDay + nights,
                isVip = isVip,
                preference = preference,
                channel = channel
            };
        }

        /// <summary>VIPs always want something; regular guests usually do not mind.</summary>
        private GuestPreference PickPreference(bool isVip)
        {
            if (!isVip && UnityEngine.Random.value < 0.45f)
            {
                return GuestPreference.None;
            }

            switch (UnityEngine.Random.Range(0, 3))
            {
                case 0:
                    return GuestPreference.HighFloor;
                case 1:
                    return GuestPreference.QuietRoom;
                default:
                    return GuestPreference.SuiteOnly;
            }
        }

        private string BuildName()
        {
            string first = PickName(_firstNames);
            string last = PickName(_lastNames);
            return string.IsNullOrEmpty(first) ? last : first + " " + last;
        }

        private static string PickName(string[] pool)
        {
            if (pool == null || pool.Length == 0)
            {
                return "Guest";
            }

            return pool[UnityEngine.Random.Range(0, pool.Length)];
        }

        private void HandleGuestDeparted(GuestData guest)
        {
            _activeGuestCount = Mathf.Max(0, _activeGuestCount - 1);
            GuestDeparted?.Invoke(guest);
        }

        private Vector3 SpawnPosition => _spawnPoint != null ? _spawnPoint.position : transform.position;

        private Vector3 FrontDeskPosition => _frontDeskPoint != null ? _frontDeskPoint.position : transform.position;

        private Vector3 ExitPosition => _exitPoint != null ? _exitPoint.position : transform.position;
    }
}

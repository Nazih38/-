using System;
using HotelTycoon.Core;
using HotelTycoon.AI;
using UnityEngine;

namespace HotelTycoon.Hotel
{
    /// <summary>
    /// The five price steps a player can choose between, plus the gameplay trade-offs:
    /// a premium rate costs a little satisfaction, a discount buys goodwill and demand.
    /// </summary>
    public static class PricingCatalog
    {
        /// <summary>Offset applied to the room rate, in the range -20% .. +20%.</summary>
        public static readonly decimal[] Steps = { -0.20m, -0.10m, 0m, 0.10m, 0.20m };

        public const int BaseStep = 2;

        public static int Count => Steps.Length;

        public static decimal MultiplierAt(int index)
        {
            int clamped = Mathf.Clamp(index, 0, Steps.Length - 1);
            return 1m + Steps[clamped];
        }

        public static int ClosestStep(decimal multiplier)
        {
            int best = BaseStep;
            decimal bestDistance = decimal.MaxValue;

            for (int i = 0; i < Steps.Length; i++)
            {
                decimal distance = Math.Abs(MultiplierAt(i) - multiplier);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>
        /// Value-for-money effect applied to a guest at check-in. Overpricing costs 5
        /// satisfaction points, a discount earns 4, and the rack rate is neutral.
        /// </summary>
        public static float SatisfactionDeltaOf(decimal multiplier)
        {
            if (multiplier > 1.15m)
            {
                return -5f;
            }

            if (multiplier < 0.95m)
            {
                return 4f;
            }

            return 0f;
        }

        /// <summary>
        /// Demand effect of the price: a discount fills rooms a little faster, the
        /// premium step slows arrivals down.
        /// </summary>
        public static float ArrivalFactorOf(decimal multiplier)
        {
            if (multiplier > 1.15m)
            {
                return 0.85f;
            }

            if (multiplier < 0.95m)
            {
                return 1.2f;
            }

            return 1f;
        }

        public static string StepLocKey(int index)
        {
            switch (index)
            {
                case 0:
                    return LocKeys.PricingStepMinus20;
                case 1:
                    return LocKeys.PricingStepMinus10;
                case 3:
                    return LocKeys.PricingStepPlus10;
                case 4:
                    return LocKeys.PricingStepPlus20;
                default:
                    return LocKeys.PricingStepBase;
            }
        }
    }

    /// <summary>
    /// Owns the hotel-wide price multiplier. It applies the step to every room through
    /// HotelManager (the only owner of rooms) and pushes the demand effect into the
    /// spawner, so neither of them needs to know about pricing rules.
    ///
    /// Money is untouched here: the effective rate is calculated by RoomController and
    /// charged by HotelManager at check-in.
    /// </summary>
    public sealed class PricingManager : MonoBehaviour, ISaveable
    {
        [Header("Default stance")]
        [Tooltip("Index into PricingCatalog.Steps. 2 is the rack rate (0%).")]
        [SerializeField, Range(0, 4)] private int _stepIndex = PricingCatalog.BaseStep;

        private HotelManager _hotel;
        private GuestSpawner _spawner;

        public int StepIndex => _stepIndex;

        public decimal Multiplier => PricingCatalog.MultiplierAt(_stepIndex);

        public float ArrivalFactor => PricingCatalog.ArrivalFactorOf(Multiplier);

        /// <summary>step, multiplier.</summary>
        public event Action<int, decimal> PriceChanged;

        public void Initialize(HotelManager hotel, GuestSpawner spawner)
        {
            _hotel = hotel;
            _spawner = spawner;

            Apply(_stepIndex, notify: false);
        }

        /// <summary>Selects one of the five steps. Out-of-range indexes are refused.</summary>
        public bool SetStep(int index)
        {
            if (index < 0 || index >= PricingCatalog.Count || index == _stepIndex)
            {
                return false;
            }

            Apply(index, notify: true);
            return true;
        }

        /// <summary>Moves the price by N steps (-2 .. +2 available at the edges).</summary>
        public bool StepBy(int delta)
        {
            int target = Mathf.Clamp(_stepIndex + delta, 0, PricingCatalog.Count - 1);
            return target != _stepIndex && SetStep(target);
        }

        private void Apply(int index, bool notify)
        {
            _stepIndex = Mathf.Clamp(index, 0, PricingCatalog.Count - 1);

            if (_hotel != null)
            {
                _hotel.SetPriceMultiplier(Multiplier);
            }

            if (_spawner != null)
            {
                _spawner.SetPriceArrivalMultiplier(ArrivalFactor);
            }

            if (notify)
            {
                PriceChanged?.Invoke(_stepIndex, Multiplier);
            }
        }

        // ----- Persistence ---------------------------------------------------

        public void WriteTo(HotelSaveData data)
        {
            data.priceMultiplier = (double)Multiplier;
        }

        public void ReadFrom(HotelSaveData data)
        {
            decimal saved = (decimal)data.priceMultiplier;
            if (saved <= 0m)
            {
                saved = 1m;
            }

            _stepIndex = PricingCatalog.ClosestStep(saved);
            Apply(_stepIndex, notify: false);
        }
    }
}

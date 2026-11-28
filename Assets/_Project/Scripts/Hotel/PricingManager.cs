using System;
using HotelTycoon.Core;
using UnityEngine;

namespace HotelTycoon.Hotel
{
    /// <summary>
    /// Manages seasonal cycles, daily market events, and player-controlled dynamic pricing.
    /// Implements ISaveable and communicates solely through C# events.
    /// </summary>
    public sealed class PricingManager : MonoBehaviour, ISaveable
    {
        public const decimal MinPlayerMultiplier = 0.70m;
        public const decimal MaxPlayerMultiplier = 1.50m;

        public SeasonType CurrentSeason { get; private set; } = SeasonType.Shoulder;
        public MarketEventType ActiveEvent { get; private set; } = MarketEventType.None;
        public decimal PlayerRateMultiplier { get; private set; } = 1.00m;
        public int CurrentDay { get; private set; } = 1;

        public event Action<SeasonType> SeasonChanged;
        public event Action<MarketEventType> MarketEventChanged;
        public event Action<decimal> PlayerRateMultiplierChanged;
        public event Action PricingChanged;

        public decimal EffectiveRateMultiplier =>
            Math.Round(
                CurrentSeason.RateMultiplier() * ActiveEvent.RateMultiplier() * PlayerRateMultiplier,
                4,
                MidpointRounding.AwayFromZero);

        public float EffectiveDemandMultiplier
        {
            get
            {
                float priceElasticity = 1.0f - (float)(PlayerRateMultiplier - 1.00m) * 0.50f;
                float clampedElasticity = Math.Clamp(priceElasticity, 0.65f, 1.25f);
                return CurrentSeason.DemandMultiplier() * ActiveEvent.DemandMultiplier() * clampedElasticity;
            }
        }

        public decimal CalculateNightlyRate(decimal baseNightlyRate)
        {
            if (baseNightlyRate <= 0m)
            {
                return 0m;
            }

            return Math.Round(baseNightlyRate * EffectiveRateMultiplier, 2, MidpointRounding.AwayFromZero);
        }

        public bool SetPlayerRateMultiplier(decimal multiplier)
        {
            decimal clamped = multiplier < MinPlayerMultiplier
                ? MinPlayerMultiplier
                : (multiplier > MaxPlayerMultiplier ? MaxPlayerMultiplier : multiplier);
            clamped = Math.Round(clamped, 2, MidpointRounding.AwayFromZero);

            if (clamped == PlayerRateMultiplier)
            {
                return false;
            }

            PlayerRateMultiplier = clamped;
            PlayerRateMultiplierChanged?.Invoke(PlayerRateMultiplier);
            PricingChanged?.Invoke();
            return true;
        }

        public void SetMarketEvent(MarketEventType marketEvent)
        {
            if (ActiveEvent == marketEvent)
            {
                return;
            }

            ActiveEvent = marketEvent;
            MarketEventChanged?.Invoke(ActiveEvent);
            PricingChanged?.Invoke();
        }

        public void AdvanceToDay(int day, MarketEventType? forcedEvent = null)
        {
            CurrentDay = Math.Max(1, day);
            SeasonType nextSeason = SeasonRules.ForDay(CurrentDay);
            bool changed = false;

            if (nextSeason != CurrentSeason)
            {
                CurrentSeason = nextSeason;
                SeasonChanged?.Invoke(CurrentSeason);
                changed = true;
            }

            MarketEventType nextEvent = forcedEvent ?? PickDeterministicEventForDay(CurrentDay);
            if (nextEvent != ActiveEvent)
            {
                ActiveEvent = nextEvent;
                MarketEventChanged?.Invoke(ActiveEvent);
                changed = true;
            }

            if (changed)
            {
                PricingChanged?.Invoke();
            }
        }

        public static MarketEventType PickDeterministicEventForDay(int day)
        {
            if (day <= 3)
            {
                return MarketEventType.None;
            }

            return (day % 7) switch
            {
                5 => MarketEventType.WeekendGetaway,
                6 => MarketEventType.WeekendGetaway,
                3 => MarketEventType.BusinessConference,
                0 => MarketEventType.CityFestival,
                4 => MarketEventType.HeavyStorm,
                _ => MarketEventType.None
            };
        }

        public void WriteTo(HotelSaveData data)
        {
            if (data == null)
            {
                return;
            }

            data.currentSeason = (int)CurrentSeason;
            data.activeMarketEvent = (int)ActiveEvent;
            data.playerRateMultiplier = (double)PlayerRateMultiplier;
        }

        public void ReadFrom(HotelSaveData data)
        {
            if (data == null)
            {
                return;
            }

            CurrentSeason = Enum.IsDefined(typeof(SeasonType), data.currentSeason)
                ? (SeasonType)data.currentSeason
                : SeasonType.Shoulder;

            ActiveEvent = Enum.IsDefined(typeof(MarketEventType), data.activeMarketEvent)
                ? (MarketEventType)data.activeMarketEvent
                : MarketEventType.None;

            decimal loadedMultiplier = data.playerRateMultiplier > 0.0
                ? (decimal)data.playerRateMultiplier
                : 1.00m;

            PlayerRateMultiplier = loadedMultiplier < MinPlayerMultiplier
                ? MinPlayerMultiplier
                : (loadedMultiplier > MaxPlayerMultiplier ? MaxPlayerMultiplier : Math.Round(loadedMultiplier, 2, MidpointRounding.AwayFromZero));

            PricingChanged?.Invoke();
        }
    }
}

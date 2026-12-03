using System;
using HotelTycoon.Core;
using HotelTycoon.Hotel;
using UnityEngine;

namespace HotelTycoon.AI
{
    public enum GuestState
    {
        Waiting = 0,
        Staying = 1,
        CheckingOut = 2,
        Departed = 3
    }

    public enum GuestMood
    {
        Delighted = 0,
        Satisfied = 1,
        Neutral = 2,
        Unhappy = 3,
        Angry = 4
    }

    /// <summary>
    /// What a guest cares about beyond price. Matching it pleases them (a lot, for a
    /// VIP); ignoring it costs satisfaction. The rules live in HotelManager, so this
    /// stays pure data.
    /// </summary>
    public enum GuestPreference
    {
        None = 0,
        HighFloor = 1,
        QuietRoom = 2,
        SuiteOnly = 3
    }

    public static class GuestPreferenceExtensions
    {
        public static string ToLocKey(this GuestPreference preference)
        {
            switch (preference)
            {
                case GuestPreference.HighFloor:
                    return LocKeys.PreferenceHighFloor;
                case GuestPreference.QuietRoom:
                    return LocKeys.PreferenceQuietRoom;
                case GuestPreference.SuiteOnly:
                    return LocKeys.PreferenceSuiteOnly;
                default:
                    return LocKeys.PreferenceNone;
            }
        }
    }

    /// <summary>
    /// Everything the game knows about one guest, and nothing else. Deliberately
    /// serializable and free of scene references so it can be written to the save
    /// file, cloned for tests and displayed by any UI without touching GuestAI.
    /// </summary>
    [Serializable]
    public sealed class GuestData : ISerializationCallbackReceiver
    {
        [Tooltip("Stable identifier used by the save system and event matching.")]
        public string guestId;

        public string fullName = "Guest";

        [Min(1)] public int partySize = 1;

        [Min(1)] public int nights = 1;

        [Tooltip("Total the guest is willing to spend on the room, in USD.")]
        public float budget = 250f;

        [Range(0f, 100f)] public float satisfaction = 80f;

        public GuestState state = GuestState.Waiting;

        [Tooltip("Room id while staying; empty otherwise.")]
        public string roomId = string.Empty;

        public int arrivalDay = 1;
        public int departureDay = 2;

        [Tooltip("Money this guest has actually paid, in USD.")]
        public double totalPaid;

        [Header("Profile")]
        [Tooltip("VIPs pay more and react far more strongly to a matched preference.")]
        public bool isVip;

        [Tooltip("A quality inspector sent by a random event; judges the room at checkout.")]
        public bool isInspector;

        public GuestPreference preference = GuestPreference.None;

        [Tooltip("Set when the front desk blacklists this guest.")]
        public bool isBlacklisted;

        [Tooltip("Walk-in bookings keep the full rate; OTA bookings pay commission.")]
        public BookingChannel channel = BookingChannel.WalkIn;

        [Tooltip("True when the room given at check-in satisfied the guest's preference.")]
        public bool preferenceMatched;

        [Tooltip("The room was inspected before this guest arrived.")]
        public bool roomWasInspected;

        public decimal TotalPaid => (decimal)totalPaid;

        public float Satisfaction01 => Mathf.Clamp01(satisfaction / 100f);

        public GuestMood Mood
        {
            get
            {
                if (satisfaction >= 85f)
                {
                    return GuestMood.Delighted;
                }

                if (satisfaction >= 65f)
                {
                    return GuestMood.Satisfied;
                }

                if (satisfaction >= 45f)
                {
                    return GuestMood.Neutral;
                }

                return satisfaction >= 25f ? GuestMood.Unhappy : GuestMood.Angry;
            }
        }

        public void AdjustSatisfaction(float delta)
        {
            satisfaction = Mathf.Clamp(satisfaction + delta, 0f, 100f);
        }

        public void EnsureId()
        {
            if (string.IsNullOrEmpty(guestId))
            {
                guestId = Guid.NewGuid().ToString("N");
            }
        }

        public void OnBeforeSerialize()
        {
            EnsureId();
        }

        public void OnAfterDeserialize()
        {
            EnsureId();
            partySize = Mathf.Max(1, partySize);
            nights = Mathf.Max(1, nights);
            satisfaction = Mathf.Clamp(satisfaction, 0f, 100f);

            // Older saves have none of the profile fields; keep them on sane defaults.
            if (preference < GuestPreference.None || preference > GuestPreference.SuiteOnly)
            {
                preference = GuestPreference.None;
            }

            if (channel != BookingChannel.OtaBookNow)
            {
                channel = BookingChannel.WalkIn;
            }
        }
    }
}

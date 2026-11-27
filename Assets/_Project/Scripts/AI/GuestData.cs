using System;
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
        }
    }
}

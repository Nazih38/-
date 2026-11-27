using System;
using UnityEngine;

namespace HotelTycoon.Housekeeping
{
    /// <summary>
    /// One paid repair job. Like CleaningTask it is passive data driven by the
    /// housekeeping ticker. The issue is stored as a localization key so the UI can
    /// display it in the player's language.
    /// </summary>
    [Serializable]
    public sealed class MaintenanceTask
    {
        public string roomId;
        public string roomNumber;

        [Tooltip("Localization key describing the problem.")]
        public string issueKey;

        public float durationSeconds = 45f;
        public float elapsedSeconds;

        [Tooltip("What the hotel paid up front, in USD.")]
        public double cost;

        public decimal Cost => (decimal)cost;

        public float Progress =>
            durationSeconds <= 0f ? 1f : Mathf.Clamp01(elapsedSeconds / durationSeconds);

        public bool IsComplete => durationSeconds <= 0f || elapsedSeconds >= durationSeconds;

        public MaintenanceTask(string roomId, string roomNumber, string issueKey, float durationSeconds, double cost)
        {
            this.roomId = roomId;
            this.roomNumber = roomNumber;
            this.issueKey = issueKey;
            this.durationSeconds = Mathf.Max(0f, durationSeconds);
            this.cost = Math.Max(0d, cost);
            elapsedSeconds = 0f;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime > 0f && !IsComplete)
            {
                elapsedSeconds += deltaTime;
            }
        }
    }
}

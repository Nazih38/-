using System;
using UnityEngine;

namespace HotelTycoon.Housekeeping
{
    /// <summary>
    /// One room-cleaning job. It is plain serializable data (no MonoBehaviour and no
    /// timer of its own); HousekeepingManager advances every task from a single loop,
    /// so adding 100 rooms never adds 100 Update() calls or coroutines.
    /// </summary>
    [Serializable]
    public sealed class CleaningTask
    {
        public string roomId;
        public string roomNumber;
        public float durationSeconds = 25f;
        public float elapsedSeconds;

        public float Progress =>
            durationSeconds <= 0f ? 1f : Mathf.Clamp01(elapsedSeconds / durationSeconds);

        public bool IsComplete => durationSeconds <= 0f || elapsedSeconds >= durationSeconds;

        public CleaningTask(string roomId, string roomNumber, float durationSeconds)
        {
            this.roomId = roomId;
            this.roomNumber = roomNumber;
            this.durationSeconds = Mathf.Max(0f, durationSeconds);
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

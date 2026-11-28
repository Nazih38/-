using System;
using UnityEngine;

namespace HotelTycoon.Hotel
{
    /// <summary>
    /// Designer-authored room definition. This is pure data: it has no behaviour and
    /// no scene references, so it can be edited in the inspector, cloned and saved.
    /// Runtime state (current guest, status) belongs to RoomController.
    /// </summary>
    [Serializable]
    public sealed class RoomData : ISerializationCallbackReceiver
    {
        [Tooltip("Stable identifier used by the save system. Auto-generated when empty.")]
        public string roomId;

        [Tooltip("Display number, e.g. 101 or 204A.")]
        public string roomNumber = "101";

        [Min(0)] public int floor = 1;

        public RoomType roomType = RoomType.Double;

        [Tooltip("Maximum number of guests this room can host.")]
        [Min(1)] public int maxOccupancy = 2;

        [Tooltip("Nightly rate in USD.")]
        [Min(0f)] public float nightlyRate = 120f;

        [Tooltip("Disabled rooms are ignored by the front desk.")]
        public bool isEnabled = true;

        [Tooltip("Part of the locked floor 2 expansion: sellable only after it is unlocked.")]
        public bool isExpansionWing;

        /// <summary>Decimal view used by the economy so no float math touches money.</summary>
        public decimal NightlyRate => (decimal)nightlyRate;

        public void EnsureId()
        {
            if (string.IsNullOrEmpty(roomId))
            {
                roomId = Guid.NewGuid().ToString("N");
            }
        }

        public void OnBeforeSerialize()
        {
            EnsureId();
        }

        public void OnAfterDeserialize()
        {
            EnsureId();
            Sanitize();
        }

        private void Sanitize()
        {
            floor = Mathf.Max(0, floor);
            maxOccupancy = Mathf.Max(1, maxOccupancy);
            nightlyRate = Mathf.Max(0f, nightlyRate);

            if (string.IsNullOrEmpty(roomNumber))
            {
                roomNumber = "000";
            }
        }
    }
}

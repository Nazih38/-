using System;
using System.Collections.Generic;
using HotelTycoon.AI;

namespace HotelTycoon.Core
{
    /// <summary>
    /// Persisted snapshot of a single room. Plain data only: no scene references,
    /// so it can be written with JsonUtility and migrated across versions.
    /// </summary>
    [Serializable]
    public sealed class RoomSaveState
    {
        public string roomId;
        public string roomNumber;
        public int floor;
        public int roomType;
        public int maxOccupancy;
        public float nightlyRate;
        public int status;
        public string guestId;
    }

    /// <summary>
    /// Root save payload. Managers implement <see cref="ISaveable"/> and write their
    /// own slice here, which keeps serialization details out of gameplay code.
    /// Money is stored as integer cents on purpose (see CurrencyFormatter).
    /// </summary>
    [Serializable]
    public sealed class HotelSaveData
    {
        public int version = 1;
        public long savedAtUtcTicks;

        // Clock
        public int day = 1;
        public int hour = 8;
        public int minute = 0;

        // Economy / settings
        public long balanceCents;
        public int language;

        // Revenue booked since the last night audit. Persisted so an audit taken after a
        // reload still reports the whole day instead of only the time since loading.
        public double roomRevenueSinceAudit;
        public int roomNightsSinceAudit;

        // World state
        public List<RoomSaveState> rooms = new List<RoomSaveState>();
        public List<GuestData> guests = new List<GuestData>();
    }
}

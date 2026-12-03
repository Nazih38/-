using System;

namespace HotelTycoon.Events
{
    /// <summary>
    /// Persisted snapshot of the day's event. Plain serializable data so a pending
    /// banner or an inspector still walking the lobby survives save/load.
    ///
    /// Version 4 adds this payload; v1/v2/v3 saves simply deserialize a null event.
    /// </summary>
    [Serializable]
    public sealed class HotelEventData
    {
        public int type;
        public int state;
        public int choice;
        public int day = 1;

        /// <summary>Absolute game hour (day * 24 + hour) at which an ignored complaint expires.</summary>
        public int deadlineTotalHours;

        /// <summary>Floor of the room the complaint came from.</summary>
        public int floor = 1;

        /// <summary>Guest id of the spawned quality inspector, when the event is active.</summary>
        public string inspectorGuestId = string.Empty;

        public EventType Type => (EventType)type;
        public HotelEventState State => (HotelEventState)state;
        public EventChoice Choice => (EventChoice)choice;
    }
}

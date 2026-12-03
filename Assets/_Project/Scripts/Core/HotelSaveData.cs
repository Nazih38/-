using System;
using System.Collections.Generic;
using HotelTycoon.AI;
using HotelTycoon.Events;
using HotelTycoon.Hotel;
using HotelTycoon.Progression;
using HotelTycoon.Staff;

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

        // Phase 2 additions. Missing in older saves, where they default to clean values.
        public bool inspected;
        public string lastGuestId = string.Empty;
        public string lastGuestName = string.Empty;

        // Phase 3 additions. Null in v1/v2 saves, which RoomController normalizes to empty.
        public List<int> upgrades = new List<int>();
    }

    /// <summary>One blacklisted guest. Names are matched as well as ids so the same
    /// person cannot simply re-arrive with a fresh guest record.</summary>
    [Serializable]
    public sealed class BlacklistEntry
    {
        public string guestId = string.Empty;
        public string guestName = string.Empty;
        public int day = 1;
    }

    /// <summary>
    /// Root save payload. Managers implement <see cref="ISaveable"/> and write their
    /// own slice here, which keeps serialization details out of gameplay code.
    /// Money is stored as integer cents on purpose (see CurrencyFormatter).
    /// </summary>
    [Serializable]
    public sealed class HotelSaveData
    {
        public int version = 4;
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

        // Audit P&L lines for the current day (Phase 2). Defaults keep v1 saves valid.
        public double extrasRevenueSinceAudit;
        public double commissionSinceAudit;
        public double maintenanceSinceAudit;

        // Phase 3 audit P&L lines. Defaults keep v1/v2 saves valid.
        public double payrollSinceAudit;
        public double utilitiesSinceAudit;

        // World state
        public List<RoomSaveState> rooms = new List<RoomSaveState>();
        public List<GuestData> guests = new List<GuestData>();

        // Phase 2 world state
        public List<FolioData> folios = new List<FolioData>();
        public List<LostItemData> lostItems = new List<LostItemData>();
        public List<GuestReview> reviews = new List<GuestReview>();
        public List<BlacklistEntry> blacklist = new List<BlacklistEntry>();
        public double starRating = 3.0;
        public double starRatingBonus;

        // Phase 3 world state
        public bool floorTwoUnlocked;
        public List<StaffData> staff = new List<StaffData>();

        // Phase 4 world state. Defaults keep v1/v2/v3 saves valid: rack rate, no event,
        // sound on and no milestone claimed yet.
        public double priceMultiplier = 1.0;
        public bool audioMuted;
        public HotelEventData activeEvent;
        public int lastEventDay;
        public List<MilestoneData> milestones = new List<MilestoneData>();
    }
}

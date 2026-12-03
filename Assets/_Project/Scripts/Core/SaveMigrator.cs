using System;
using System.Collections.Generic;
using HotelTycoon.AI;
using HotelTycoon.Events;
using HotelTycoon.Hotel;
using HotelTycoon.Progression;
using HotelTycoon.Staff;

namespace HotelTycoon.Core
{
    public static class SaveMigrator
    {
        public const int CurrentVersion = 4;

        public static bool IsFutureVersion(HotelSaveData data)
        {
            return data != null && data.version > CurrentVersion;
        }

        public static bool MigrateIfNeeded(HotelSaveData data)
        {
            if (data == null)
            {
                return false;
            }

            bool migrated = false;

            if (data.version < 1)
            {
                data.version = 1;
                migrated = true;
            }

            data.rooms ??= new List<RoomSaveState>();
            data.guests ??= new List<GuestData>();

            if (data.version < 2)
            {
                data.folios ??= new List<FolioData>();
                data.lostItems ??= new List<LostItemData>();
                data.reviews ??= new List<GuestReview>();
                data.blacklist ??= new List<BlacklistEntry>();

                if (data.starRating <= 0.0 || data.starRating > 5.0)
                {
                    data.starRating = 3.0;
                }

                for (int i = 0; i < data.rooms.Count; i++)
                {
                    RoomSaveState room = data.rooms[i];
                    if (room == null) continue;
                    room.lastGuestId ??= string.Empty;
                    room.lastGuestName ??= string.Empty;
                }

                data.version = 2;
                migrated = true;
            }

            if (data.version < 3)
            {
                data.staff ??= new List<StaffData>();

                for (int i = 0; i < data.rooms.Count; i++)
                {
                    RoomSaveState room = data.rooms[i];
                    if (room != null && room.upgrades == null)
                    {
                        room.upgrades = new List<int>();
                    }
                }

                data.version = 3;
                migrated = true;
            }

            if (data.version < 4)
            {
                // Phase 4: pricing stance, mute, the day's event and the milestone ladder.
                // A missing price multiplier deserializes as 0, so it is normalized to rack.
                if (data.priceMultiplier <= 0.0 || data.priceMultiplier > 5.0)
                {
                    data.priceMultiplier = 1.0;
                }

                data.milestones ??= new List<MilestoneData>();
                data.version = 4;
                migrated = true;
            }

            data.folios ??= new List<FolioData>();
            data.lostItems ??= new List<LostItemData>();
            data.reviews ??= new List<GuestReview>();
            data.blacklist ??= new List<BlacklistEntry>();
            data.staff ??= new List<StaffData>();
            data.milestones ??= new List<MilestoneData>();

            if (data.priceMultiplier <= 0.0 || data.priceMultiplier > 5.0)
            {
                data.priceMultiplier = 1.0;
            }

            for (int i = 0; i < data.rooms.Count; i++)
            {
                RoomSaveState room = data.rooms[i];
                if (room == null) continue;
                room.lastGuestId ??= string.Empty;
                room.lastGuestName ??= string.Empty;
                room.upgrades ??= new List<int>();
            }

            return migrated;
        }
    }
}

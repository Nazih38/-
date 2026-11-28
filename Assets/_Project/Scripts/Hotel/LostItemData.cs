using System;
using System.Collections.Generic;
using HotelTycoon.Core;

namespace HotelTycoon.Hotel
{
    /// <summary>Items a guest can leave behind when a room is cleaned.</summary>
    public enum LostItemType
    {
        Watch = 0,
        Phone = 1,
        Passport = 2,
        Sunglasses = 3
    }

    public static class LostItemCatalog
    {
        private static readonly LostItemType[] AllTypes =
        {
            LostItemType.Watch,
            LostItemType.Phone,
            LostItemType.Passport,
            LostItemType.Sunglasses
        };

        public static IReadOnlyList<LostItemType> All => AllTypes;

        public static string ToLocKey(this LostItemType type)
        {
            switch (type)
            {
                case LostItemType.Watch:
                    return LocKeys.LostItemWatch;
                case LostItemType.Phone:
                    return LocKeys.LostItemPhone;
                case LostItemType.Passport:
                    return LocKeys.LostItemPassport;
                default:
                    return LocKeys.LostItemSunglasses;
            }
        }
    }

    /// <summary>
    /// Something found in a room after cleaning. It is plain serializable data so the
    /// front desk can list it, the player can return it, and it survives a save.
    /// </summary>
    [Serializable]
    public sealed class LostItemData
    {
        public string itemId = string.Empty;
        public int type;
        public string roomNumber = string.Empty;
        public string guestId = string.Empty;
        public string guestName = string.Empty;
        public int foundDay = 1;
        public bool returned;

        public LostItemType ItemType => (LostItemType)type;

        public LostItemData()
        {
        }

        public LostItemData(LostItemType type, string roomNumber, string guestId, string guestName, int foundDay)
        {
            EnsureId();
            this.type = (int)type;
            this.roomNumber = roomNumber ?? string.Empty;
            this.guestId = guestId ?? string.Empty;
            this.guestName = guestName ?? string.Empty;
            this.foundDay = foundDay;
        }

        public void EnsureId()
        {
            if (string.IsNullOrEmpty(itemId))
            {
                itemId = Guid.NewGuid().ToString("N");
            }
        }

        public string ToLocKey()
        {
            return ItemType.ToLocKey();
        }
    }
}

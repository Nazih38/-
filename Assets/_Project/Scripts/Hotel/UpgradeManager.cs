using System;
using HotelTycoon.Core;
using UnityEngine;

namespace HotelTycoon.Hotel
{
    public enum RoomUpgradePurchaseResult
    {
        Purchased = 0,
        NoRoom = 1,
        AlreadyOwned = 2,
        CannotAfford = 3,
        Unavailable = 4
    }

    public enum FloorTwoUnlockResult
    {
        Unlocked = 0,
        AlreadyUnlocked = 1,
        NotEnoughStars = 2,
        CannotAfford = 3
    }

    /// <summary>
    /// Capital projects: per-room upgrades and the floor 2 expansion. It is the only
    /// place that spends money on permanent improvements, and it asks HotelManager for
    /// every gameplay decision (ownership, star requirement, room activation) so the
    /// hotel stays the single source of truth.
    ///
    /// GameManager wires HotelManager + EconomyManager in through Initialize().
    /// </summary>
    public sealed class UpgradeManager : MonoBehaviour, ISaveable
    {
        [Header("Floor 2 expansion")]
        [SerializeField, Min(0f)] private double _floorTwoCost = 2000d;

        private HotelManager _hotel;
        private EconomyManager _economy;

        public decimal FloorTwoCost => (decimal)_floorTwoCost;

        public RoomUpgradePurchaseResult LastPurchaseResult { get; private set; }
        public FloorTwoUnlockResult LastUnlockResult { get; private set; }

        public event Action<RoomController, RoomUpgradeType> RoomUpgraded;
        public event Action<RoomUpgradePurchaseResult> RoomUpgradeFailed;
        public event Action<FloorTwoUnlockResult> FloorTwoUnlockAttempted;

        public void Initialize(HotelManager hotel, EconomyManager economy)
        {
            _hotel = hotel;
            _economy = economy;
        }

        /// <summary>
        /// Buys one upgrade for one room: duplicate-safe, affordability-checked, and it
        /// takes the cash before the room changes so a failed payment can never leave a
        /// free upgrade behind.
        /// </summary>
        public RoomUpgradePurchaseResult TryPurchase(RoomController room, RoomUpgradeType type)
        {
            RoomUpgradePurchaseResult result = Evaluate(room, type);
            LastPurchaseResult = result;

            if (result != RoomUpgradePurchaseResult.Purchased)
            {
                RoomUpgradeFailed?.Invoke(result);
                return result;
            }

            decimal price = RoomUpgradeCatalog.PriceOf(type);
            string description = "Room upgrade · " + room.RoomNumber + " · " + type;

            if (_economy != null && price > 0m &&
                !_economy.TrySpend(price, TransactionCategory.Purchase, description))
            {
                LastPurchaseResult = RoomUpgradePurchaseResult.CannotAfford;
                RoomUpgradeFailed?.Invoke(LastPurchaseResult);
                return LastPurchaseResult;
            }

            if (_hotel == null || !_hotel.ApplyRoomUpgrade(room, type))
            {
                LastPurchaseResult = RoomUpgradePurchaseResult.Unavailable;
                RoomUpgradeFailed?.Invoke(LastPurchaseResult);
                return LastPurchaseResult;
            }

            RoomUpgraded?.Invoke(room, type);
            return RoomUpgradePurchaseResult.Purchased;
        }

        /// <summary>True when the purchase would succeed right now (used to grey out buttons).</summary>
        public bool CanPurchase(RoomController room, RoomUpgradeType type)
        {
            return Evaluate(room, type) == RoomUpgradePurchaseResult.Purchased;
        }

        private RoomUpgradePurchaseResult Evaluate(RoomController room, RoomUpgradeType type)
        {
            if (room == null)
            {
                return RoomUpgradePurchaseResult.NoRoom;
            }

            if (RoomUpgradeCatalog.DefinitionOf(type) == null)
            {
                return RoomUpgradePurchaseResult.Unavailable;
            }

            if (!room.Data.isEnabled)
            {
                return RoomUpgradePurchaseResult.Unavailable;
            }

            if (room.HasUpgrade(type))
            {
                return RoomUpgradePurchaseResult.AlreadyOwned;
            }

            decimal price = RoomUpgradeCatalog.PriceOf(type);
            if (_economy != null && !_economy.CanAfford(price))
            {
                return RoomUpgradePurchaseResult.CannotAfford;
            }

            return RoomUpgradePurchaseResult.Purchased;
        }

        /// <summary>
        /// Buys the floor 2 expansion. Requirements (star rating, not already unlocked)
        /// are owned by HotelManager; the cash is taken here first, then the hotel
        /// opens the four extra rooms.
        /// </summary>
        public FloorTwoUnlockResult TryUnlockFloorTwo()
        {
            if (_hotel == null)
            {
                LastUnlockResult = FloorTwoUnlockResult.AlreadyUnlocked;
                return LastUnlockResult;
            }

            if (_hotel.IsFloorTwoUnlocked)
            {
                LastUnlockResult = FloorTwoUnlockResult.AlreadyUnlocked;
                FloorTwoUnlockAttempted?.Invoke(LastUnlockResult);
                return LastUnlockResult;
            }

            if (!_hotel.MeetsFloorTwoStarRequirement)
            {
                LastUnlockResult = FloorTwoUnlockResult.NotEnoughStars;
                FloorTwoUnlockAttempted?.Invoke(LastUnlockResult);
                return LastUnlockResult;
            }

            decimal cost = FloorTwoCost;
            if (_economy != null && cost > 0m &&
                !_economy.TrySpend(cost, TransactionCategory.Purchase, "Floor 2 expansion"))
            {
                LastUnlockResult = FloorTwoUnlockResult.CannotAfford;
                FloorTwoUnlockAttempted?.Invoke(LastUnlockResult);
                return LastUnlockResult;
            }

            if (!_hotel.UnlockFloorTwo())
            {
                LastUnlockResult = FloorTwoUnlockResult.AlreadyUnlocked;
                FloorTwoUnlockAttempted?.Invoke(LastUnlockResult);
                return LastUnlockResult;
            }

            LastUnlockResult = FloorTwoUnlockResult.Unlocked;
            FloorTwoUnlockAttempted?.Invoke(LastUnlockResult);
            return LastUnlockResult;
        }

        // ----- Persistence ---------------------------------------------------
        // Upgrades live on each room and the floor 2 flag lives on the hotel, so this
        // manager owns no save slice of its own; it implements ISaveable only to make
        // that explicit and to keep GameManager's save order uniform.

        public void WriteTo(HotelSaveData data)
        {
        }

        public void ReadFrom(HotelSaveData data)
        {
            LastPurchaseResult = RoomUpgradePurchaseResult.Purchased;
            LastUnlockResult = _hotel != null && _hotel.IsFloorTwoUnlocked
                ? FloorTwoUnlockResult.AlreadyUnlocked
                : FloorTwoUnlockResult.Unlocked;
        }
    }
}

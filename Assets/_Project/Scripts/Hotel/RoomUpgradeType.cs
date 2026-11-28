using System.Collections.Generic;

namespace HotelTycoon.Hotel
{
    /// <summary>
    /// One purchasable improvement for a single room. The values live in
    /// <see cref="RoomUpgradeCatalog"/> so gameplay, UI and tests share one table.
    /// </summary>
    public enum RoomUpgradeType
    {
        None = 0,
        SmartTv = 1,
        PremiumBed = 2,
        LuxuryAc = 3,
        DecorPackage = 4
    }

    /// <summary>Immutable definition of one upgrade: price, rate lift and satisfaction lift.</summary>
    public sealed class RoomUpgradeDefinition
    {
        public readonly RoomUpgradeType Type;
        public readonly decimal Price;
        public readonly decimal RateBonus;
        public readonly float SatisfactionBonus;
        public readonly string LocKey;

        public RoomUpgradeDefinition(
            RoomUpgradeType type,
            decimal price,
            decimal rateBonus,
            float satisfactionBonus,
            string locKey)
        {
            Type = type;
            Price = price;
            RateBonus = rateBonus;
            SatisfactionBonus = satisfactionBonus;
            LocKey = locKey;
        }
    }

    /// <summary>
    /// The upgrade shop. Prices are decimal dollars (never floats) and every entry
    /// carries a localization key instead of an English label.
    ///
    /// Upgrades are permanent per room: the nightly rate bonus is added at check-in
    /// (so ADR and RevPAR report real money) and the satisfaction bonus is granted to
    /// every guest who stays there.
    /// </summary>
    public static class RoomUpgradeCatalog
    {
        public static readonly IReadOnlyList<RoomUpgradeDefinition> All = new[]
        {
            new RoomUpgradeDefinition(RoomUpgradeType.SmartTv, 250m, 15m, 2f, Core.LocKeys.UpgradeSmartTv),
            new RoomUpgradeDefinition(RoomUpgradeType.PremiumBed, 400m, 30m, 5f, Core.LocKeys.UpgradePremiumBed),
            new RoomUpgradeDefinition(RoomUpgradeType.LuxuryAc, 350m, 22m, 3f, Core.LocKeys.UpgradeLuxuryAc),
            new RoomUpgradeDefinition(RoomUpgradeType.DecorPackage, 300m, 18m, 4f, Core.LocKeys.UpgradeDecorPackage)
        };

        public static int Count => All.Count;

        public static RoomUpgradeDefinition DefinitionOf(RoomUpgradeType type)
        {
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i].Type == type)
                {
                    return All[i];
                }
            }

            return null;
        }

        public static decimal PriceOf(RoomUpgradeType type)
        {
            RoomUpgradeDefinition definition = DefinitionOf(type);
            return definition == null ? 0m : definition.Price;
        }

        public static decimal RateBonusOf(RoomUpgradeType type)
        {
            RoomUpgradeDefinition definition = DefinitionOf(type);
            return definition == null ? 0m : definition.RateBonus;
        }

        public static float SatisfactionBonusOf(RoomUpgradeType type)
        {
            RoomUpgradeDefinition definition = DefinitionOf(type);
            return definition == null ? 0f : definition.SatisfactionBonus;
        }

        public static string LocKeyOf(RoomUpgradeType type)
        {
            RoomUpgradeDefinition definition = DefinitionOf(type);
            return definition == null ? Core.LocKeys.ManageUpgradeNone : definition.LocKey;
        }

        public static RoomUpgradeType At(int index)
        {
            if (index < 0 || index >= All.Count)
            {
                return RoomUpgradeType.None;
            }

            return All[index].Type;
        }
    }
}

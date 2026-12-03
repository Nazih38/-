using System;
using System.Collections.Generic;
using HotelTycoon.Core;

namespace HotelTycoon.Progression
{
    /// <summary>Six onboarding goals, in the order a new player meets them.</summary>
    public enum MilestoneId
    {
        None = 0,
        FirstCheckIn = 1,
        FirstInspection = 2,
        FirstUpgrade = 3,
        FirstStaffHire = 4,
        FourStarRating = 5,
        FloorTwoExpansion = 6
    }

    /// <summary>Immutable definition: one-time cash reward and localized labels.</summary>
    public sealed class MilestoneDefinition
    {
        public readonly MilestoneId Id;
        public readonly decimal Reward;
        public readonly string TitleKey;
        public readonly string DescriptionKey;

        public MilestoneDefinition(MilestoneId id, decimal reward, string titleKey, string descriptionKey)
        {
            Id = id;
            Reward = reward;
            TitleKey = titleKey;
            DescriptionKey = descriptionKey;
        }
    }

    /// <summary>
    /// The milestone ladder. Rewards are one-time and persisted, so reloading a save can
    /// never pay the same bonus twice.
    /// </summary>
    public static class MilestoneCatalog
    {
        public static readonly IReadOnlyList<MilestoneDefinition> All = new[]
        {
            new MilestoneDefinition(MilestoneId.FirstCheckIn, 50m,
                LocKeys.MilestoneFirstCheckInTitle, LocKeys.MilestoneFirstCheckInDesc),
            new MilestoneDefinition(MilestoneId.FirstInspection, 50m,
                LocKeys.MilestoneFirstInspectionTitle, LocKeys.MilestoneFirstInspectionDesc),
            new MilestoneDefinition(MilestoneId.FirstUpgrade, 100m,
                LocKeys.MilestoneFirstUpgradeTitle, LocKeys.MilestoneFirstUpgradeDesc),
            new MilestoneDefinition(MilestoneId.FirstStaffHire, 100m,
                LocKeys.MilestoneFirstHireTitle, LocKeys.MilestoneFirstHireDesc),
            new MilestoneDefinition(MilestoneId.FourStarRating, 200m,
                LocKeys.MilestoneFourStarsTitle, LocKeys.MilestoneFourStarsDesc),
            new MilestoneDefinition(MilestoneId.FloorTwoExpansion, 300m,
                LocKeys.MilestoneFloorTwoTitle, LocKeys.MilestoneFloorTwoDesc)
        };

        public static int Count => All.Count;

        public static MilestoneDefinition DefinitionOf(MilestoneId id)
        {
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i].Id == id)
                {
                    return All[i];
                }
            }

            return null;
        }

        public static decimal RewardOf(MilestoneId id)
        {
            MilestoneDefinition definition = DefinitionOf(id);
            return definition == null ? 0m : definition.Reward;
        }

        public static MilestoneId At(int index)
        {
            return index < 0 || index >= All.Count ? MilestoneId.None : All[index].Id;
        }
    }

    /// <summary>
    /// One completed milestone. Persisted in HotelSaveData (version 4); older saves
    /// deserialize an empty list, which simply means nothing has been claimed yet.
    /// </summary>
    [Serializable]
    public sealed class MilestoneData
    {
        public int id;
        public bool completed;
        public int completedDay = 1;

        public MilestoneId Id => (MilestoneId)id;

        public MilestoneDefinition Definition => MilestoneCatalog.DefinitionOf(Id);
    }
}

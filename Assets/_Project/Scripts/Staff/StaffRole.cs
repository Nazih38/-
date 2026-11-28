using System;
using HotelTycoon.Core;

namespace HotelTycoon.Staff
{
    /// <summary>Hireable staff positions. One person per role, three roles maximum.</summary>
    public enum StaffRole
    {
        None = 0,
        Housekeeper = 1,
        Receptionist = 2,
        MaintenanceTech = 3
    }

    /// <summary>Immutable definition of a role: wage and localization keys.</summary>
    public sealed class StaffDefinition
    {
        public readonly StaffRole Role;
        public readonly decimal DailyWage;
        public readonly string LocKey;

        public StaffDefinition(StaffRole role, decimal dailyWage, string locKey)
        {
            Role = role;
            DailyWage = dailyWage;
            LocKey = locKey;
        }
    }

    /// <summary>
    /// One hired employee. Serialized, so payroll survives save/load; the daily wage
    /// is stored with the record so a balance patch never changes an existing contract.
    /// </summary>
    [Serializable]
    public sealed class StaffData
    {
        public int role;
        public int hiredDay = 1;
        public double dailyWage;

        public StaffRole Role => (StaffRole)role;

        public StaffData()
        {
        }

        public StaffData(StaffRole role, decimal dailyWage, int hiredDay)
        {
            this.role = (int)role;
            this.dailyWage = (double)dailyWage;
            this.hiredDay = hiredDay;
        }

        public decimal DailyWage => dailyWage > 0d ? (decimal)dailyWage : StaffCatalog.WageOf(Role);

        public string LocKey => StaffCatalog.LocKeyOf(Role);

        public void Sanitize()
        {
            if (Role < StaffRole.Housekeeper || Role > StaffRole.MaintenanceTech)
            {
                role = (int)StaffRole.None;
            }

            if (dailyWage <= 0d)
            {
                dailyWage = (double)StaffCatalog.WageOf(Role);
            }

            if (hiredDay < 1)
            {
                hiredDay = 1;
            }
        }
    }

    /// <summary>
    /// The three staff roles and what they cost per day. The gameplay effects live in
    /// the managers they touch (housekeeping durations, front desk patience, repair
    /// discounts), so this table stays pure data.
    /// </summary>
    public static class StaffCatalog
    {
        public const int MaxStaff = 3;

        public static readonly StaffDefinition[] All =
        {
            new StaffDefinition(StaffRole.Housekeeper, 60m, LocKeys.StaffHousekeeper),
            new StaffDefinition(StaffRole.Receptionist, 75m, LocKeys.StaffReceptionist),
            new StaffDefinition(StaffRole.MaintenanceTech, 70m, LocKeys.StaffMaintenanceTech)
        };

        public static StaffDefinition DefinitionOf(StaffRole role)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Role == role)
                {
                    return All[i];
                }
            }

            return null;
        }

        public static decimal WageOf(StaffRole role)
        {
            StaffDefinition definition = DefinitionOf(role);
            return definition == null ? 0m : definition.DailyWage;
        }

        public static string LocKeyOf(StaffRole role)
        {
            StaffDefinition definition = DefinitionOf(role);
            return definition == null ? LocKeys.StaffNone : definition.LocKey;
        }

        public static StaffRole At(int index)
        {
            return index < 0 || index >= All.Length ? StaffRole.None : All[index].Role;
        }
    }
}

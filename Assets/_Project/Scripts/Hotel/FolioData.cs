using System;
using System.Collections.Generic;
using HotelTycoon.Core;

namespace HotelTycoon.Hotel
{
    /// <summary>Charge types a guest can post to their folio during the stay.</summary>
    public enum ExtraChargeType
    {
        Minibar = 0,
        Laundry = 1,
        Breakfast = 2
    }

    public static class ExtraChargeCatalog
    {
        private static readonly ExtraChargeType[] AllTypes =
        {
            ExtraChargeType.Minibar,
            ExtraChargeType.Laundry,
            ExtraChargeType.Breakfast
        };

        public static IReadOnlyList<ExtraChargeType> All => AllTypes;

        /// <summary>Menu price of one extra, in dollars. Money never uses floats.</summary>
        public static decimal PriceOf(ExtraChargeType type)
        {
            switch (type)
            {
                case ExtraChargeType.Minibar:
                    return 25m;
                case ExtraChargeType.Laundry:
                    return 18m;
                case ExtraChargeType.Breakfast:
                    return 15m;
                default:
                    return 0m;
            }
        }

        public static string ToLocKey(this ExtraChargeType type)
        {
            switch (type)
            {
                case ExtraChargeType.Minibar:
                    return LocKeys.ExtraMinibar;
                case ExtraChargeType.Laundry:
                    return LocKeys.ExtraLaundry;
                default:
                    return LocKeys.ExtraBreakfast;
            }
        }
    }

    /// <summary>One posted extra, kept on the folio so the audit and the UI can itemize it.</summary>
    [Serializable]
    public sealed class FolioCharge
    {
        public int type;
        public double amount;
        public int day;

        public ExtraChargeType Type => (ExtraChargeType)type;
        public decimal Amount => (decimal)amount;

        public FolioCharge()
        {
        }

        public FolioCharge(ExtraChargeType type, decimal amount, int day)
        {
            this.type = (int)type;
            this.amount = (double)amount;
            this.day = day;
        }
    }

    /// <summary>
    /// Lightweight running bill for one stay. The room charge is prepaid at check-in,
    /// so the folio only carries incidentals; they are settled automatically at 11:00
    /// check-out and counted as extras revenue, never mixed with room revenue.
    /// </summary>
    [Serializable]
    public sealed class FolioData
    {
        public string folioId = string.Empty;
        public string guestId = string.Empty;
        public string roomNumber = string.Empty;
        public List<FolioCharge> charges = new List<FolioCharge>();

        /// <summary>True once the extras were posted to the hotel ledger.</summary>
        public bool settled;

        public decimal ExtrasTotal
        {
            get
            {
                decimal total = 0m;

                if (charges == null)
                {
                    return total;
                }

                for (int i = 0; i < charges.Count; i++)
                {
                    FolioCharge charge = charges[i];
                    if (charge != null)
                    {
                        total += charge.Amount;
                    }
                }

                return total;
            }
        }

        public int ChargeCount => charges == null ? 0 : charges.Count;

        public void EnsureId()
        {
            if (string.IsNullOrEmpty(folioId))
            {
                folioId = Guid.NewGuid().ToString("N");
            }

            if (charges == null)
            {
                charges = new List<FolioCharge>();
            }
        }

        public void Post(ExtraChargeType type, decimal amount, int day)
        {
            EnsureId();

            if (amount <= 0m)
            {
                return;
            }

            charges.Add(new FolioCharge(type, amount, day));
        }

        /// <summary>
        /// Returns the amount owed exactly once. A second call returns 0, so a
        /// double check-out can never bill the same minibar twice.
        /// </summary>
        public decimal Settle()
        {
            if (settled)
            {
                return 0m;
            }

            settled = true;
            return ExtrasTotal;
        }
    }
}

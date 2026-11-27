using System;
using System.Globalization;

namespace HotelTycoon.Core
{
    /// <summary>
    /// Single source of truth for how money is displayed and persisted.
    /// Keeping formatting in one place guarantees every screen shows "$1,250.00"
    /// with thousands separators and exactly two decimals, independent of the
    /// player's operating-system culture.
    /// </summary>
    public static class CurrencyFormatter
    {
        private const string NumberPattern = "#,##0.00";

        /// <summary>Formats a decimal amount as "$1,250.00".</summary>
        public static string Format(decimal amount)
        {
            return "$" + amount.ToString(NumberPattern, CultureInfo.InvariantCulture);
        }

        public static string Format(double amount) => Format((decimal)amount);

        public static string Format(float amount) => Format((decimal)amount);

        /// <summary>Formats a transaction delta, e.g. "+$1,250.00" or "-$45.50".</summary>
        public static string FormatSigned(decimal amount)
        {
            string sign = amount >= 0m ? "+" : "-";
            return sign + Format(Math.Abs(amount));
        }

        /// <summary>Formats a 0..1 ratio as a percentage with one decimal, e.g. "62.5%".</summary>
        public static string FormatPercent(float ratio01)
        {
            decimal percent = (decimal)ratio01 * 100m;
            return percent.ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>Converts money to integer cents so saves never store binary float drift.</summary>
        public static long ToCents(decimal amount)
        {
            return (long)decimal.Round(amount * 100m, MidpointRounding.AwayFromZero);
        }

        public static decimal FromCents(long cents) => cents / 100m;
    }
}

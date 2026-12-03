using System;
using UnityEngine;

namespace HotelTycoon.Core
{
    public enum TransactionCategory
    {
        RoomRevenue,
        Housekeeping,
        Maintenance,
        Purchase,
        Payroll,
        Other,

        /// <summary>Folio incidentals settled at check-out. Never mixed with room revenue.</summary>
        ExtraRevenue,

        /// <summary>OTA booking commission taken out of the room revenue.</summary>
        Commission,

        /// <summary>Daily base utility fee plus per-occupied-room usage (Phase 3).</summary>
        Utilities,

        /// <summary>
        /// One-time grants and event costs (milestones, excellence grant, emergency
        /// generator). Kept apart so the audit P&L never counts them as operating costs.
        /// </summary>
        Bonus
    }

    /// <summary>Immutable record of one cash movement, used by UI and future analytics.</summary>
    public readonly struct TransactionRecord
    {
        public readonly decimal Amount;
        public readonly TransactionCategory Category;
        public readonly string Description;

        public bool IsIncome => Amount >= 0m;

        public TransactionRecord(decimal amount, TransactionCategory category, string description)
        {
            Amount = amount;
            Category = category;
            Description = description;
        }
    }

    /// <summary>
    /// Owns the hotel bank balance. All money moves through TrySpend/AddRevenue so
    /// there is exactly one place where balance changes, validation and events live.
    /// Money is a decimal at runtime (no float rounding surprises) and is saved as
    /// integer cents by the save layer.
    /// </summary>
    public sealed class EconomyManager : MonoBehaviour, ISaveable
    {
        [Header("Starting economy")]
        [Tooltip("Opening balance in dollars. Runtime math uses decimal for accuracy.")]
        [SerializeField] private double _startingBalance = 2500d;

        [Tooltip("When false, a purchase that would overdraw the account is rejected.")]
        [SerializeField] private bool _allowNegativeBalance;

        private decimal _balance;

        public decimal Balance => _balance;

        /// <summary>newBalance, delta.</summary>
        public event Action<decimal, decimal> BalanceChanged;
        public event Action<TransactionRecord> TransactionRecorded;

        public void Initialize()
        {
            _balance = (decimal)_startingBalance;
            BalanceChanged?.Invoke(_balance, 0m);
        }

        public bool CanAfford(decimal amount)
        {
            return amount <= 0m || _allowNegativeBalance || _balance >= amount;
        }

        /// <summary>Attempts a purchase. Returns false when the hotel cannot pay.</summary>
        public bool TrySpend(decimal amount, TransactionCategory category, string description)
        {
            if (amount <= 0m || !CanAfford(amount))
            {
                return false;
            }

            ApplyTransaction(-amount, category, description);
            return true;
        }

        /// <summary>
        /// Charges what the hotel can actually pay, up to <paramref name="amount"/>, and
        /// returns the amount taken. Used for mandatory operating costs (payroll,
        /// utilities) where refusing to pay would silently inflate the balance.
        /// </summary>
        public decimal ChargeUpTo(decimal amount, TransactionCategory category, string description)
        {
            if (amount <= 0m)
            {
                return 0m;
            }

            decimal charged = amount;
            if (!_allowNegativeBalance && _balance < amount)
            {
                charged = _balance > 0m ? _balance : 0m;
            }

            if (charged <= 0m)
            {
                return 0m;
            }

            ApplyTransaction(-charged, category, description);
            return charged;
        }

        public void AddRevenue(decimal amount, TransactionCategory category, string description)
        {
            if (amount <= 0m)
            {
                return;
            }

            ApplyTransaction(amount, category, description);
        }

        private void ApplyTransaction(decimal delta, TransactionCategory category, string description)
        {
            _balance += delta;

            TransactionRecord record = new TransactionRecord(delta, category, description);
            TransactionRecorded?.Invoke(record);
            BalanceChanged?.Invoke(_balance, delta);
        }

        /// <summary>Direct balance override, used by save/load only.</summary>
        public void SetBalance(decimal amount)
        {
            decimal delta = amount - _balance;
            _balance = amount;
            BalanceChanged?.Invoke(_balance, delta);
        }

        public void WriteTo(HotelSaveData data)
        {
            data.balanceCents = CurrencyFormatter.ToCents(_balance);
        }

        public void ReadFrom(HotelSaveData data)
        {
            SetBalance(CurrencyFormatter.FromCents(data.balanceCents));
        }
    }
}

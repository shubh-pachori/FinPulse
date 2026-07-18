using System;

namespace FinPulse.Core.Entities
{
    public class Transaction
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid PortfolioId { get; set; }
        public string Ticker { get; set; } = string.Empty;
        public string TransactionType { get; set; } = string.Empty; // "Buy" or "Sell"
        public decimal Quantity { get; set; }
        public decimal PricePerUnit { get; set; }
        public DateTimeOffset TransactionDate { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        // Navigation
        public Portfolio? Portfolio { get; set; }
    }
}

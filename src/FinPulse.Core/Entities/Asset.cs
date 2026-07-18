using System;

namespace FinPulse.Core.Entities
{
    public class Asset
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid PortfolioId { get; set; }
        public string Ticker { get; set; } = string.Empty;
        public string AssetType { get; set; } = string.Empty; // "Stock" or "Crypto"
        public decimal Quantity { get; set; }
        public decimal AverageBuyPrice { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        // Navigation
        public Portfolio? Portfolio { get; set; }
    }
}

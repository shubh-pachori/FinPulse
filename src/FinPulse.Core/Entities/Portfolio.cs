using System;
using System.Collections.Generic;

namespace FinPulse.Core.Entities
{
    public class Portfolio
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        // Navigation
        public User? User { get; set; }
        public ICollection<Asset> Assets { get; set; } = new List<Asset>();
        public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
        public ICollection<DailyPortfolioBalance> DailyBalances { get; set; } = new List<DailyPortfolioBalance>();
    }
}

using System;

namespace FinPulse.Core.Entities
{
    public class DailyPortfolioBalance
    {
        public Guid PortfolioId { get; set; }
        public DateTime BalanceDate { get; set; } // DATE in SQL, so DateTime or DateOnly
        public decimal BalanceAmount { get; set; }

        // Navigation
        public Portfolio? Portfolio { get; set; }
    }
}

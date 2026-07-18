using System;

namespace FinPulse.Core.Entities
{
    public class HistoricalPrice
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Ticker { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public DateTimeOffset Timestamp { get; set; }
    }
}

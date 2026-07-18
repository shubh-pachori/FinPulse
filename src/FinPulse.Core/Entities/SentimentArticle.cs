using System;

namespace FinPulse.Core.Entities
{
    public class SentimentArticle
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid FeedId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string ArticleUrl { get; set; } = string.Empty;
        public DateTimeOffset PublishedDate { get; set; }
        public decimal SentimentScore { get; set; } // -1.0 to 1.0
        public string SentimentLabel { get; set; } = "Neutral"; // "Positive", "Negative", "Neutral"
        public string? Summary { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        // Navigation
        public RssFeed? Feed { get; set; }
    }
}

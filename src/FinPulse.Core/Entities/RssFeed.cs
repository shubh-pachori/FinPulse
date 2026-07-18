using System;
using System.Collections.Generic;

namespace FinPulse.Core.Entities
{
    public class RssFeed
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string FeedUrl { get; set; } = string.Empty;
        public string SourceName { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        // Navigation
        public ICollection<SentimentArticle> Articles { get; set; } = new List<SentimentArticle>();
    }
}

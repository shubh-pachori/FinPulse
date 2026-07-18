using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.Xml.Linq;
using FinPulse.Core.Entities;
using FinPulse.Core.Interfaces;

namespace FinPulse.Infrastructure.Parser
{
    public class RssFeedParser : IRssParser
    {
        private readonly HttpClient _httpClient;
        private readonly ISentimentAnalyzer _sentimentAnalyzer;

        public RssFeedParser(HttpClient httpClient, ISentimentAnalyzer sentimentAnalyzer)
        {
            _httpClient = httpClient;
            _sentimentAnalyzer = sentimentAnalyzer;
        }

        public async Task<IEnumerable<SentimentArticle>> ParseFeedAsync(Guid feedId, string feedUrl)
        {
            var articles = new List<SentimentArticle>();

            try
            {
                // Retrieve feed XML
                var responseString = await _httpClient.GetStringAsync(feedUrl);
                var doc = XDocument.Parse(responseString);

                // RSS feeds have <item> tags under <channel>
                var items = doc.Descendants("item");

                foreach (var item in items)
                {
                    var title = item.Element("title")?.Value ?? string.Empty;
                    var link = item.Element("link")?.Value ?? string.Empty;
                    var description = item.Element("description")?.Value ?? string.Empty;
                    var pubDateStr = item.Element("pubDate")?.Value ?? string.Empty;

                    if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(link))
                    {
                        continue;
                    }

                    // Parse publish date
                    var publishedDate = DateTimeOffset.UtcNow;
                    if (DateTimeOffset.TryParse(pubDateStr, out var parsedDate))
                    {
                        publishedDate = parsedDate;
                    }

                    // Analyze sentiment of the title + description combined
                    var analysisText = $"{title} {description}";
                    var sentimentResult = _sentimentAnalyzer.Analyze(analysisText);

                    articles.Add(new SentimentArticle
                    {
                        Id = Guid.NewGuid(),
                        FeedId = feedId,
                        Title = title,
                        ArticleUrl = link,
                        PublishedDate = publishedDate,
                        SentimentScore = sentimentResult.Score,
                        SentimentLabel = sentimentResult.Label,
                        Summary = description.Length > 200 ? description.Substring(0, 197) + "..." : description,
                        CreatedAt = DateTimeOffset.UtcNow
                    });
                }
            }
            catch (Exception ex)
            {
                // Log error (we can print to console or integrate standard logger)
                Console.WriteLine($"Error parsing RSS feed {feedUrl}: {ex.Message}");
            }

            return articles;
        }
    }
}

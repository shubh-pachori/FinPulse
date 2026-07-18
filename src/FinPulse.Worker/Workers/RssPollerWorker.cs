using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using FinPulse.Core.Interfaces;
using FinPulse.Infrastructure.Data;

namespace FinPulse.Worker.Workers
{
    public class RssPollerWorker : BackgroundService
    {
        private readonly ILogger<RssPollerWorker> _logger;
        private readonly IServiceProvider _serviceProvider;
        private readonly IRssParser _rssParser;

        public RssPollerWorker(
            ILogger<RssPollerWorker> logger,
            IServiceProvider serviceProvider,
            IRssParser rssParser)
        {
            _logger = logger;
            _serviceProvider = serviceProvider;
            _rssParser = rssParser;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("RSS Poller & Sentiment Worker started.");

            // Give database time to initialize
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogInformation("Starting RSS feed polling execution loop...");

                try
                {
                    using var scope = _serviceProvider.CreateScope();
                    var dbContext = scope.ServiceProvider.GetRequiredService<FinPulseDbContext>();

                    var feeds = await dbContext.RssFeeds.ToListAsync(stoppingToken);

                    foreach (var feed in feeds)
                    {
                        _logger.LogInformation($"Parsing feed: {feed.SourceName} ({feed.FeedUrl})");

                        var articles = await _rssParser.ParseFeedAsync(feed.Id, feed.FeedUrl);

                        int addedCount = 0;
                        foreach (var article in articles)
                        {
                            // Check if article url already exists
                            var exists = await dbContext.SentimentArticles
                                .AnyAsync(a => a.ArticleUrl == article.ArticleUrl, stoppingToken);

                            if (!exists)
                            {
                                dbContext.SentimentArticles.Add(article);
                                addedCount++;
                            }
                        }

                        if (addedCount > 0)
                        {
                            await dbContext.SaveChangesAsync(stoppingToken);
                            _logger.LogInformation($"Added {addedCount} new articles with sentiment from feed {feed.SourceName}.");
                        }
                        else
                        {
                            _logger.LogInformation($"No new articles found for feed {feed.SourceName}.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred in RSS Poller Worker loop.");
                }

                // Poll every 60 seconds
                await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);
            }
        }
    }
}

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using FinPulse.Core.Entities;
using FinPulse.Core.Interfaces;
using FinPulse.Core.Events;
using MassTransit;
using FinPulse.Infrastructure.Data;

namespace FinPulse.Worker.Workers
{
    public class PriceIngestionWorker : BackgroundService
    {
        private readonly ILogger<PriceIngestionWorker> _logger;
        private readonly IServiceProvider _serviceProvider;
        private readonly IAssetPriceClient _priceClient;
        private readonly ICacheService _cacheService;
        private readonly IBus _publishEndpoint;

        public PriceIngestionWorker(
            ILogger<PriceIngestionWorker> logger,
            IServiceProvider serviceProvider,
            IAssetPriceClient priceClient,
            ICacheService cacheService,
            IBus publishEndpoint)
        {
            _logger = logger;
            _serviceProvider = serviceProvider;
            _priceClient = priceClient;
            _cacheService = cacheService;
            _publishEndpoint = publishEndpoint;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Price Ingestion Worker started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogInformation("Starting ticker price ingestion execution loop...");

                try
                {
                    using var scope = _serviceProvider.CreateScope();
                    var dbContext = scope.ServiceProvider.GetRequiredService<FinPulseDbContext>();

                    // 1. Find all unique active tickers from assets
                    var activeTickers = await dbContext.Assets
                        .Select(a => new { a.Ticker, a.AssetType })
                        .Distinct()
                        .ToListAsync(stoppingToken);

                    if (activeTickers.Any())
                    {
                        foreach (var item in activeTickers)
                        {
                            var ticker = item.Ticker;
                            var isCrypto = item.AssetType.Equals("Crypto", StringComparison.OrdinalIgnoreCase);

                            _logger.LogInformation($"Fetching latest price for ticker {ticker} ({item.AssetType})...");

                            decimal? price = isCrypto 
                                ? await _priceClient.GetCryptoPriceAsync(ticker)
                                : await _priceClient.GetStockPriceAsync(ticker);

                            if (price.HasValue)
                            {
                                _logger.LogInformation($"Ingested price for {ticker}: {price.Value}");

                                // Save to time-series DB table
                                var priceTick = new HistoricalPrice
                                {
                                    Id = Guid.NewGuid(),
                                    Ticker = ticker,
                                    Price = price.Value,
                                    Timestamp = DateTimeOffset.UtcNow
                                };
                                dbContext.HistoricalPrices.Add(priceTick);

                                // Cache "hot" stock ticker data in Redis (1 hour expiration)
                                string cacheKey = $"ticker:price:{ticker.ToUpperInvariant()}";
                                await _cacheService.SetAsync(cacheKey, price.Value, TimeSpan.FromHours(1));

                                // Find all portfolios containing this ticker
                                var portfoliosToRecalculate = await dbContext.Assets
                                    .Where(a => a.Ticker == ticker)
                                    .Select(a => a.PortfolioId)
                                    .Distinct()
                                    .ToListAsync(stoppingToken);

                                foreach (var portfolioId in portfoliosToRecalculate)
                                {
                                    // Publish async event to SQS queue to recalculate portfolio balance
                                    await _publishEndpoint.Publish(new CalculatePortfolioBalanceEvent
                                    {
                                        PortfolioId = portfolioId
                                    }, stoppingToken);
                                    
                                    _logger.LogInformation($"Published portfolio update event for portfolio {portfolioId} due to price update of {ticker}.");
                                }
                            }
                            else
                            {
                                _logger.LogWarning($"Failed to retrieve price for {ticker}.");
                            }
                        }

                        await dbContext.SaveChangesAsync(stoppingToken);
                    }
                    else
                    {
                        _logger.LogInformation("No active assets in the database to fetch prices for.");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred in Price Ingestion Worker loop.");
                }

                // Poll every 30 seconds for demonstration, can be relaxed in production
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }
    }
}

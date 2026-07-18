using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using FinPulse.Core.Entities;
using FinPulse.Core.Events;
using FinPulse.Infrastructure.Data;
using MassTransit;

namespace FinPulse.Worker.Consumers
{
    public class PortfolioBalanceConsumer : IConsumer<CalculatePortfolioBalanceEvent>
    {
        private readonly ILogger<PortfolioBalanceConsumer> _logger;
        private readonly FinPulseDbContext _dbContext;

        public PortfolioBalanceConsumer(ILogger<PortfolioBalanceConsumer> logger, FinPulseDbContext dbContext)
        {
            _logger = logger;
            _dbContext = dbContext;
        }

        public async Task Consume(ConsumeContext<CalculatePortfolioBalanceEvent> context)
        {
            var portfolioId = context.Message.PortfolioId;
            _logger.LogInformation($"Consuming CalculatePortfolioBalanceEvent for Portfolio: {portfolioId}");

            try
            {
                var portfolio = await _dbContext.Portfolios
                    .Include(p => p.Assets)
                    .Include(p => p.Transactions)
                    .FirstOrDefaultAsync(p => p.Id == portfolioId);

                if (portfolio == null)
                {
                    _logger.LogWarning($"Portfolio {portfolioId} not found.");
                    return;
                }

                var today = DateTime.UtcNow.Date;
                var startDate = today.AddDays(-30);

                // Recalculate daily balances for the last 30 days
                for (int i = 0; i <= 30; i++)
                {
                    var targetDate = startDate.AddDays(i);
                    var targetDateTimeOffset = new DateTimeOffset(targetDate, TimeSpan.Zero);

                    decimal dailyBalance = 0;

                    foreach (var asset in portfolio.Assets)
                    {
                        // 1. Calculate the quantity of this asset on the target date
                        // Sum transactions before or on targetDate
                        var txs = portfolio.Transactions
                            .Where(t => t.Ticker == asset.Ticker && t.TransactionDate.Date <= targetDate)
                            .ToList();

                        decimal quantityOnDate = 0;
                        foreach (var tx in txs)
                        {
                            if (tx.TransactionType.Equals("Buy", StringComparison.OrdinalIgnoreCase))
                            {
                                quantityOnDate += tx.Quantity;
                            }
                            else if (tx.TransactionType.Equals("Sell", StringComparison.OrdinalIgnoreCase))
                            {
                                quantityOnDate -= tx.Quantity;
                            }
                        }

                        if (quantityOnDate <= 0)
                        {
                            continue;
                        }

                        // 2. Get the closest historical price for this ticker on or before the target date
                        var priceRecord = await _dbContext.HistoricalPrices
                            .Where(p => p.Ticker == asset.Ticker && p.Timestamp <= targetDateTimeOffset)
                            .OrderByDescending(p => p.Timestamp)
                            .FirstOrDefaultAsync();

                        decimal price = 0;
                        if (priceRecord != null)
                        {
                            price = priceRecord.Price;
                        }
                        else
                        {
                            // Fallback to the asset buy price if no historical data is available yet
                            price = asset.AverageBuyPrice;
                        }

                        dailyBalance += quantityOnDate * price;
                    }

                    // 3. Save or update the daily balance in database
                    var existingBalance = await _dbContext.DailyPortfolioBalances
                        .FirstOrDefaultAsync(b => b.PortfolioId == portfolioId && b.BalanceDate == targetDate);

                    if (existingBalance != null)
                    {
                        existingBalance.BalanceAmount = dailyBalance;
                    }
                    else
                    {
                        var newBalance = new DailyPortfolioBalance
                        {
                            PortfolioId = portfolioId,
                            BalanceDate = targetDate,
                            BalanceAmount = dailyBalance
                        };
                        _dbContext.DailyPortfolioBalances.Add(newBalance);
                    }
                }

                await _dbContext.SaveChangesAsync();
                _logger.LogInformation($"Successfully calculated 30-day historical daily balances for portfolio {portfolioId}.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to calculate daily balances for portfolio {portfolioId}.");
                throw;
            }
        }
    }
}

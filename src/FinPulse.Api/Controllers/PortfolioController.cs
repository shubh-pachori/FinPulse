using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FinPulse.Core.Entities;
using FinPulse.Core.Interfaces;
using FinPulse.Infrastructure.Data;

namespace FinPulse.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class PortfolioController : ControllerBase
    {
        private readonly FinPulseDbContext _context;
        private readonly ICacheService _cacheService;

        public PortfolioController(FinPulseDbContext context, ICacheService cacheService)
        {
            _context = context;
            _cacheService = cacheService;
        }

        private Guid GetUserId()
        {
            var claimValue = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (Guid.TryParse(claimValue, out var userId))
            {
                return userId;
            }
            throw new UnauthorizedAccessException("User ID claim not found or invalid.");
        }

        [HttpGet]
        public async Task<IActionResult> List()
        {
            try
            {
                var userId = GetUserId();
                var portfolios = await _context.Portfolios
                    .Where(p => p.UserId == userId)
                    .Select(p => new { p.Id, p.Name, p.CreatedAt })
                    .ToListAsync();

                return Ok(portfolios);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return BadRequest("Portfolio name is required.");
            }

            try
            {
                var userId = GetUserId();
                var portfolio = new Portfolio
                {
                    UserId = userId,
                    Name = name
                };

                _context.Portfolios.Add(portfolio);
                await _context.SaveChangesAsync();

                return Ok(portfolio);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpGet("{id}/summary")]
        public async Task<IActionResult> Summary(Guid id)
        {
            try
            {
                var userId = GetUserId();
                var portfolio = await _context.Portfolios
                    .Include(p => p.Assets)
                    .FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId);

                if (portfolio == null)
                {
                    return NotFound("Portfolio not found.");
                }

                // 1. Calculate Current Value of Portfolio Assets
                decimal totalCurrentValue = 0;
                decimal totalCostBasis = 0;
                var allocations = new List<object>();

                foreach (var asset in portfolio.Assets)
                {
                    // Check Redis cache first for price
                    var cacheKey = $"ticker:price:{asset.Ticker.ToUpperInvariant()}";
                    decimal? price = await _cacheService.GetAsync<decimal>(cacheKey);

                    if (price == null || price == 0)
                    {
                        // Fallback to database
                        var dbPrice = await _context.HistoricalPrices
                            .Where(hp => hp.Ticker == asset.Ticker)
                            .OrderByDescending(hp => hp.Timestamp)
                            .Select(hp => hp.Price)
                            .FirstOrDefaultAsync();
                        
                        price = dbPrice != 0 ? dbPrice : asset.AverageBuyPrice;
                    }

                    var currentValue = asset.Quantity * price.Value;
                    var costBasis = asset.Quantity * asset.AverageBuyPrice;

                    totalCurrentValue += currentValue;
                    totalCostBasis += costBasis;

                    allocations.Add(new
                    {
                        Ticker = asset.Ticker,
                        Type = asset.AssetType,
                        Quantity = asset.Quantity,
                        AverageBuyPrice = asset.AverageBuyPrice,
                        CurrentPrice = price.Value,
                        CostBasis = costBasis,
                        CurrentValue = currentValue,
                        ProfitLoss = currentValue - costBasis,
                        ProfitLossPercentage = costBasis > 0 ? ((currentValue - costBasis) / costBasis) * 100 : 0
                    });
                }

                decimal roi = totalCostBasis > 0 ? ((totalCurrentValue - totalCostBasis) / totalCostBasis) * 100 : 0;

                // 2. Fetch Historical Portfolio Balances
                var dailyBalances = await _context.DailyPortfolioBalances
                    .Where(db => db.PortfolioId == id)
                    .OrderBy(db => db.BalanceDate)
                    .ToListAsync();

                // 3. Compute Volatility using PostgreSQL Window functions & CTEs
                double volatility = 0;
                decimal rolling30DayReturn = 0;
                
                if (dailyBalances.Count > 1)
                {
                    try
                    {
                        // CTE for Volatility
                        var volatilityQuery = @"
                            WITH daily_returns AS (
                                SELECT 
                                    portfolio_id,
                                    balance_date,
                                    balance_amount,
                                    LAG(balance_amount) OVER (PARTITION BY portfolio_id ORDER BY balance_date) AS prev_balance,
                                    (balance_amount - LAG(balance_amount) OVER (PARTITION BY portfolio_id ORDER BY balance_date)) / 
                                        NULLIF(LAG(balance_amount) OVER (PARTITION BY portfolio_id ORDER BY balance_date), 0) AS daily_return
                                FROM daily_portfolio_balances
                                WHERE portfolio_id = {0}
                            )
                            SELECT COALESCE(stddev(daily_return), 0) FROM daily_returns GROUP BY portfolio_id;";
                        
                        var connection = _context.Database.GetDbConnection();
                        await using var cmd = connection.CreateCommand();
                        cmd.CommandText = string.Format(volatilityQuery, $"'{id}'");
                        if (connection.State != System.Data.ConnectionState.Open) await connection.OpenAsync();
                        var volResult = await cmd.ExecuteScalarAsync();
                        if (volResult != null && volResult != DBNull.Value)
                        {
                            volatility = Convert.ToDouble(volResult);
                        }

                        // CTE for Rolling 30 Day Returns
                        var rollingQuery = @"
                            WITH daily_ranks AS (
                                SELECT 
                                    portfolio_id,
                                    balance_date,
                                    balance_amount,
                                    LAG(balance_amount, 30) OVER (PARTITION BY portfolio_id ORDER BY balance_date) AS balance_30_days_ago
                                FROM daily_portfolio_balances
                                WHERE portfolio_id = {0}
                            )
                            SELECT 
                                COALESCE(
                                    CASE 
                                        WHEN balance_30_days_ago IS NULL OR balance_30_days_ago = 0 THEN 0
                                        ELSE ((balance_amount - balance_30_days_ago) / balance_30_days_ago) * 100
                                    END, 0
                                ) AS rolling_return
                            FROM daily_ranks
                            ORDER BY balance_date DESC LIMIT 1;";
                        
                        cmd.CommandText = string.Format(rollingQuery, $"'{id}'");
                        var rollResult = await cmd.ExecuteScalarAsync();
                        if (rollResult != null && rollResult != DBNull.Value)
                        {
                            rolling30DayReturn = Convert.ToDecimal(rollResult);
                        }
                    }
                    catch (Exception dbEx)
                    {
                        Console.WriteLine($"SQL Analytics Error: {dbEx.Message}");
                    }
                }

                // 4. Calculate CAGR based on daily balance history
                double cagr = 0;
                if (dailyBalances.Count > 1)
                {
                    var firstRecord = dailyBalances.First();
                    var lastRecord = dailyBalances.Last();
                    var daysDiff = (lastRecord.BalanceDate - firstRecord.BalanceDate).TotalDays;
                    
                    if (daysDiff > 0 && firstRecord.BalanceAmount > 0 && lastRecord.BalanceAmount > 0)
                    {
                        double years = daysDiff / 365.25;
                        double ratio = (double)(lastRecord.BalanceAmount / firstRecord.BalanceAmount);
                        cagr = (Math.Pow(ratio, 1.0 / years) - 1.0) * 100.0;
                    }
                }

                return Ok(new
                {
                    PortfolioId = id,
                    PortfolioName = portfolio.Name,
                    TotalCurrentValue = totalCurrentValue,
                    TotalCostBasis = totalCostBasis,
                    TotalProfitLoss = totalCurrentValue - totalCostBasis,
                    ROI = roi,
                    CAGR = cagr,
                    Volatility = volatility,
                    Rolling30DayReturnPercent = rolling30DayReturn,
                    Allocations = allocations,
                    History = dailyBalances.Select(db => new { Date = db.BalanceDate.ToString("yyyy-MM-dd"), Amount = db.BalanceAmount })
                });
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}

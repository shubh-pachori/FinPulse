using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FinPulse.Core.Entities;
using FinPulse.Core.Events;
using FinPulse.Infrastructure.Data;
using MassTransit;

namespace FinPulse.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class AssetController : ControllerBase
    {
        private readonly FinPulseDbContext _context;
        private readonly IPublishEndpoint _publishEndpoint;

        public AssetController(FinPulseDbContext context, IPublishEndpoint publishEndpoint)
        {
            _context = context;
            _publishEndpoint = publishEndpoint;
        }

        public class TransactionDto
        {
            public Guid PortfolioId { get; set; }
            public string Ticker { get; set; } = string.Empty;
            public string AssetType { get; set; } = string.Empty; // "Stock" or "Crypto"
            public string TransactionType { get; set; } = string.Empty; // "Buy" or "Sell"
            public decimal Quantity { get; set; }
            public decimal PricePerUnit { get; set; }
            public DateTimeOffset TransactionDate { get; set; } = DateTimeOffset.UtcNow;
        }

        [HttpPost("transaction")]
        public async Task<IActionResult> AddTransaction([FromBody] TransactionDto dto)
        {
            if (dto.Quantity <= 0 || dto.PricePerUnit <= 0)
            {
                return BadRequest("Quantity and Price must be greater than zero.");
            }

            dto.Ticker = dto.Ticker.ToUpperInvariant().Trim();
            dto.TransactionType = dto.TransactionType.Trim();
            dto.AssetType = dto.AssetType.Trim();

            if (!dto.TransactionType.Equals("Buy", StringComparison.OrdinalIgnoreCase) &&
                !dto.TransactionType.Equals("Sell", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest("Transaction type must be 'Buy' or 'Sell'.");
            }

            try
            {
                // Verify portfolio exists and belongs to user
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!Guid.TryParse(userIdClaim, out var userId))
                {
                    return Unauthorized();
                }

                var portfolio = await _context.Portfolios
                    .FirstOrDefaultAsync(p => p.Id == dto.PortfolioId && p.UserId == userId);

                if (portfolio == null)
                {
                    return NotFound("Portfolio not found.");
                }

                // 1. Record Transaction
                var transaction = new Transaction
                {
                    PortfolioId = dto.PortfolioId,
                    Ticker = dto.Ticker,
                    TransactionType = dto.TransactionType,
                    Quantity = dto.Quantity,
                    PricePerUnit = dto.PricePerUnit,
                    TransactionDate = dto.TransactionDate
                };
                _context.Transactions.Add(transaction);

                // 2. Update Asset holding
                var asset = await _context.Assets
                    .FirstOrDefaultAsync(a => a.PortfolioId == dto.PortfolioId && a.Ticker == dto.Ticker);

                if (dto.TransactionType.Equals("Buy", StringComparison.OrdinalIgnoreCase))
                {
                    if (asset == null)
                    {
                        asset = new Asset
                        {
                            PortfolioId = dto.PortfolioId,
                            Ticker = dto.Ticker,
                            AssetType = dto.AssetType,
                            Quantity = dto.Quantity,
                            AverageBuyPrice = dto.PricePerUnit
                        };
                        _context.Assets.Add(asset);
                    }
                    else
                    {
                        // Recalculate average buy price
                        var newTotalCost = (asset.Quantity * asset.AverageBuyPrice) + (dto.Quantity * dto.PricePerUnit);
                        var newQuantity = asset.Quantity + dto.Quantity;
                        
                        asset.AverageBuyPrice = newQuantity > 0 ? newTotalCost / newQuantity : 0;
                        asset.Quantity = newQuantity;
                    }
                }
                else // Sell
                {
                    if (asset == null || asset.Quantity < dto.Quantity)
                    {
                        return BadRequest($"Insufficient quantity to sell. You currently hold {(asset?.Quantity ?? 0)} units of {dto.Ticker}.");
                    }

                    asset.Quantity -= dto.Quantity;
                    if (asset.Quantity == 0)
                    {
                        _context.Assets.Remove(asset);
                    }
                }

                await _context.SaveChangesAsync();

                // 3. Publish asynchronous portfolio balance calculation event to SQS
                await _publishEndpoint.Publish(new CalculatePortfolioBalanceEvent
                {
                    PortfolioId = dto.PortfolioId
                });

                return Ok(new { Message = "Transaction recorded successfully.", TransactionId = transaction.Id });
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}

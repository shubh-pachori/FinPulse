using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FinPulse.Infrastructure.Data;

namespace FinPulse.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SentimentController : ControllerBase
    {
        private readonly FinPulseDbContext _context;

        public SentimentController(FinPulseDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetArticles()
        {
            try
            {
                var articles = await _context.SentimentArticles
                    .Include(a => a.Feed)
                    .OrderByDescending(a => a.PublishedDate)
                    .Take(50)
                    .Select(a => new
                    {
                        a.Id,
                        a.Title,
                        a.ArticleUrl,
                        a.PublishedDate,
                        a.SentimentScore,
                        a.SentimentLabel,
                        a.Summary,
                        Source = a.Feed != null ? a.Feed.SourceName : "External"
                    })
                    .ToListAsync();

                return Ok(articles);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpGet("indicator")]
        public async Task<IActionResult> GetSentimentIndicator()
        {
            try
            {
                var lastArticles = await _context.SentimentArticles
                    .OrderByDescending(a => a.PublishedDate)
                    .Take(50)
                    .Select(a => a.SentimentScore)
                    .ToListAsync();

                if (!lastArticles.Any())
                {
                    return Ok(new { AverageScore = 0.0, Label = "Neutral", ArticleCount = 0 });
                }

                var averageScore = lastArticles.Average();
                
                string label = "Neutral";
                if (averageScore > 0.15m) label = "Positive";
                else if (averageScore < -0.15m) label = "Negative";

                return Ok(new
                {
                    AverageScore = Math.Round(averageScore, 3),
                    Label = label,
                    ArticleCount = lastArticles.Count
                });
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}

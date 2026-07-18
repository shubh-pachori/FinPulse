using System;
using System.Collections.Generic;
using System.Linq;
using FinPulse.Core.Interfaces;

namespace FinPulse.Infrastructure.Sentiment
{
    public class SentimentAnalyzer : ISentimentAnalyzer
    {
        private static readonly HashSet<string> PositiveWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "bullish", "profit", "gain", "soar", "surge", "growth", "upbeat", "growth", "rally",
            "rebound", "positive", "high", "upgrade", "success", "buy", "bull", "beat", "strong"
        };

        private static readonly HashSet<string> NegativeWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "bearish", "loss", "drop", "plunge", "decline", "fall", "weak", "plummets", "slump",
            "down", "negative", "low", "downgrade", "failure", "sell", "bear", "miss", "crash"
        };

        public SentimentAnalysisResult Analyze(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return new SentimentAnalysisResult { Score = 0, Label = "Neutral" };
            }

            // Simple tokenization by splitting on whitespace and punctuation
            var words = text.Split(new[] { ' ', '.', ',', ';', ':', '!', '?', '-', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
            int posCount = 0;
            int negCount = 0;

            foreach (var word in words)
            {
                if (PositiveWords.Contains(word)) posCount++;
                else if (NegativeWords.Contains(word)) negCount++;
            }

            int totalKeywords = posCount + negCount;
            decimal score = 0;

            if (totalKeywords > 0)
            {
                // Score from -1.0 to 1.0
                score = (decimal)(posCount - negCount) / totalKeywords;
            }

            string label = "Neutral";
            if (score > 0.15m) label = "Positive";
            else if (score < -0.15m) label = "Negative";

            return new SentimentAnalysisResult
            {
                Score = score,
                Label = label
            };
        }
    }
}

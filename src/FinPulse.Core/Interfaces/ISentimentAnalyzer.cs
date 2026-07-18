namespace FinPulse.Core.Interfaces
{
    public class SentimentAnalysisResult
    {
        public decimal Score { get; set; } // -1.0 to 1.0
        public string Label { get; set; } = "Neutral"; // "Positive", "Negative", "Neutral"
    }

    public interface ISentimentAnalyzer
    {
        SentimentAnalysisResult Analyze(string text);
    }
}

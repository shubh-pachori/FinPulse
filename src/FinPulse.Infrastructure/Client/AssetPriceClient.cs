using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using FinPulse.Core.Interfaces;

namespace FinPulse.Infrastructure.Client
{
    public class AssetPriceClient : IAssetPriceClient
    {
        private readonly HttpClient _httpClient;
        private readonly Random _random = new();
        private string _alphaVantageKey = "demo";
        private string _coinGeckoKey = "";

        public AssetPriceClient(HttpClient httpClient)
        {
            _httpClient = httpClient;
            // Retrieve API keys from env variables (populated via Secrets Manager or local env)
            var avKey = Environment.GetEnvironmentVariable("AlphaVantageApiKey");
            if (!string.IsNullOrWhiteSpace(avKey)) _alphaVantageKey = avKey;

            var cgKey = Environment.GetEnvironmentVariable("CoinGeckoApiKey");
            if (!string.IsNullOrWhiteSpace(cgKey)) _coinGeckoKey = cgKey;
        }

        public async Task<decimal?> GetStockPriceAsync(string ticker)
        {
            ticker = ticker.ToUpperInvariant();

            // Default to mock if key is default or "demo" to prevent hitting limit
            if (string.IsNullOrWhiteSpace(_alphaVantageKey) || _alphaVantageKey.Equals("demo", StringComparison.OrdinalIgnoreCase))
            {
                return GetMockPrice(ticker);
            }

            try
            {
                var url = $"https://www.alphavantage.co/query?function=GLOBAL_QUOTE&symbol={ticker}&apikey={_alphaVantageKey}";
                var responseString = await _httpClient.GetStringAsync(url);
                using var document = JsonDocument.Parse(responseString);
                
                if (document.RootElement.TryGetProperty("Global Quote", out var quoteElement) &&
                    quoteElement.TryGetProperty("05. price", out var priceProperty))
                {
                    if (decimal.TryParse(priceProperty.GetString(), out var price))
                    {
                        return price;
                    }
                }
                
                // Fallback to mock if API returns error/limit message
                return GetMockPrice(ticker);
            }
            catch
            {
                return GetMockPrice(ticker);
            }
        }

        public async Task<decimal?> GetCryptoPriceAsync(string ticker)
        {
            ticker = ticker.ToLowerInvariant();
            var coinId = MapTickerToCoinGeckoId(ticker);

            try
            {
                var url = $"https://api.coingecko.com/api/v3/simple/price?ids={coinId}&vs_currencies=usd";
                
                // Add user-agent header as CoinGecko requires it
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Add("User-Agent", "FinPulseApp/1.0");

                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();
                
                var responseString = await response.Content.ReadAsStringAsync();
                using var document = JsonDocument.Parse(responseString);
                
                if (document.RootElement.TryGetProperty(coinId, out var coinElement) &&
                    coinElement.TryGetProperty("usd", out var usdProperty))
                {
                    return usdProperty.GetDecimal();
                }
                
                return GetMockPrice(ticker);
            }
            catch
            {
                return GetMockPrice(ticker);
            }
        }

        private string MapTickerToCoinGeckoId(string ticker)
        {
            return ticker switch
            {
                "btc" => "bitcoin",
                "eth" => "ethereum",
                "sol" => "solana",
                "ada" => "cardano",
                "doge" => "dogecoin",
                _ => "bitcoin"
            };
        }

        private decimal GetMockPrice(string ticker)
        {
            ticker = ticker.ToUpperInvariant();
            decimal basePrice = ticker switch
            {
                "AAPL" => 180.00m,
                "MSFT" => 420.00m,
                "GOOG" => 170.00m,
                "AMZN" => 185.00m,
                "NVDA" => 900.00m,
                "TSLA" => 175.00m,
                "BTC" => 65000.00m,
                "ETH" => 3500.00m,
                "SOL" => 150.00m,
                "ADA" => 0.45m,
                "DOGE" => 0.15m,
                _ => 100.00m
            };

            // Fluctuates slightly (-1.5% to +1.5%)
            double percentChange = (_random.NextDouble() * 3.0) - 1.5;
            return Math.Round(basePrice * (decimal)(1.0 + (percentChange / 100.0)), 4);
        }
    }
}

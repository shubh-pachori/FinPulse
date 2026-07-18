using System.Threading.Tasks;

namespace FinPulse.Core.Interfaces
{
    public interface IAssetPriceClient
    {
        Task<decimal?> GetStockPriceAsync(string ticker);
        Task<decimal?> GetCryptoPriceAsync(string ticker);
    }
}

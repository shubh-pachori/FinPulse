using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FinPulse.Core.Entities;

namespace FinPulse.Core.Interfaces
{
    public interface IRssParser
    {
        Task<IEnumerable<SentimentArticle>> ParseFeedAsync(Guid feedId, string feedUrl);
    }
}

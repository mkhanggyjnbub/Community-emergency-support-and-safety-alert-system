using SOS.DAL.Repositories.Models;
namespace SOS.DAL.Repositories.Interfaces;
public interface IStatisticsRepository
{
    Task<StatisticsData> GetAsync(string kind, DateTime startUtc, DateTime endUtc, DateTime previousStartUtc,
        int page, int pageSize, bool includeDetails, CancellationToken cancellationToken);
}

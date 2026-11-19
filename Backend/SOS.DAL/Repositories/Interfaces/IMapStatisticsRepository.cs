using SOS.DAL.Repositories.Models;
namespace SOS.DAL.Repositories.Interfaces;

public interface IMapStatisticsRepository
{
    Task<StatisticsData> GetAsync(string kind, DateTime start, DateTime end, DateTime previousStart,
        DateTime weekStart, DateTime now, int page, int pageSize, bool details, CancellationToken ct);
}

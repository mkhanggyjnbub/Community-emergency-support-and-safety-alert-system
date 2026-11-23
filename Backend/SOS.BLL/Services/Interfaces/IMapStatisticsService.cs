using SOS.BLL.DTOs.Statistics;
namespace SOS.BLL.Services.Interfaces;

public interface IMapStatisticsService
{
    Task<StatisticsOverview> GetOverviewAsync(StatisticsRequest request, CancellationToken ct);
    Task<StatisticsDetail> GetDetailAsync(string kind, StatisticsRequest request, CancellationToken ct);
}

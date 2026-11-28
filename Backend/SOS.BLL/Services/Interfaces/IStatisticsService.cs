using SOS.BLL.DTOs.Statistics;
namespace SOS.BLL.Services.Interfaces;
public interface IStatisticsService
{
    Task<StatisticsOverview> GetOverviewAsync(StatisticsRequest request, CancellationToken cancellationToken);
    Task<StatisticsOverview> GetDispatcherOverviewAsync(StatisticsRequest request, CancellationToken cancellationToken);
    Task<StatisticsDetail> GetDetailAsync(string kind, StatisticsRequest request, CancellationToken cancellationToken);
}

using SOS.BLL.DTOs.Realtime;

namespace SOS.BLL.Services.Interfaces;

public interface ICredibilitySupportRealtimePublisher
{
    Task PublishCredibilityChangedAsync(
        AccountMetricChangedDto change,
        CancellationToken cancellationToken = default);

    Task PublishSupportPointsChangedAsync(
        AccountMetricChangedDto change,
        CancellationToken cancellationToken = default);

    Task PublishSupporterLifecycleChangedAsync(
        AccountMetricChangedDto change,
        CancellationToken cancellationToken = default);

    Task PublishSupporterPerformanceChangedAsync(
        AccountMetricChangedDto change,
        CancellationToken cancellationToken = default);

    Task PublishRestoreRequestChangedAsync(
        RestoreRequestChangedDto change,
        CancellationToken cancellationToken = default);

    Task PublishViolationCatalogChangedAsync(
        CatalogChangedDto change,
        CancellationToken cancellationToken = default);

    Task PublishPenaltyCatalogChangedAsync(
        CatalogChangedDto change,
        CancellationToken cancellationToken = default);
}

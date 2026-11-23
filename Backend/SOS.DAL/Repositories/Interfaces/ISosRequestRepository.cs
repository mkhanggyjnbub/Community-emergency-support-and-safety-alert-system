using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface ISosRequestRepository : IGenericRepository<SosRequest>
{
    Task<IReadOnlyList<SosRequest>> GetActiveAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SosRequest>> GetMonitoringAsync(
        CancellationToken cancellationToken = default) =>
        GetActiveAsync(cancellationToken);

    Task<SosRequest?> GetByRequestIdAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken = default);

    Task<SosRequest?> GetTrackingAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdditionalRescueRequest>> GetAdditionalRescueRequestsAsync(
        int limit,
        CancellationToken cancellationToken = default);

    Task<SosRequest?> GetForUpdateAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken = default);

    Task<(SosRequest Entity, bool Created)> AddIdempotentAsync(
        SosRequest entity,
        CancellationToken cancellationToken = default);

}

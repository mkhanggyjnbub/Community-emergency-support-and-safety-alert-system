using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface ISosRequestRepository : IGenericRepository<SosRequest>
{
    Task<IReadOnlyList<SosRequest>> GetActiveAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SosRequest>> GetActiveMapCandidatesAsync(
        Guid actorId,
        bool includeOwnRequests,
        bool includeAssignedSupporterRequests,
        IReadOnlyCollection<Guid> safetyCircleRequesterIds,
        CancellationToken cancellationToken = default) =>
        GetActiveAsync(cancellationToken);

    Task<SosRequest?> GetActiveMapRequestAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken = default) =>
        GetTrackingAsync(sosRequestId, cancellationToken);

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

    Task<bool> TryUpdateLocationAsync(
        Guid sosRequestId,
        Guid requesterUserId,
        NetTopologySuite.Geometries.Point location,
        decimal? accuracyM,
        DateTime capturedAt,
        CancellationToken cancellationToken = default);

    Task<(SosRequest Entity, bool Created)> AddIdempotentAsync(
        SosRequest entity,
        CancellationToken cancellationToken = default);

}

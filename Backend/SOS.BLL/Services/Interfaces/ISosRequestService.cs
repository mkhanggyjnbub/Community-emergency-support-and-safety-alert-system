using SOS.BLL.DTOs.SosRequests;

namespace SOS.BLL.Services.Interfaces;

public interface ISosRequestService
{
    Task<IReadOnlyList<ActiveSosMapResponse>> GetActiveForMapAsync(
        Guid actorId,
        string loginType,
        string role,
        CancellationToken cancellationToken = default);

    Task<SosMapDetailResponse> GetMapDetailAsync(
        Guid sosRequestId,
        Guid actorId,
        string loginType,
        string role,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<ActiveSosMapResponse>> GetForDispatcherMonitoringAsync(
        Guid actorId,
        string loginType,
        string role,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<SosTrackingResponse> GetTrackingForDispatcherAsync(
        Guid sosRequestId,
        string loginType,
        string role,
        CancellationToken cancellationToken = default);

    Task<SosTrackingResponse> GetTrackingForRequesterAsync(
        Guid sosRequestId,
        Guid requesterUserId,
        CancellationToken cancellationToken = default);

    Task<CreateSosResponse> CreateAsync(
        Guid requesterUserId,
        CreateSosRequest request,
        CancellationToken cancellationToken = default);

    Task UpdateLocationAsync(
        Guid requesterUserId,
        Guid sosRequestId,
        UpdateSosLocationRequest request,
        CancellationToken cancellationToken = default);

    Task<CloseSosResponse> CloseAsync(
        Guid requesterUserId,
        Guid sosRequestId,
        CloseSosRequest request,
        CancellationToken cancellationToken = default);
}

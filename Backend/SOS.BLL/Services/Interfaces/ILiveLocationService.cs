using SOS.Shared.Contracts.SafetyCircles;

namespace SOS.BLL.Services.Interfaces;

public interface ILiveLocationService
{
    Task<LiveLocationResponse> StartAsync(Guid userId, StartLiveLocationRequest request,
        CancellationToken cancellationToken = default);
    Task<LiveLocationResponse> UpdateAsync(Guid userId, UpdateLiveLocationRequest request,
        CancellationToken cancellationToken = default);
    Task<MyLiveLocationStatusResponse> GetStatusAsync(Guid userId);
    Task StopAsync(Guid userId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LiveLocationResponse>> GetCurrentAsync(Guid userId, Guid? circleId,
        CancellationToken cancellationToken = default);
    Task<LocationConsentResponse> UpdateConsentAsync(Guid userId, Guid circleId, bool consent,
        CancellationToken cancellationToken = default);
    Task RevokeMemberAsync(Guid circleId, Guid userId, bool revokeAccess = false,
        CancellationToken cancellationToken = default);
}

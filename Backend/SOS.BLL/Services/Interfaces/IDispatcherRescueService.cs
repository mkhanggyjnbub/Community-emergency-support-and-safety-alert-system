using SOS.BLL.DTOs.SosRequests;

namespace SOS.BLL.Services.Interfaces;

public interface IDispatcherRescueService
{
    Task<IReadOnlyList<AdditionalRescueRequestResponse>> GetAdditionalRequestsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DispatcherSupporterCandidateResponse>> GetSupportersAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken = default);

    Task<InviteSupporterResponse> InviteSupporterAsync(
        Guid dispatcherStaffId,
        Guid sosRequestId,
        Guid supporterUserId,
        CancellationToken cancellationToken = default);
}

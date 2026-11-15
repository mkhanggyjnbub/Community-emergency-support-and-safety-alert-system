using SOS.BLL.DTOs.SosRequests;

namespace SOS.BLL.Services.Interfaces;

public interface ISosCompletionService
{
    Task<SosCompletionConfirmationResponse> StartAsync(
        Guid rescueRequestId,
        Guid supporterUserId,
        string completionImageUrl,
        CancellationToken cancellationToken = default);

    Task<SosCompletionDecisionResponse> ConfirmAsync(
        Guid sosRequestId,
        Guid requesterUserId,
        CancellationToken cancellationToken = default);

    Task<SosCompletionDecisionResponse> ContinueAsync(
        Guid sosRequestId,
        Guid requesterUserId,
        ContinueSosSupportRequest request,
        CancellationToken cancellationToken = default);

    Task ProcessExpiredAsync(CancellationToken cancellationToken = default);
}

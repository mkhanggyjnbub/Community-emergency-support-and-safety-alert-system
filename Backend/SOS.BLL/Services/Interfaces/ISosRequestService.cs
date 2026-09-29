using SOS.Shared.Contracts.SosRequests;

namespace SOS.BLL.Services.Interfaces;

public interface ISosRequestService
{
    Task<CreateSosResponse> CreateAsync(
        Guid requesterUserId,
        CreateSosRequest request,
        CancellationToken cancellationToken = default);

    Task<CloseSosResponse> CloseAsync(
        Guid requesterUserId,
        Guid sosRequestId,
        CloseSosRequest request,
        CancellationToken cancellationToken = default);
}

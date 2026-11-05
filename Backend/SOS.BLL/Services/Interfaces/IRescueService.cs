using SOS.BLL.DTOs.Rescue;

namespace SOS.BLL.Services.Interfaces;

public interface IRescueService
{
    Task<IReadOnlyList<AvailableRescueResponse>> GetAvailableAsync(
        Guid supporterUserId,
        CancellationToken cancellationToken = default);

    Task<RescueHistoryResponse> GetHistoryAsync(
        Guid supporterUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<AcceptRescueResponse> AcceptAsync(
        Guid supporterUserId,
        Guid sosRequestId,
        CancellationToken cancellationToken = default);
}

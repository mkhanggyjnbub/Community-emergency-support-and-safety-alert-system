using SOS.BLL.DTOs.SupporterPerformance;

namespace SOS.BLL.Services.Interfaces;

public interface ISupporterPerformanceService
{
    Task<SupportPointResponseDto> GetSupportPointsAsync(Guid actorId, string actorRole, Guid? targetUserId, CancellationToken cancellationToken = default);
    Task<SupporterPerformanceResponseDto> GetPerformanceAsync(Guid actorId, string actorRole, Guid? targetUserId, CancellationToken cancellationToken = default);
    Task<SupportPointHistoryListDto> GetHistoryAsync(Guid actorId, string actorRole, Guid? targetUserId, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<SupportPointHistoryItemDto> UpdatePointsAsync(Guid administratorId, string actorRole, UpdateSupportPointsRequestDto request, CancellationToken cancellationToken = default);
    Task<SupportPointRestoreRequestResponseDto> CreateRestoreRequestAsync(Guid supporterId, string actorRole, CreateSupportPointRestoreRequestDto request, CancellationToken cancellationToken = default);
}

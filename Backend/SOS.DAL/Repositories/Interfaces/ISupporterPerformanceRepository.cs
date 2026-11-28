using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface ISupporterPerformanceRepository
{
    Task InitializePointsIfMissingAsync(Guid userId, int initialPoints, DateTime changedAt,
        CancellationToken cancellationToken);
    Task<int> ExpirePointSuspensionsAsync(DateTime now, CancellationToken cancellationToken);
    Task<AppUser?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> HasCustomerSupportRelationshipAsync(
        Guid customerUserId,
        Guid supporterUserId,
        CancellationToken cancellationToken = default);
    Task<(int Assigned, int Completed, int Cancelled, int Declined, decimal? AverageResponseSeconds)> GetTaskMetricsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
    Task<(List<SupportPointHistory> Items, int TotalCount)> GetHistoryAsync(
        Guid userId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<SupportPointHistory?> GetHistoryByIdAsync(Guid historyId, CancellationToken cancellationToken = default);
    Task<SupportPointHistory> UpdatePointsAsync(
        Guid targetUserId,
        Guid administratorId,
        int pointDelta,
        string reason,
        string idempotencyKey,
        DateTime changedAt,
        CancellationToken cancellationToken = default);
    Task<bool> HasPendingRestoreRequestAsync(Guid requesterUserId, Guid historyId, CancellationToken cancellationToken = default);
    Task<PointRestoreRequest> AddRestoreRequestAsync(PointRestoreRequest request, CancellationToken cancellationToken = default);
    Task<(List<PointRestoreRequest> Items, int TotalCount)> GetPagedRestoreRequestsAsync(
        Guid? requesterUserId,
        string? status,
        int pageNumber,
        int pageSize,
        string staffRole,
        CancellationToken cancellationToken = default);
    Task<PointRestoreRequest?> GetRestoreRequestByIdAsync(Guid restoreRequestId, string staffRole, CancellationToken cancellationToken = default);
    Task<PointRestoreRequest> ReviewRestoreRequestAsync(
        Guid restoreRequestId,
        Guid reviewerStaffId,
        string staffRole,
        string decision,
        int? restoredPoints,
        string reviewNote,
        DateTime reviewedAt,
        CancellationToken cancellationToken = default);
}

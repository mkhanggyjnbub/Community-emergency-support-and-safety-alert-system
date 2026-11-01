namespace SOS.BLL.DTOs.SupporterPerformance;

public sealed record SupportPointResponseDto(Guid UserId, string FullName, int SupportPoints);

public sealed record SupporterPerformanceResponseDto(
    Guid UserId,
    string FullName,
    string UserType,
    int? SupportPoints,
    int AssignedTasks,
    int CompletedTasks,
    int CancelledTasks,
    int DeclinedTasks,
    decimal SuccessRate,
    decimal? AverageResponseSeconds);

public sealed record SupportPointHistoryItemDto(
    Guid SupportPointHistoryId,
    int PointDelta,
    int BalanceAfter,
    string EventType,
    string Reason,
    DateTime CreatedAt,
    string? RestoreRequestStatus);

public sealed record SupportPointHistoryListDto(
    Guid UserId,
    IReadOnlyList<SupportPointHistoryItemDto> Items,
    int PageNumber,
    int PageSize,
    int TotalItems,
    int TotalPages);

public sealed record UpdateSupportPointsRequestDto(
    Guid TargetUserId,
    int PointDelta,
    string Reason,
    string? IdempotencyKey);

public sealed record CreateSupportPointRestoreRequestDto(
    Guid SupportPointHistoryId,
    string RequestContent);

public sealed record SupportPointRestoreRequestResponseDto(
    Guid RestoreRequestId,
    Guid RequesterUserId,
    Guid SupportPointHistoryId,
    string RequestContent,
    string Status,
    DateTime CreatedAt);

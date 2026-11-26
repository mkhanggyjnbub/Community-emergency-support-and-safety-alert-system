namespace SOS.BLL.DTOs.SupporterPerformance;

public sealed record SupportPointResponseDto(
    Guid UserId,
    string FullName,
    int SupportPoints,
    string UserType,
    string? SupporterStatus,
    SupporterLifecycleSummaryDto? Lifecycle);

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
    decimal? AverageResponseSeconds,
    string? SupporterStatus = null,
    SupporterLifecycleSummaryDto? Lifecycle = null);

public sealed record SupportPointHistoryItemDto(
    Guid SupportPointHistoryId,
    int PointDelta,
    int BalanceAfter,
    string EventType,
    string Reason,
    DateTime CreatedAt,
    string? RestoreRequestStatus,
    Guid? RescueRequestId,
    Guid? ViolationRecordId,
    Guid? SourceRestoreRequestId,
    Guid? PerformedByStaffId,
    Guid? PenaltyAppealId = null);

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

public sealed record SupportPointRestoreRequestListRequestDto(
    Guid? RequesterUserId = null,
    string? Status = null,
    int PageNumber = 1,
    int PageSize = 10);

public sealed record SupportPointRestoreRequestDetailDto(
    Guid RestoreRequestId,
    Guid RequesterUserId,
    string RequesterName,
    string RequesterEmail,
    Guid SupportPointHistoryId,
    int DeductedPoints,
    int BalanceAfterDeduction,
    string DeductionReason,
    DateTime DeductedAt,
    string RequestContent,
    string Status,
    int? RestoredPoints,
    string? ReviewNote,
    Guid? ReviewedByStaffId,
    DateTime CreatedAt,
    DateTime? ReviewedAt,
    Guid? SourceReportId = null);

public sealed record SupportPointRestoreRequestListResponseDto(
    int TotalItems,
    int PageNumber,
    int PageSize,
    int TotalPages,
    IReadOnlyList<SupportPointRestoreRequestDetailDto> Items);

public sealed record ReviewSupportPointRestoreRequestDto(
    string Decision,
    int? RestoredPoints,
    string ReviewNote);

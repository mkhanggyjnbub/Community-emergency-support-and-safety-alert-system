namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityRestoreRequestListItemDto(
    Guid RestoreRequestId,
    Guid RequesterUserId,
    string RequesterName,
    string RequesterEmail,
    string UserType,
    Guid CredibilityHistoryId,
    int PointDelta,
    int BalanceAfter,
    string HistoryReason,
    string RequestContent,
    string Status,
    int? RestoredPoints,
    string? ReviewNote,
    DateTime CreatedAt,
    DateTime? ReviewedAt,
    Guid? SourceReportId = null,
    Guid? PenaltyAppealId = null,
    bool HasAccountSuspension = false,
    int DeductedSupportPoints = 0);

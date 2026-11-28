namespace SOS.BLL.DTOs.Reports;

public sealed record CreateReportRequest(string TargetType, Guid TargetId, string Reason)
{
    public Guid? BehaviorId { get; init; }
    public Guid? ClientRequestId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public Stream? Image { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string? ImageFileName { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string? ImageContentType { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public long ImageSizeBytes { get; init; }
}

public sealed record ReportListRequest(
    string? TargetType = null, Guid? TargetId = null, string? Status = null,
    int Page = 1, int PageSize = 20);

public sealed record CreatedReportResponse(
    Guid ReportId, string TargetType, Guid TargetId, string Status, DateTime CreatedAt);

public sealed record ReportSubmissionAccessResponse(
    int Score,
    string Level,
    string AccessMode,
    bool IsAllowed,
    int Limit,
    int Used,
    int Remaining,
    int WindowMinutes,
    bool RequiresReview,
    bool SeriousSafetyReportsAlwaysAccepted,
    string Message);

public sealed record ReportListItemResponse(
    Guid ReportId, string TargetType, Guid TargetId, string Reason, string Status,
    Guid ReporterUserId, string ReporterName, DateTime CreatedAt,
    Guid? ReviewedByStaffId, string? ReviewNote, DateTime? ReviewedAt);

public sealed record ReportListResponse(
    IReadOnlyList<ReportListItemResponse> Items, int TotalCount, int Page, int PageSize, int TotalPages);

public sealed record ReportTargetResponse(
    string Type, Guid Id, bool IsAvailable, string? Name, string? Content, string? Status,
    Guid? AuthorUserId = null, string? AuthorName = null, string? ParentType = null, Guid? ParentId = null, double? Latitude = null, double? Longitude = null)
{
    public string? RiskLevel { get; init; }
    public DateTime? CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
    public bool HasImage { get; init; }
}

public sealed record ReportStatusHistoryResponse(
    Guid ActivityId, string? PreviousStatus, string Status, Guid? ReviewerStaffId,
    string? ReviewNote, DateTime CreatedAt);

public sealed record ReportDetailResponse(
    ReportListItemResponse Report, ReportTargetResponse Target, string? ReviewerName,
    IReadOnlyList<string> AllowedNextStatuses, IReadOnlyList<ReportStatusHistoryResponse> History, string? ImageUrl = null,
    bool CanDeductCredibility = false, Guid? ReportedBehaviorId = null, ReportPenaltySummary? Penalty = null)
{
    public string? ReportedBehaviorName { get; init; }
    public ReportAiAnalysisResponse? AiAnalysis { get; init; }
}

public sealed record ReportAiAnalysisResponse(
    decimal MatchScore, decimal Confidence, bool SufficientEvidence, string Explanation,
    string ModelVersion, string Recommendation, DateTime CreatedAt);

public sealed record ReportPenaltySummary(Guid? ViolationRecordId, int DeductedPoints, int? BalanceAfter,
    bool AlreadyApplied, string? SkippedReason = null, int SupportDeductedPoints = 0, int? SupportBalanceAfter = null,
    int SuspensionMinutes = 0, bool PermanentSuspension = false, DateTime? SuspendedUntil = null, DateTime? SuspendedFrom = null, DateTime? AppealDeadline = null, string? AppealStatus = null);

public sealed record UpdateReportStatusRequest(
    string Status, string ExpectedStatus, DateTime? ExpectedReviewedAt = null, string? ReviewNote = null, Guid? BehaviorId = null, Guid? PenaltyId = null, int? ExpectedCredibilityDeduction = null);

public sealed record UpdatedReportStatusResponse(
    Guid ReportId, string Status, Guid ReviewedByStaffId, string? ReviewNote, DateTime ReviewedAt, ReportPenaltySummary? Penalty = null);

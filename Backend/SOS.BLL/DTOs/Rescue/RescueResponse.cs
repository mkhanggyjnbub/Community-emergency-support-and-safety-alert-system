namespace SOS.BLL.DTOs.Rescue;

public sealed record AvailableRescueResponse(
    Guid SosRequestId,
    string DangerLevel,
    string SosStatus,
    DateTimeOffset TriggeredAt,
    string DistanceBand,
    Guid? RescueRequestId,
    string? SupportStatus);

public sealed record RescueDetailResponse(
    Guid RescueRequestId,
    Guid SosRequestId,
    Guid RequesterUserId,
    string RequesterName,
    string? RequesterAvatarUrl,
    string? RequesterPhoneNumber,
    string Message,
    double Latitude,
    double Longitude,
    decimal? LocationAccuracyM,
    DateTimeOffset LocationCapturedAt,
    string DangerLevel,
    string SosStatus,
    string SupportStatus,
    DateTimeOffset TriggeredAt,
    DateTimeOffset AssignedAt,
    DateTimeOffset? RespondedAt,
    string? CompletionImageUrl,
    DateTimeOffset? CompletionSubmittedAt,
    DateTimeOffset? ReviewedAt,
    string? ReviewNote,
    string? CancelReason,
    DateTimeOffset? CancelledAt,
    Guid? AdditionalRescueRequestId = null);

public sealed record AcceptRescueResponse(
    Guid RescueRequestId,
    Guid SosRequestId,
    string Status,
    DateTimeOffset RespondedAt);

public sealed record CancelRescueRequest(string Reason);

public sealed record CancelRescueResponse(
    Guid RescueRequestId,
    Guid SosRequestId,
    string Status,
    string CancelReason,
    DateTimeOffset CancelledAt);

public sealed record CreateAdditionalRescueRequest(
    string Reason,
    int RequestedSupporterCount);

public sealed record CreateAdditionalRescueResponse(
    Guid AdditionalRescueRequestId,
    Guid RescueRequestId,
    Guid SosRequestId,
    string Reason,
    int RequestedSupporterCount,
    string Status,
    int SupporterRecipientCount,
    int DispatcherRecipientCount,
    DateTimeOffset RequestedAt);

public sealed record RescueHistoryItemResponse(
    Guid RescueRequestId,
    Guid SosRequestId,
    Guid RequesterUserId,
    string RequesterName,
    string? RequesterAvatarUrl,
    string Message,
    string DangerLevel,
    string SosStatus,
    string RescueStatus,
    double Latitude,
    double Longitude,
    DateTimeOffset LocationCapturedAt,
    DateTimeOffset TriggeredAt,
    DateTimeOffset AssignedAt,
    DateTimeOffset? RespondedAt,
    DateTimeOffset? CompletedAt,
    string? CancelReason,
    DateTimeOffset? CancelledAt,
    string? CompletionImageUrl,
    DateTimeOffset? CompletionSubmittedAt,
    DateTimeOffset? ReviewedAt,
    string? ReviewNote);

public sealed record RescueHistoryResponse(
    IReadOnlyList<RescueHistoryItemResponse> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages);

public sealed class SubmitRescueCompletionRequest
{
    public required Stream Image { get; init; }
    public required string ImageFileName { get; init; }
    public string? ImageContentType { get; init; }
    public long ImageSizeBytes { get; init; }
}

public sealed record SubmitRescueCompletionResponse(
    Guid RescueRequestId,
    string Status,
    string CompletionImageUrl,
    DateTimeOffset SubmittedAt,
    Guid? ConfirmationId = null,
    DateTimeOffset? ConfirmationExpiresAt = null);

public sealed record RescueCompletionReviewItemResponse(
    Guid RescueRequestId,
    Guid SosRequestId,
    Guid SupporterUserId,
    string SupporterName,
    Guid RequesterUserId,
    string RequesterName,
    string DangerLevel,
    string Status,
    string RewardReviewStatus,
    string CompletionImageUrl,
    DateTimeOffset SubmittedAt,
    DateTimeOffset AssignedAt,
    DateTimeOffset? RespondedAt,
    double Latitude,
    double Longitude,
    DateTimeOffset TriggeredAt,
    DateTimeOffset? ReviewedAt,
    string? ReviewNote,
    RescueRewardPolicyAssessmentResponse? RewardPolicy = null);

public sealed record RescueCompletionReviewPageResponse(
    IReadOnlyList<RescueCompletionReviewItemResponse> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages);

public sealed record RescueRewardHistoryItemResponse(
    Guid RescueRequestId,
    Guid RequesterUserId,
    string RequesterName,
    int AwardedPoints,
    DateTimeOffset AwardedAt);

public sealed record RescueRewardPolicyAssessmentResponse(
    int RewardPoints,
    int DailyPointCap,
    int PointsAwardedToday,
    int PointsRemainingToday,
    int SamePairRewardsLast24Hours,
    DateTimeOffset? LastSamePairRewardAt,
    int SamePairRewardsLast30Days,
    int ReciprocalRewardsLast30Days,
    int SupporterRewardsLast30Days,
    int DistinctRequestersLast30Days,
    bool RequiresPairOverride,
    bool DailyCapWouldBeExceeded,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<RescueRewardHistoryItemResponse> RecentRewards);

public sealed record ReviewRescueCompletionRequest(
    bool Approved,
    string? Note,
    bool OverridePairLimit = false);

public sealed record ReviewRescueCompletionResponse(
    Guid RescueRequestId,
    string Status,
    string RewardReviewStatus,
    Guid DispatcherStaffId,
    DateTimeOffset ReviewedAt,
    int AwardedPoints,
    string? ReviewNote,
    bool PairLimitOverridden);

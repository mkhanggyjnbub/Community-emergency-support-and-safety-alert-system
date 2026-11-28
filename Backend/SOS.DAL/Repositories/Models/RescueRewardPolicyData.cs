using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Models;

public sealed record RescueRewardPolicyData(
    RescueRequest Rescue,
    int PointsAwardedToday,
    int SamePairRewardsLast24Hours,
    DateTime? LastSamePairRewardAt,
    int SamePairRewardsLast30Days,
    int ReciprocalRewardsLast30Days,
    int SupporterRewardsLast30Days,
    int DistinctRequestersLast30Days,
    IReadOnlyList<ApprovedRescueReward> RecentRewards);

public sealed record ApprovedRescueReward(
    Guid RescueRequestId,
    Guid RequesterUserId,
    string RequesterName,
    int AwardedPoints,
    DateTime ReviewedAt);

public sealed record RescueReviewPersistenceResult(
    RescueRequest Rescue,
    int AwardedPoints,
    bool PairLimitOverridden,
    bool SupporterDemoted,
    string? SupporterLifecycleChangeType = null);

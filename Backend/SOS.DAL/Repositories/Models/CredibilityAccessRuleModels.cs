using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Models;

public sealed record CredibilityAccessRuleUpdate(
    string AccessType,
    int? MaxUsage,
    int? WindowMinutes,
    bool IsActive,
    DateTime EffectiveFrom,
    string Description,
    int ExpectedVersion,
    string NotificationTitle,
    string NotificationContent);

public enum CredibilityAccessRuleUpdateOutcome
{
    Updated,
    NoChange,
    NotFound,
    VersionConflict
}

public sealed record CredibilityAccessRuleUpdateResult(
    CredibilityAccessRuleUpdateOutcome Outcome,
    CredibilityRestrictionRule? Rule,
    Guid? NotificationId);

public sealed record FeatureUsageStatus(int Used, DateTime? ResetAt);

public enum FeatureUsageReservationOutcome
{
    Reserved,
    AlreadyReserved,
    AlreadyCompleted,
    LimitExceeded
}

public sealed record FeatureUsageReservationResult(
    FeatureUsageReservationOutcome Outcome,
    Guid? UsageEventId,
    int Used,
    DateTime? ResetAt);

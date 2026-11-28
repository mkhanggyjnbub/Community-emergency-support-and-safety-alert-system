namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityAccessRuleDto(
    Guid RuleId,
    string FeatureCode,
    string CredibilityLevel,
    int MinScore,
    int MaxScore,
    string AccessType,
    int? MaxUsage,
    int? WindowMinutes,
    bool IsActive,
    DateTime EffectiveFrom,
    string Description,
    Guid UpdatedByStaffId,
    DateTime UpdatedAt,
    int Version);

public sealed record UpdateCredibilityAccessRuleRequest(
    string FeatureCode,
    string CredibilityLevel,
    string AccessType,
    int? MaxUsage,
    int? WindowMinutes,
    bool IsActive,
    DateTime EffectiveFrom,
    string? Description,
    string NotificationTitle,
    string NotificationContent,
    int Version);

public sealed record UpdateCredibilityAccessRuleResponse(
    CredibilityAccessRuleDto Rule,
    bool Changed,
    bool NotificationQueued,
    Guid? NotificationId);

public sealed record CredibilityAccessRuleHistoryDto(
    Guid HistoryId,
    int PreviousVersion,
    int NewVersion,
    string OldValues,
    string NewValues,
    Guid UpdatedByStaffId,
    string UpdatedByStaffName,
    DateTime CreatedAt,
    Guid NotificationId);

namespace SOS.BLL.DTOs.SupporterPerformance;

public sealed record SupporterLifecycleEventDto(
    Guid EventId,
    string EventType,
    string FromUserType,
    string? FromSupporterStatus,
    string ToUserType,
    string? ToSupporterStatus,
    int SupportPointsAtEvent,
    int CredibilityScoreAtEvent,
    string ReasonCode,
    string Reason,
    DateTime EffectiveAt);

public sealed record SupporterLifecycleSummaryDto(
    string UserType,
    string? SupporterStatus,
    string StatusLabel,
    string StatusDescription,
    bool CanReceiveNewRescue,
    int DemotionCount,
    DateTime? LastDemotedAt,
    string? LastDemotionReason,
    DateTime? CooldownUntil,
    bool CanRequestReinstatement,
    IReadOnlyList<SupporterLifecycleEventDto> Events);

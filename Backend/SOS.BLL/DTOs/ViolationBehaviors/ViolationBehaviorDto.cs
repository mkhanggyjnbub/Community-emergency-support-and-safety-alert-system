namespace SOS.BLL.DTOs.ViolationBehaviors;

public sealed record ViolationBehaviorDto(
    Guid BehaviorId,
    string BehaviorCode,
    string BehaviorName,
    string Description,
    string Severity,
    bool IsActive,
    string TargetActorType,
    DateTime CreatedAt,
    DateTime UpdatedAt);

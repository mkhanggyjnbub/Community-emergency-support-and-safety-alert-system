namespace SOS.BLL.DTOs.ViolationBehaviors;

public sealed record UpdateViolationBehaviorDto(
    string BehaviorCode,
    string BehaviorName,
    string Description,
    string Severity,
    bool IsActive,
    string TargetActorType = "");

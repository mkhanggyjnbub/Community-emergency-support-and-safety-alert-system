namespace SOS.BLL.DTOs.ViolationBehaviors;

public sealed record CreateViolationBehaviorDto(
    string BehaviorCode,
    string BehaviorName,
    string Description,
    string Severity,
    bool IsActive = true,
    string TargetActorType = "");

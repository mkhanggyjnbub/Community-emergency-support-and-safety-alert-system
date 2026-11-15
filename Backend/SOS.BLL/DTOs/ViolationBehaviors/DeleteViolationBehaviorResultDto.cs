namespace SOS.BLL.DTOs.ViolationBehaviors;

public sealed record DeleteViolationBehaviorResultDto(
    Guid BehaviorId,
    string Action,
    string Message);

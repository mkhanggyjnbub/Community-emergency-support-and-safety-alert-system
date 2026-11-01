namespace SOS.BLL.DTOs.ViolationBehaviors;

public sealed record ViolationBehaviorQueryDto(
    string? Search = null,
    string? Severity = null,
    string? Audience = null,
    bool? IsActive = null,
    int PageNumber = 1,
    int PageSize = 10);

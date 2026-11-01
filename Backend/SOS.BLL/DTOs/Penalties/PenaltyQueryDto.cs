namespace SOS.BLL.DTOs.Penalties;

public sealed record PenaltyQueryDto(
    string? Search = null,
    Guid? BehaviorId = null,
    string? Audience = null,
    bool? IsActive = null,
    int PageNumber = 1,
    int PageSize = 10);

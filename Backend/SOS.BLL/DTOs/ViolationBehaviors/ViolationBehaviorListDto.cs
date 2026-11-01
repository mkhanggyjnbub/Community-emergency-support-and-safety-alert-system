namespace SOS.BLL.DTOs.ViolationBehaviors;

public sealed record ViolationBehaviorListDto(
    int TotalItems,
    int PageNumber,
    int PageSize,
    int TotalPages,
    IReadOnlyList<ViolationBehaviorDto> Items);

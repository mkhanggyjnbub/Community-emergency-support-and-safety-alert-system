namespace SOS.BLL.DTOs.Penalties;

public sealed record PenaltyListDto(
    int TotalItems,
    int PageNumber,
    int PageSize,
    int TotalPages,
    IReadOnlyList<PenaltyDto> Items);

namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityRestoreRequestListResponseDto(
    int TotalItems,
    int PageNumber,
    int PageSize,
    int TotalPages,
    IReadOnlyList<CredibilityRestoreRequestListItemDto> Items);

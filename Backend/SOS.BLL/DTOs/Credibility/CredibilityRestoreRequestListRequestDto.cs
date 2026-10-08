namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityRestoreRequestListRequestDto(
    Guid? TargetUserId = null,
    string? Status = null,
    int PageNumber = 1,
    int PageSize = 10);

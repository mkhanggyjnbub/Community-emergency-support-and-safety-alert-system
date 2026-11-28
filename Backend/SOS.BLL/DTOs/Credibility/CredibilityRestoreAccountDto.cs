namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityRestoreAccountDto(Guid UserId, string FullName, string Email, string Role, int RequestCount, int CredibilityCount);

public sealed record CredibilityRestoreAccountsResponseDto(int TotalItems, int PageNumber, int TotalPages, IReadOnlyList<CredibilityRestoreAccountDto> Items);

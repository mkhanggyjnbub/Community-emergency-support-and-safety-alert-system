using System;

namespace SOS.BLL.DTOs.Account;

public record AccountResponse
{
    public Guid Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string AccountType { get; init; } = string.Empty;
    public bool? HasEkyc { get; init; }
    public int? CredibilityScore { get; init; }
    public int? SupportPoints { get; init; }
}

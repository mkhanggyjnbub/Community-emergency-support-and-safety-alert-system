namespace SOS.BLL.DTOs.Auth;

public sealed class LoginResponse
{
    public required string Token { get; init; }
    public required Guid UserId { get; init; }
    public required string FullName { get; init; }
    public required string Email { get; init; }
    public required string Role { get; init; }
    public required string LoginType { get; init; }
    public required DateTime ExpiresAt { get; init; }
    public required string RefreshToken { get; init; }

    public string? PhoneNumber { get; init; }
    public string? AvatarUrl { get; init; }
    public int CredibilityScore { get; init; }
    public string? SupporterStatus { get; init; }
    public bool IsAvailableForSupport { get; init; }
    public string ContentTemplate { get; init; } = string.Empty;
    public int CountdownSeconds { get; init; } = 5;
    public bool AutoRecordEvidence { get; init; }
    public bool NotifyContacts { get; init; }
    public bool NotifySafetyCircle { get; init; }
    public bool UseContactSettings { get; init; } = true;
    public DateTime? SosSettingsUpdatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}

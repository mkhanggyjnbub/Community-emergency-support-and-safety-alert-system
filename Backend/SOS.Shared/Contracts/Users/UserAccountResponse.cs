namespace SOS.Shared.Contracts.Users;

public sealed class UserAccountResponse
{
    public required Guid UserId { get; init; }
    public required string ConnectionCode { get; init; }
    public required string UserType { get; init; }
    public required int CredibilityScore { get; init; }
    public required string Email { get; init; }
    public string? PhoneNumber { get; init; }
    public required string FullName { get; init; }
    public string? AvatarUrl { get; init; }
    public required string Status { get; init; }
    public string? SupporterStatus { get; init; }
    public DateTime? EmailVerifiedAt { get; init; }
    public required DateTime CreatedAt { get; init; }
    public required DateTime UpdatedAt { get; init; }
}

namespace SOS.Shared.Contracts.Profile;

public sealed record ProfileResponse
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public string? AvatarUrl { get; init; }
    public DateTime CreatedAt { get; init; }
    
    // Staff specific
    public string? Position { get; init; }
    public string? StaffCode { get; init; }
    public string? AssignedArea { get; init; }

    // User specific
    public string? ConnectionCode { get; init; }
    public int? CredibilityScore { get; init; }
}

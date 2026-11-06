using System.Text.Json.Serialization;

namespace SOS.BLL.DTOs.Profile;

[JsonDerivedType(typeof(UserProfileResponse))]
[JsonDerivedType(typeof(StaffProfileResponse))]
public abstract record ProfileResponse
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public string? AvatarUrl { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? Status { get; init; }
    public DateTime? EmailVerifiedAt { get; init; }
    public string Type { get; init; } = string.Empty;
    public bool IsEkycVerified { get; init; }
    public bool HasPassword { get; init; }
    public bool IsGoogleLinked { get; init; }
}

public sealed record UserProfileResponse : ProfileResponse
{
    public string? ConnectionCode { get; init; }
    public int? CredibilityScore { get; init; }
    public int? SupportPoints { get; init; }
    public string? Role { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public string? Gender { get; init; }
    public string? Address { get; init; }
    public string? ProvinceCode { get; init; }
    public string? CommuneCode { get; init; }
    public string? SupporterStatus { get; init; }
    public bool IsAvailableForSupport { get; init; }

    public UserProfileResponse()
    {
        Type = "User";
    }
}

public sealed record StaffProfileResponse : ProfileResponse
{
    public string? Position { get; init; }
    public string? StaffCode { get; init; }
    public string? AssignedArea { get; init; }

    public StaffProfileResponse()
    {
        Type = "Staff";
    }
}

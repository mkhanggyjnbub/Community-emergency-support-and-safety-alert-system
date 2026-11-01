namespace SOS.BLL.DTOs.SafetyCircles;

public sealed class SafetyCircleMembershipResponse
{
    public required Guid CircleId { get; init; }

    public required string CircleName { get; init; }

    public required string OwnerName { get; init; }

    public required string OwnerUserType { get; init; }

    public string? OwnerPhoneNumber { get; init; }

    public DateOnly? OwnerDateOfBirth { get; init; }

    public string? OwnerGender { get; init; }

    public string? OwnerAddress { get; init; }

    public string? OwnerAvatarUrl { get; init; }

    public required string Status { get; init; }

    public DateTime? JoinedAt { get; init; }

    public bool LocationSharingConsent { get; init; }

    public required IReadOnlyList<SafetyCircleParticipantResponse> Members { get; init; }
}

public sealed class SafetyCircleParticipantResponse
{
    public required Guid UserId { get; init; }

    public required string FullName { get; init; }

    public required string UserType { get; init; }

    public string? PhoneNumber { get; init; }

    public DateOnly? DateOfBirth { get; init; }

    public string? Gender { get; init; }

    public string? Address { get; init; }

    public string? AvatarUrl { get; init; }
}

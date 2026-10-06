namespace SOS.Shared.Contracts.SafetyCircles;

public sealed class SafetyCircleMembershipResponse
{
    public required Guid CircleId { get; init; }

    public required string CircleName { get; init; }

    public required string OwnerName { get; init; }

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

    public string? AvatarUrl { get; init; }
}

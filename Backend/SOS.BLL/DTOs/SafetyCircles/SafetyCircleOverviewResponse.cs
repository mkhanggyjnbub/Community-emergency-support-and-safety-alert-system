namespace SOS.BLL.DTOs.SafetyCircles;

public sealed class SafetyCircleOverviewResponse
{
    public required Guid CircleId { get; init; }

    public required string CircleName { get; init; }

    public required SafetyCircleOwnerResponse Owner { get; init; }

    public required IReadOnlyList<SafetyCircleOverviewMemberResponse> Members { get; init; }
}

public sealed class SafetyCircleOwnerResponse
{
    public required Guid UserId { get; init; }

    public required string ConnectionCode { get; init; }

    public required string FullName { get; init; }

    public required string UserType { get; init; }

    public string? PhoneNumber { get; init; }

    public DateOnly? DateOfBirth { get; init; }

    public string? Gender { get; init; }

    public string? Address { get; init; }

    public string? AvatarUrl { get; init; }
}

public sealed class SafetyCircleOverviewMemberResponse
{
    public required Guid CircleMemberId { get; init; }

    public required Guid UserId { get; init; }

    public required string ConnectionCode { get; init; }

    public required string FullName { get; init; }

    public string? EvocativeName { get; init; }

    public required string UserType { get; init; }

    public string? PhoneNumber { get; init; }

    public DateOnly? DateOfBirth { get; init; }

    public string? Gender { get; init; }

    public string? Address { get; init; }

    public required string Status { get; init; }

    public required bool LocationSharingConsent { get; init; }

    public string? AvatarUrl { get; init; }
}

namespace SOS.Shared.Contracts.SafetyCircles;

public sealed class SafetyCircleMemberResponse
{
    public required Guid CircleMemberId { get; init; }

    public required Guid MemberUserId { get; init; }

    public required string FullName { get; init; }

    public string? AvatarUrl { get; init; }

    public string? EvocativeName { get; init; }

    public required string Status { get; init; }
}

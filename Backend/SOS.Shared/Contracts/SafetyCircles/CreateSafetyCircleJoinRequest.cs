namespace SOS.Shared.Contracts.SafetyCircles;

public sealed class CreateSafetyCircleJoinRequest
{
    public string? Code { get; init; }
}

public sealed class SafetyCircleJoinRequestResponse
{
    public required Guid CircleMemberId { get; init; }
    public required string CircleName { get; init; }
    public required string OwnerName { get; init; }
    public required string Status { get; init; }
}

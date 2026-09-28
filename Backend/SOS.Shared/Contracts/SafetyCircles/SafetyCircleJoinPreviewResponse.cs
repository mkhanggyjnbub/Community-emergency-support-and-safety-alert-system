namespace SOS.Shared.Contracts.SafetyCircles;

public sealed class SafetyCircleJoinPreviewResponse
{
    public required string ConnectionCode { get; init; }
    public required string CircleName { get; init; }
    public required string OwnerName { get; init; }
}

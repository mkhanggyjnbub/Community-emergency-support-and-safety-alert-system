namespace SOS.BLL.DTOs.SafetyCircles;

public sealed class SafetyCircleJoinPreviewResponse
{
    public required string ConnectionCode { get; init; }
    public required string CircleName { get; init; }
    public required string OwnerName { get; init; }
}

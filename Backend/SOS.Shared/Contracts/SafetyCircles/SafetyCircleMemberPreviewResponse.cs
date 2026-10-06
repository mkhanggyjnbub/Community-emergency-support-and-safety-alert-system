namespace SOS.Shared.Contracts.SafetyCircles;

public sealed class SafetyCircleMemberPreviewResponse
{
    public required string ConnectionCode { get; init; }
    public required string FullName { get; init; }
    public string? AvatarUrl { get; init; }
    public required string UserType { get; init; }
}

namespace SOS.Shared.Contracts.SafetyCircles;

public sealed class UpdateSafetyCircleMemberNameRequest
{
    public string? NewName { get; init; } = string.Empty;
}

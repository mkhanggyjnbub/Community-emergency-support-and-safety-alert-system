namespace SOS.Shared.Contracts.Auth;

public sealed class SessionResponse
{
    public required Guid UserId { get; init; }
    public required string LoginType { get; init; }
    public required string Role { get; init; }
}

namespace SOS.Shared.Contracts.Auth;

public sealed class RefreshTokenRequest
{
    public required string RefreshToken { get; init; }
}

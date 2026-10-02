namespace SOS.Shared.Contracts.Auth;

public sealed class LoginResponse
{
    public required string Token { get; init; }
    public required Guid UserId { get; init; }
    public required string FullName { get; init; }
    public required string LoginType { get; init; }
    public required DateTime ExpiresAt { get; init; }
<<<<<<< HEAD
=======
    public required string RefreshToken { get; init; }
>>>>>>> origin/develop
}

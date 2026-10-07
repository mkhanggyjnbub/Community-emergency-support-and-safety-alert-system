namespace SOS.BLL.DTOs.Auth;

public sealed class LoginRequest
{
    public string Username { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    public string LoginType { get; init; } = string.Empty;
}

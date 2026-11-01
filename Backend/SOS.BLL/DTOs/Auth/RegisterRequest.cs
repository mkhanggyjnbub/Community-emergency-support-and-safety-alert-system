namespace SOS.BLL.DTOs.Auth;

public sealed class RegisterRequest
{
    public string FullName { get; init; } = string.Empty;

    public string Phone { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;
}

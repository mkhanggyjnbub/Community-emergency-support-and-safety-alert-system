namespace SOS.BLL.DTOs.Auth;

public abstract class PasswordLoginRequest
{
    public string Username { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    public string DeviceIdentifier { get; init; } = string.Empty;
    public string? DeviceName { get; init; }
    public string Platform { get; init; } = "web";
}

namespace SOS.BLL.DTOs.Auth;

public abstract class GoogleLoginRequest
{
    public string IdToken { get; init; } = string.Empty;
    public string? ExistingPassword { get; init; }
    public string DeviceIdentifier { get; init; } = string.Empty;
    public string? DeviceName { get; init; }
    public string Platform { get; init; } = "web";
}

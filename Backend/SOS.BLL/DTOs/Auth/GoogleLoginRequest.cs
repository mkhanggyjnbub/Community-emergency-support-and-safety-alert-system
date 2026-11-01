namespace SOS.BLL.DTOs.Auth;

public sealed class GoogleLoginRequest
{
    public string LoginType { get; init; } = "USER";
    public string IdToken { get; init; } = string.Empty;
    public string? ExistingPassword { get; init; }
    public string DeviceIdentifier { get; init; } = string.Empty;
    public string? DeviceName { get; init; }
    public string Platform { get; init; } = "web";
}

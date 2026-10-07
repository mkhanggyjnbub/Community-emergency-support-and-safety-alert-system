namespace SOS.BLL.DTOs.Auth;

public sealed class LogoutResponse
{
    public required bool Success { get; init; }
    public required string Message { get; init; }
}

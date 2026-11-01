namespace SOS.BLL.DTOs.Auth;

public sealed class ChangePasswordRequest
{
    public string OldPassword { get; init; } = string.Empty;

    public string NewPassword { get; init; } = string.Empty;

    public string ConfirmPassword { get; init; } = string.Empty;
}

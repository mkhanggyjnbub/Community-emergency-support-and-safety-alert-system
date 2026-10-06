using System.ComponentModel.DataAnnotations;

namespace SOS.Shared.Contracts.Auth;

public sealed class ChangePasswordRequest
{
    [Required]
    public string OldPassword { get; init; } = string.Empty;

    [Required]
    [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
    public string NewPassword { get; init; } = string.Empty;
}

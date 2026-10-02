using System.ComponentModel.DataAnnotations;

namespace SOS.Shared.Contracts.Auth;

public sealed class VerifyOtpRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    [StringLength(6, MinimumLength = 6)]
    [RegularExpression(@"^\d+$", ErrorMessage = "OTP must be numeric.")]
    public string Otp { get; init; } = string.Empty;
}

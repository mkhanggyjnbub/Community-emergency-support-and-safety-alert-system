using System.ComponentModel.DataAnnotations;

namespace SOS.Shared.Contracts.Auth;

public class VerifyForgotPasswordOtpRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = null!;

    [Required]
    public string Otp { get; set; } = null!;

    [Required]
    public string LoginType { get; set; } = null!;
}

using System.ComponentModel.DataAnnotations;

namespace SOS.Shared.Contracts.Auth;

public class ForgotPasswordRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = null!;

    [Required]
    public string LoginType { get; set; } = null!; // "User" or "Staff"
}

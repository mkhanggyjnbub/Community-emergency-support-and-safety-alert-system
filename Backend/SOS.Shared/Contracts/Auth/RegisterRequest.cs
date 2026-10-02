using System.ComponentModel.DataAnnotations;

namespace SOS.Shared.Contracts.Auth;

public sealed class RegisterRequest
{
    [Required]
    public string FullName { get; init; } = string.Empty;

    [Required]
    public string Phone { get; init; } = string.Empty;

    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    [MinLength(8)]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[!@#\$%\^&\*\)\(\+=\._-]).{8,}$", 
        ErrorMessage = "Password must be at least 8 characters long and contain at least one uppercase letter, one lowercase letter, one number and one special character.")]
    public string Password { get; init; } = string.Empty;
}

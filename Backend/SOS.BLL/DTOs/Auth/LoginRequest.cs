using System.ComponentModel.DataAnnotations;

namespace SOS.BLL.DTOs.Auth;

public sealed class LoginRequest
{
    [Required]
    public string Username { get; init; } = string.Empty;

    [Required]
    public string Password { get; init; } = string.Empty;

    [Required]
    [RegularExpression("^(?i:USER|STAFF)$", ErrorMessage = "LoginType must be USER or STAFF.")]
    public string LoginType { get; init; } = string.Empty;
}

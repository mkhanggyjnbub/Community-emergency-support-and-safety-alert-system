using System.ComponentModel.DataAnnotations;

namespace SOS.BLL.DTOs.Auth;

public class LoginRequestDto
{
    [Required]
    public string Username { get; set; } = null!;

    [Required]
    public string Password { get; set; } = null!;

    [Required]
    [RegularExpression("^(USER|STAFF)$", ErrorMessage = "LoginType must be 'USER' or 'STAFF'")]
    public string LoginType { get; set; } = null!; // "USER" or "STAFF"
}

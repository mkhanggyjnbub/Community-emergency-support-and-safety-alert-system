using System.ComponentModel.DataAnnotations;

namespace SOS.BLL.DTOs.Auth;

public class ChangePasswordRequestDto
{
    [Required]
    public string OldPassword { get; set; } = null!;

    [Required]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters")]
    public string NewPassword { get; set; } = null!;
}

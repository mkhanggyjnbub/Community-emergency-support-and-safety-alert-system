using System.ComponentModel.DataAnnotations;

namespace SOS.BLL.DTOs.Auth;

public class LogoutRequestDto
{
    [Required]
    public string Token { get; set; } = null!;
}

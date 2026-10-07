using System.ComponentModel.DataAnnotations;

namespace SOS.BLL.DTOs.Auth;

public sealed class LogoutRequest
{
    [Required]
    public string Token { get; init; } = string.Empty;
}

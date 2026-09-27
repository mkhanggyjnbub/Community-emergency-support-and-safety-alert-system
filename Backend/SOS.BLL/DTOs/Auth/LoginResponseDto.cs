using System;

namespace SOS.BLL.DTOs.Auth;

public class LoginResponseDto
{
    public string Token { get; set; } = null!;
    public Guid UserId { get; set; }
    public string FullName { get; set; } = null!;
    public string LoginType { get; set; } = null!;
    // Role could be added here later if needed
}

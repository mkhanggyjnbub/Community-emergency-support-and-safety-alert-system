using System.ComponentModel.DataAnnotations;

namespace SOS.Shared.Contracts.Auth;

public sealed class LogoutRequest
{
    [Required]
    public string Token { get; init; } = string.Empty;
}

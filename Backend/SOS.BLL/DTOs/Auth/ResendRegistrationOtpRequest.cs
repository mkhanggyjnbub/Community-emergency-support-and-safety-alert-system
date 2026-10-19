using System.ComponentModel.DataAnnotations;

namespace SOS.BLL.DTOs.Auth;

public sealed class ResendRegistrationOtpRequest
{
    [Required, EmailAddress]
    public string Email { get; init; } = string.Empty;
    public Guid ChallengeId { get; init; }
}

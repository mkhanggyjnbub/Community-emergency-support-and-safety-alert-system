using System.ComponentModel.DataAnnotations;

namespace SOS.Shared.Contracts.Accounts;

public sealed class UpdateAccountStatusRequest
{
    [Required]
    [RegularExpression(
        "^(?i:pending|active|suspended|deleted)$",
        ErrorMessage = "Status must be pending, active, suspended, or deleted.")]
    public string Status { get; init; } = string.Empty;
}

using System.ComponentModel.DataAnnotations;

namespace SOS.Shared.Contracts.Staff;

public sealed class CreateStaffRequest
{
    [Required]
    [MaxLength(100)]
    public string StaffCode { get; init; } = string.Empty;

    [Required]
    [RegularExpression(
        "^(?i:Dispatcher|MapModerator|Administrator)$",
        ErrorMessage = "Position must be Dispatcher, MapModerator, or Administrator.")]
    public string Position { get; init; } = string.Empty;

    public string? AssignedArea { get; init; }

    [Required]
    [EmailAddress]
    [MaxLength(254)]
    public string Email { get; init; } = string.Empty;

    [Phone]
    [MaxLength(20)]
    public string? PhoneNumber { get; init; }

    [Required]
    [MaxLength(150)]
    public string FullName { get; init; } = string.Empty;

    [Required]
    [MinLength(8)]
    public string TemporaryPassword { get; init; } = string.Empty;
}

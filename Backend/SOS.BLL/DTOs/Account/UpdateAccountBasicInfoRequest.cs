namespace SOS.BLL.DTOs.Account;

public record UpdateAccountBasicInfoRequest
{
    public string FullName { get; init; } = null!;
    // Contact fields apply to Staff accounts only.
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
}

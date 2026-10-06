namespace SOS.BLL.DTOs.Account;

public record UpdateAccountBasicInfoRequest
{
    public string FullName { get; init; } = null!;
    public string Email { get; init; } = null!;
    public string? PhoneNumber { get; init; }
    
    // User only fields
    public DateOnly? DateOfBirth { get; init; }
    public string? Gender { get; init; }
    public string? Address { get; init; }
}

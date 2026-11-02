namespace SOS.API.Contracts.Profile;

public sealed class UpdateProfileForm
{
    public bool ClearPhoneNumber { get; init; }
    public bool ClearAddress { get; init; }
    public bool ClearDateOfBirth { get; init; }
    public string? FullName { get; init; }
    public string? PhoneNumber { get; init; }
    public string? Gender { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public string? Address { get; init; }
    public string? ProvinceCode { get; init; }
    public string? CommuneCode { get; init; }
    public IFormFile? Avatar { get; init; }
}

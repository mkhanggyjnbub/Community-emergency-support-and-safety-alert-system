namespace SOS.API.Contracts.Profile;

public sealed class UpdateProfileForm
{
    public string? FullName { get; init; }
    public string? PhoneNumber { get; init; }
    public string? Gender { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public string? Address { get; init; }
    public IFormFile? Avatar { get; init; }
}

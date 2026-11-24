using SOS.DAL.Entities;
namespace SOS.DAL.Repositories.Models;
public sealed record SupporterRegistrationInfo
{
    public required SupporterRegistration Registration { get; init; }
    public required string ApplicantName { get; init; }
    public required string Email { get; init; }
    public string? Phone { get; init; }
    public required string Role { get; init; }
    public required string AccountStatus { get; init; }
    public bool IsEkycVerified { get; init; }
    public string? ReviewerName { get; init; }
    public int CredibilityScore { get; init; }
    public int? CurrentSupportPoints { get; init; }
    public string? LifecycleData { get; init; }
}

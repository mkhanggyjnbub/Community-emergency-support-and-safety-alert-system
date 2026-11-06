namespace SOS.BLL.DTOs.SupporterRegistration;
public sealed record CreateSupporterRegistrationRequest(string? Reason);
public sealed record SupporterRegistrationResponse(Guid RegistrationId, string Status, string? Reason, DateTime SubmittedAt, DateTime? ReviewedAt, string? RejectionReason);
public sealed record SupporterRegistrationState(bool IsEkycVerified, bool CanApply, string Role, SupporterRegistrationResponse? Latest);

public sealed record SupporterRegistrationDetail(SupporterRegistrationResponse Application, Guid ApplicantId, string ApplicantName,
    string Email, string? Phone, string Role, string AccountStatus, bool IsEkycVerified, string? ReviewerName);
public sealed record SupporterRegistrationList(IReadOnlyList<SupporterRegistrationDetail> Items, int TotalCount, int PageNumber, int PageSize);
public sealed record ReviewSupporterRegistrationRequest(string? Reason);

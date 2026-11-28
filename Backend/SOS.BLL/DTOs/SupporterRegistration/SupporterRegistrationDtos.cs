namespace SOS.BLL.DTOs.SupporterRegistration;
public sealed record CreateSupporterRegistrationRequest(string? Reason);
public sealed record SupporterRegistrationResponse(
    Guid RegistrationId,
    string Status,
    string? Reason,
    DateTime SubmittedAt,
    DateTime? ReviewedAt,
    string? RejectionReason,
    string ApplicationType = "initial",
    Guid? DemotionEventId = null,
    int? SupportPointsAtSubmission = null,
    int? CredibilityScoreAtSubmission = null,
    string? ReviewNote = null);
public sealed record SupporterRegistrationState(
    bool IsEkycVerified,
    bool CanApply,
    string Role,
    SupporterRegistrationResponse? Latest,
    string ApplicationType = "initial",
    DateTime? CooldownUntil = null,
    string? EligibilityMessage = null);

public sealed record SupporterRegistrationDetail(SupporterRegistrationResponse Application, Guid ApplicantId, string ApplicantName,
    string Email, string? Phone, string Role, string AccountStatus, bool IsEkycVerified, string? ReviewerName,
    int? CurrentSupportPoints = null,
    int? CurrentCredibilityScore = null,
    int DemotionCount = 0,
    DateTime? LastDemotedAt = null,
    string? LastDemotionReason = null,
    DateTime? CooldownUntil = null);
public sealed record SupporterRegistrationList(IReadOnlyList<SupporterRegistrationDetail> Items, int TotalCount, int PageNumber, int PageSize);
public sealed record ReviewSupporterRegistrationRequest(string? Reason);

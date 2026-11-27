namespace SOS.BLL.DTOs.SosRequests;

public sealed record DispatcherSupporterCandidateResponse(
    Guid SupporterUserId,
    string FullName,
    string? AvatarUrl,
    string? PhoneNumber,
    string? Address,
    string? ProvinceCode,
    string? CommuneCode,
    string AccountStatus,
    string? SupporterStatus,
    bool IsReadyToHelp,
    bool IsOnline,
    DateTimeOffset? LastSeenAt,
    bool IsBusy,
    bool IsAssignedToThisSos,
    bool IsAlreadyInvited,
    bool CanInvite,
    string? UnavailableReason,
    double? Latitude,
    double? Longitude,
    DateTimeOffset? LocationCapturedAt,
    double? DistanceKm,
    bool IsRecoveryCandidate = false);

public sealed record InviteSupporterRequest(Guid SupporterUserId);

public sealed record InviteSupporterResponse(
    Guid SosRequestId,
    Guid SupporterUserId,
    bool AlreadyInvited,
    DateTimeOffset InvitedAt);

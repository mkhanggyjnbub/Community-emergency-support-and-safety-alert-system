namespace SOS.BLL.DTOs.Supporters;
public sealed record SupporterSummary(Guid UserId, string Name, string Email, string? Phone, string AccountStatus, string? SupporterStatus, bool Available, bool LocationFresh);
public sealed record SupporterList(IReadOnlyList<SupporterSummary> Items, int TotalCount, int Page, int PageSize);
public sealed record NearbySupporter(SupporterSummary Supporter, double DistanceKm);
public sealed record CoordinationSos(Guid SosRequestId, string RequesterName, double Latitude, double Longitude, string Status, DateTime TriggeredAt);
public sealed record AssignSupporterRequest(Guid SosRequestId, Guid SupporterId, double RadiusKm);
public sealed record RespondAssignmentRequest(bool? Accept);
public sealed record SupportAssignment(Guid AssignmentId, Guid SosRequestId, Guid SupporterId, string SupporterName, string RequesterName, string Status, DateTime AssignedAt, DateTime? RespondedAt, double Latitude, double Longitude, Guid? AdditionalRescueRequestId = null, string RequestType = "DISPATCHER_INVITATION");

namespace SOS.BLL.DTOs.SosRequests;

public sealed record AdditionalRescueRequestResponse(
    Guid AdditionalRescueRequestId,
    Guid SosRequestId,
    Guid RequestingRescueRequestId,
    Guid RequestingSupporterUserId,
    string RequestingSupporterName,
    string Reason,
    int RequestedSupporterCount,
    int AcceptedSupporterCount,
    string Status,
    string SosStatus,
    string DangerLevel,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? FulfilledAt);

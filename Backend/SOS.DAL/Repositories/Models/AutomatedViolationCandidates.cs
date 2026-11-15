namespace SOS.DAL.Repositories.Models;

public sealed record UnconfirmedSosCandidate(
    Guid SosRequestId,
    Guid RequesterUserId,
    DateTime RescueCompletedAt);

public sealed record AbandonedRescueCandidate(
    Guid RescueRequestId,
    Guid SupporterUserId,
    string Status,
    DateTime SosClosedAt);

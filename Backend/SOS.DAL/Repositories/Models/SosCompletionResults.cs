using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Models;

public sealed record SosCompletionStartResult(
    SosCompletionConfirmation Confirmation,
    Guid RequesterUserId,
    IReadOnlyList<Guid> SupporterUserIds);

public sealed record SosCompletionDecisionResult(
    SosCompletionConfirmation Confirmation,
    Guid RequesterUserId,
    IReadOnlyList<Guid> SupporterUserIds,
    bool Completed,
    bool AutoClosed,
    IReadOnlyList<Guid> DemotedSupporterUserIds);

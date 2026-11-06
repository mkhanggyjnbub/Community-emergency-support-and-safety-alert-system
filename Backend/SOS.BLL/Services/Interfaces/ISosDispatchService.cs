using SOS.DAL.Entities;

namespace SOS.BLL.Services.Interfaces;

public interface ISosDispatchService
{
    Task DispatchAsync(
        SosRequest request,
        bool notifySupportersAndDispatchers,
        bool notifySafetyCircle,
        CancellationToken cancellationToken = default);

    Task<AdditionalSupportDispatchResult> RequestAdditionalSupportAsync(
        SosRequest request,
        Guid rescueRequestId,
        Guid requestingSupporterId,
        bool notifySupporters,
        bool notifyDispatchers,
        CancellationToken cancellationToken = default);
}

public sealed record AdditionalSupportDispatchResult(
    Guid NotificationId,
    int SupporterRecipientCount,
    int DispatcherRecipientCount,
    DateTimeOffset RequestedAt);

using SOS.DAL.Entities;

namespace SOS.BLL.Services.Interfaces;

public interface ISosDispatchService
{
    Task DispatchAsync(
        SosRequest request,
        bool notifySupportersAndDispatchers,
        bool notifySafetyCircle,
        CancellationToken cancellationToken = default);
}

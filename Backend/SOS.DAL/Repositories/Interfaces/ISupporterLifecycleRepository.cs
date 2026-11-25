using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface ISupporterLifecycleRepository
{
    Task<SupporterLifecycleRegistrationData?> GetRegistrationDataAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> HasPendingPointRestoreAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task ReinstateAsync(
        AppUser applicant,
        SupporterRegistration registration,
        Guid dispatcherStaffId,
        string reason,
        DateTime effectiveAt,
        CancellationToken cancellationToken = default);
}

using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Ekyc;
namespace SOS.DAL.Repositories.Interfaces;
public interface IEkycRepository
{
    Task<Notification?> RecordSubmissionNoticeAsync(Guid userId, Guid id, DateTime now, CancellationToken ct) => Task.FromResult<Notification?>(null);
    Task<bool> IsReadyAsync(CancellationToken ct);
    Task<bool> IsVerifiedAsync(Guid userId, CancellationToken ct);
    Task<EkycVerification?> GetAsync(Guid userId, Guid? id, DateTime now, CancellationToken ct);
    Task<EkycVerification> CreateAsync(Guid userId, Guid requestId, string mode, string consentVersion, DateTime now, int limit, int cooldown, CancellationToken ct);
    Task<bool> ClaimAsync(Guid userId, Guid id, DateTime now, CancellationToken ct);
    Task<bool> CompleteAsync(Guid userId, Guid id, EkycProviderResult result, DateTime now, CancellationToken ct);
}

using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;
namespace SOS.DAL.Repositories.Interfaces;
public interface ISupporterRegistrationRepository
{
    Task<SupporterRegistration?> LatestAsync(Guid userId, CancellationToken ct);
    Task<bool> HasPendingAsync(Guid userId, CancellationToken ct);
    Task<SupporterRegistration?> FindAsync(Guid id, bool tracked, CancellationToken ct);
    Task<SupporterRegistrationInfo?> DetailAsync(Guid id, Guid? owner, CancellationToken ct);
    Task<(IReadOnlyList<SupporterRegistrationInfo> Items, int Total)> ListAsync(string? status, string search, int page, int size, CancellationToken ct);
    void Add(SupporterRegistration registration);
}

using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface IDangerZoneRepository
{
    Task<IReadOnlyList<DangerZoneData>> GetVisibleAsync(
        bool includeUnapproved,
        CancellationToken cancellationToken = default);

    Task<DangerZoneData?> GetDetailAsync(
        Guid zoneId,
        bool includeUnapproved,
        CancellationToken cancellationToken = default);

    Task<DangerZoneData> CreateAsync(
        SaveDangerZoneData zone,
        CancellationToken cancellationToken = default);

    Task<DangerZoneData?> UpdateAsync(
        SaveDangerZoneData zone,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid zoneId,
        CancellationToken cancellationToken = default);
}

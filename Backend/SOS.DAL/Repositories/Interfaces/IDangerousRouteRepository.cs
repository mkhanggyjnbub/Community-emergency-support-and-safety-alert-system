using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface IDangerousRouteRepository
{
    Task<IReadOnlyList<DangerousRouteData>> GetVisibleAsync(bool includeUnapproved, CancellationToken cancellationToken = default);
    Task<DangerousRouteData?> GetDetailAsync(Guid routeId, bool includeUnapproved, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DangerousRouteData>> GetOwnedByUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<DangerousRouteData> CreateAsync(CreateDangerousRouteData route, CancellationToken cancellationToken = default);
    Task<DangerousRouteUpdateResult?> UpdateAsync(UpdateDangerousRouteData route, CancellationToken cancellationToken = default);
    Task<DangerousRouteDeleteResult?> DeleteAsync(Guid routeId, CancellationToken cancellationToken = default);
    Task<DangerousRouteChangeRequestData?> GetPendingChangeRequestAsync(Guid routeId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DangerousRouteChangeRequestData>> GetPendingChangeRequestsAsync(CancellationToken cancellationToken = default);
    Task<DangerousRouteChangeRequestData> CreateChangeRequestAsync(CreateDangerousRouteChangeRequestData request, CancellationToken cancellationToken = default);
    Task<DangerousRouteChangeReviewResult?> ReviewChangeRequestAsync(Guid changeRequestId, Guid reviewerStaffId, bool approved, string? reviewNote, DateTime reviewedAt, CancellationToken cancellationToken = default);
}

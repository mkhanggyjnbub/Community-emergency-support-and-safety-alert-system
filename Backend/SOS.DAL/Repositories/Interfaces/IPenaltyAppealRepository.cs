using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface IPenaltyAppealRepository
{
    Task AdvanceWindowsAsync(DateTime now, CancellationToken ct);
    Task<(IReadOnlyList<ViolationRecord> Items, int Total)> ListAsync(Guid? userId, string? role, string? status,
        string? scope, string? severity, string? search, int page, int pageSize, CancellationToken ct);
    Task<ViolationRecord?> GetAsync(Guid id, Guid? userId, string? role, CancellationToken ct);
    Task<(ViolationRecord Item, string ReviewerRole)> SubmitAsync(Guid id, Guid userId, string reason, CancellationToken ct);
    Task<ViolationRecord> ReviewAsync(Guid id, Guid staffId, string role, string decision, string note, CancellationToken ct);
}

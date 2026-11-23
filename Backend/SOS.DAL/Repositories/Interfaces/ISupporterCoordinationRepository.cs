using SOS.DAL.Entities;
namespace SOS.DAL.Repositories.Interfaces;
public interface ISupporterCoordinationRepository
{
    Task<(IReadOnlyList<AppUser> Items, int Total)> ListAsync(string search, string? status, bool? available, int page, int size, CancellationToken ct);
    Task<IReadOnlyList<AppUser>> CandidatesAsync(DateTime freshSince, CancellationToken ct);
    Task<bool> BusyAsync(Guid supporter, Guid? exceptSos, CancellationToken ct);
    Task LockSupporterAsync(Guid id, CancellationToken ct);
    Task LockSosAsync(Guid id, CancellationToken ct);
    Task ExpirePendingAsync(Guid supporter, DateTime now, CancellationToken ct);
    Task<SosRequest?> SosAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<SosRequest>> ActiveSosAsync(CancellationToken ct);
    Task<RescueRequest?> FindAsync(Guid id, CancellationToken ct);
    Task<RescueRequest?> ExistingAsync(Guid sos, Guid supporter, CancellationToken ct);
    Task<IReadOnlyList<RescueRequest>> AssignmentsAsync(Guid? sos, Guid? owner, CancellationToken ct);
    Notification Add(RescueRequest row);
}

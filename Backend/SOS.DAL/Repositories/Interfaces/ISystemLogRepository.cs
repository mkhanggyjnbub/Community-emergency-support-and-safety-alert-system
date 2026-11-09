using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;
namespace SOS.DAL.Repositories.Interfaces;
public interface ISystemLogRepository
{
    Task<(IReadOnlyList<SystemActivityLog> Items, int Total)> ListAsync(DateTime from, DateTime to, string? type, string? result, string search, int page, int size, CancellationToken ct);
    Task RecordRequestAsync(ActivityRequestData request, CancellationToken ct);
}

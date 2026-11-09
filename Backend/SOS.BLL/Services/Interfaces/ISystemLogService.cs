using SOS.BLL.DTOs.SystemLogs;
namespace SOS.BLL.Services.Interfaces;
public interface ISystemLogService
{
    Task<SystemLogList> ListAsync(DateTimeOffset? from, DateTimeOffset? to, string? entityType, string? result, string? search, int page, int pageSize, CancellationToken ct);
    Task RecordRequestAsync(RecordActivityRequest request, CancellationToken ct);
}

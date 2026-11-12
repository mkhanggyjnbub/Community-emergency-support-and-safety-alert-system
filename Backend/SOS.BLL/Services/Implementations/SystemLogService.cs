using SOS.BLL.DTOs.SystemLogs;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
namespace SOS.BLL.Services.Implementations;
public sealed class SystemLogService(ISystemLogRepository logs, TimeProvider clock) : ISystemLogService
{
    public async Task<SystemLogList> ListAsync(DateTimeOffset? from, DateTimeOffset? to, string? entityType, string? result, string? search, int page, int pageSize, CancellationToken ct)
    {
        var end = to?.UtcDateTime ?? clock.GetUtcNow().UtcDateTime.AddSeconds(1);
        var start = from?.UtcDateTime ?? end.AddDays(-7);
        entityType = string.IsNullOrWhiteSpace(entityType) ? null : entityType.Trim();
        result = string.IsNullOrWhiteSpace(result) ? null : result.Trim();
        search = search?.Trim().ToLowerInvariant() ?? "";
        if (start >= end || end-start > TimeSpan.FromDays(366) || start.Year < 2000 || page is < 1 or > 100000 || pageSize is < 1 or > 100 || search.Length > 200 || entityType is not (null or "sos_request" or "rescue_request" or "checkpoint" or "dangerous_route" or "danger_zone" or "comment" or "report") || result is not (null or "success" or "failure" or "denied"))
            throw new RequestValidationException("Choose a valid date range of up to 366 days, filters and pagination.");
        var data = await logs.ListAsync(start,end,entityType,result,search,page,pageSize,ct);
        return new(data.Items.Select(l => new SystemLogItem(l.ActivityLogId,l.CreatedAt,l.ActorStaff?.FullName ?? l.ActorAppUser?.FullName ?? "System / unauthenticated",l.ActorStaff?.Position ?? l.ActorAppUser?.UserType ?? "System",l.ActionCode,l.EntityType ?? "other",l.EntityId,l.Result,l.RequestId)).ToArray(),data.Total,page,pageSize);
    }
    public Task RecordRequestAsync(RecordActivityRequest request, CancellationToken ct) => logs.RecordRequestAsync(new ActivityRequestData(request.AppUserId,request.StaffId,request.RequestId,request.ActionCode,request.EntityType,request.EntityId,request.StatusCode,request.Method),ct);
}

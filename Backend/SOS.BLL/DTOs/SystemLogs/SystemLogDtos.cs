namespace SOS.BLL.DTOs.SystemLogs;
public sealed record SystemLogItem(Guid Id, DateTime CreatedAt, string ActorName, string ActorRole, string ActionCode, string EntityType, Guid? EntityId, string Result, Guid? RequestId);
public sealed record SystemLogList(IReadOnlyList<SystemLogItem> Items, int TotalCount, int Page, int PageSize);

public sealed record RecordActivityRequest(Guid? AppUserId, Guid? StaffId, Guid RequestId, string ActionCode, string EntityType, Guid? EntityId, int StatusCode, string Method);

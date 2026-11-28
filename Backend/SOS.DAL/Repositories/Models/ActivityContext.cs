namespace SOS.DAL.Repositories.Models;
public sealed record ActivityContext(Guid? AppUserId = null, Guid? StaffId = null, Guid? RequestId = null);
public sealed record ActivityRequestData(Guid? AppUserId, Guid? StaffId, Guid RequestId, string ActionCode, string EntityType, Guid? EntityId, int StatusCode, string Method);

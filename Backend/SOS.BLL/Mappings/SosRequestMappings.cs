using SOS.BLL.DTOs.SosRequests;
using SOS.DAL.Entities;

namespace SOS.BLL.Mappings;

internal static class SosRequestMappings
{
    public static CreateSosResponse ToCreateResponse(this SosRequest entity, bool created) => new()
    {
        SosRequestId = entity.SosRequestId,
        ClientRequestId = entity.SosRequestId,
        Status = entity.Status,
        TriggeredAt = new DateTimeOffset(entity.TriggeredAt),
        Created = created
    };

    public static CloseSosResponse ToCloseResponse(this SosRequest entity) => new()
    {
        SosRequestId = entity.SosRequestId,
        Status = entity.Status,
        ClosedAt = new DateTimeOffset(entity.ClosedAt ?? DateTime.UtcNow),
        ReasonCode = entity.CloseReasonCode ?? "safe",
        ReasonDetail = entity.CloseReasonDetail
    };
}

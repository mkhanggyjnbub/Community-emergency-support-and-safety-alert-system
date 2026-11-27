namespace SOS.BLL.DTOs.Realtime;

public sealed record AccountMetricChangedDto(
    Guid EventId,
    Guid SubjectUserId,
    string ChangeType,
    Guid? ResourceId,
    DateTime OccurredAt);

public sealed record RestoreRequestChangedDto(
    Guid EventId,
    Guid RequesterUserId,
    Guid RestoreRequestId,
    string PointType,
    string Operation,
    string Status,
    DateTime OccurredAt,
    string StaffRole = "Administrator");

public sealed record CatalogChangedDto(
    Guid EventId,
    Guid ResourceId,
    Guid? BehaviorId,
    string Operation,
    string? TargetActorType,
    DateTime OccurredAt);

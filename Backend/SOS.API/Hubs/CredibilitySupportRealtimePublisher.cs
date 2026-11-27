using Microsoft.AspNetCore.SignalR;
using SOS.BLL.DTOs.Realtime;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;

namespace SOS.API.Hubs;

public sealed class CredibilitySupportRealtimePublisher(
    IHubContext<SafetyAlertHub> hubContext) : ICredibilitySupportRealtimePublisher
{
    public Task PublishCredibilityChangedAsync(
        AccountMetricChangedDto change,
        CancellationToken cancellationToken = default) =>
        SendToMetricAudienceAsync(
            change.SubjectUserId,
            CredibilityRealtimeConstants.CredibilityChangedEvent,
            change,
            cancellationToken);

    public Task PublishSupportPointsChangedAsync(
        AccountMetricChangedDto change,
        CancellationToken cancellationToken = default) =>
        SendToMetricAudienceAsync(
            change.SubjectUserId,
            CredibilityRealtimeConstants.SupportPointsChangedEvent,
            change,
            cancellationToken);

    public Task PublishSupporterLifecycleChangedAsync(
        AccountMetricChangedDto change,
        CancellationToken cancellationToken = default) =>
        SendToMetricAudienceAsync(
            change.SubjectUserId,
            CredibilityRealtimeConstants.SupporterLifecycleChangedEvent,
            change,
            cancellationToken);

    public Task PublishSupporterPerformanceChangedAsync(
        AccountMetricChangedDto change,
        CancellationToken cancellationToken = default) =>
        SendToMetricAudienceAsync(
            change.SubjectUserId,
            CredibilityRealtimeConstants.SupporterPerformanceChangedEvent,
            change,
            cancellationToken);

    public Task PublishRestoreRequestChangedAsync(
        RestoreRequestChangedDto change,
        CancellationToken cancellationToken = default) =>
        (change.StaffRole.Length == 0
            ? hubContext.Clients.Group(SafetyAlertHub.UserGroup(change.RequesterUserId))
            : hubContext.Clients.Groups(
                SafetyAlertHub.UserGroup(change.RequesterUserId),
                change.StaffRole switch
                {
                    "Dispatcher" => SafetyAlertHub.SupporterDispatchersGroup,
                    "MapModerator" => SafetyAlertHub.MapManagersGroup,
                    _ => SafetyAlertHub.AdministratorsGroup
                }))
            .SendAsync(
                CredibilityRealtimeConstants.RestoreRequestChangedEvent,
                change,
                cancellationToken);

    public Task PublishViolationCatalogChangedAsync(
        CatalogChangedDto change,
        CancellationToken cancellationToken = default) =>
        hubContext.Clients
            .Group(SafetyAlertHub.CredibilityCatalogViewersGroup)
            .SendAsync(
                CredibilityRealtimeConstants.ViolationCatalogChangedEvent,
                change,
                cancellationToken);

    public Task PublishPenaltyCatalogChangedAsync(
        CatalogChangedDto change,
        CancellationToken cancellationToken = default) =>
        hubContext.Clients
            .Group(SafetyAlertHub.CredibilityCatalogViewersGroup)
            .SendAsync(
                CredibilityRealtimeConstants.PenaltyCatalogChangedEvent,
                change,
                cancellationToken);

    private Task SendToMetricAudienceAsync<T>(
        Guid subjectUserId,
        string eventName,
        T payload,
        CancellationToken cancellationToken) =>
        hubContext.Clients
            .Groups(
                SafetyAlertHub.UserGroup(subjectUserId),
                SafetyAlertHub.AccountViewersGroup)
            .SendAsync(eventName, payload, cancellationToken);
}

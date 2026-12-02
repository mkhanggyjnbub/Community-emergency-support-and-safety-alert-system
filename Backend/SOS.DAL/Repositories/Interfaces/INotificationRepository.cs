using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface INotificationRepository : IGenericRepository<Notification>
{
    Task<IReadOnlyList<NotificationRecipient>> GetNotificationsByRecipientAsync(
        Guid actorId, bool isStaff, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetAppUserRecipientIdsAsync(
        Guid notificationId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    Task<(IReadOnlyList<NotificationRecipient> Items, int TotalCount)> SearchReceivedNotificationsAsync(
        Guid staffId, ReceivedNotificationFilter filter,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<NotificationRecipient?> GetRecipientNotificationAsync(
        Guid notificationId, Guid actorId, bool isStaff,
        CancellationToken cancellationToken = default);

    Task<CredibilityHistory?> GetPenaltyHistoryAsync(Guid violationId, Guid userId, CancellationToken cancellationToken = default)
        => Task.FromResult<CredibilityHistory?>(null);

    Task<CredibilityHistory?> GetCredibilityDeductionAsync(Guid historyId, Guid userId, CancellationToken cancellationToken = default)
        => Task.FromResult<CredibilityHistory?>(null);

    void DeleteRecipient(NotificationRecipient recipient);

    Task<IReadOnlyList<Notification>> GetCreatedNotificationsAsync(
        Guid staffId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<(IReadOnlyList<Notification> Items, int TotalCount)> SearchCreatedNotificationsAsync(
        Guid staffId, CreatedNotificationFilter filter,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<Notification?> GetCreatedNotificationAsync(
        Guid notificationId, Guid staffId, bool tracking,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<int> DeleteCreatedNotificationAsync(
        Guid notificationId, Guid staffId,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<(IReadOnlyList<Guid> AppUserIds, IReadOnlyList<Guid> StaffIds)> ResolveTargetsAsync(
        IReadOnlyCollection<string> audiences, string? provinceCode,
        string? communeCode, string? canonicalAddress,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<IReadOnlyList<Notification>> ClaimDueScheduledAsync(
        DateTime utcNow, int batchSize, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<IReadOnlyList<string>> GetActivePushTokensAsync(
        IReadOnlyCollection<Guid> appUserIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<IReadOnlyList<Guid>> GetUsersWithActivePushTokensAsync(
        IReadOnlyCollection<Guid> appUserIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

public sealed record ReceivedNotificationFilter(
    string? SearchTerm,
    bool? IsRead,
    DateTime? FromDate,
    DateTime? ToDate,
    string? SenderActor,
    int Page,
    int PageSize);

public sealed record CreatedNotificationFilter(
    string? SearchTerm,
    bool? IsScheduled,
    string? LifecycleStatus,
    string DateType,
    DateTime? FromDate,
    DateTime? ToDate,
    string? RecipientActor,
    int Page,
    int PageSize);

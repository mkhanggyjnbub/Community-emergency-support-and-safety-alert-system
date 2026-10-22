using System.Linq.Expressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.DTOs.Notifications;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using NetTopologySuite.Geometries;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SosRequestServiceTests
{
    [TestMethod]
    public async Task CloseAsync_ClosesOwnedRequestIdempotently()
    {
        var ownerUserId = Guid.NewGuid();
        var sosRequestId = Guid.NewGuid();
        var repository = new SosRequestRepositoryStub
        {
            Entity = new SosRequest
            {
                SosRequestId = sosRequestId,
                RequesterUserId = ownerUserId,
                Status = "active",
                TriggeredAt = DateTime.UtcNow.AddMinutes(-5)
            }
        };
        var service = new SosRequestService(
            repository, new UserRepositoryStub(), new NotificationServiceStub(),
            new SafetyCircleRepositoryStub());
        var closedAt = DateTimeOffset.UtcNow;

        var first = await service.CloseAsync(
            ownerUserId,
            sosRequestId,
            new CloseSosRequest { ClosedAt = closedAt });
        var repeated = await service.CloseAsync(
            ownerUserId,
            sosRequestId,
            new CloseSosRequest { ClosedAt = closedAt.AddMinutes(1) });

        Assert.AreEqual("resolved", first.Status);
        Assert.AreEqual(first.ClosedAt, repeated.ClosedAt);
        Assert.AreEqual(1, repository.SaveChangesCallCount);
    }

    [TestMethod]
    public async Task CloseAsync_RejectsAnotherOwner()
    {
        var repository = new SosRequestRepositoryStub
        {
            Entity = new SosRequest
            {
                SosRequestId = Guid.NewGuid(),
                RequesterUserId = Guid.NewGuid(),
                Status = "active",
                TriggeredAt = DateTime.UtcNow
            }
        };
        var service = new SosRequestService(
            repository, new UserRepositoryStub(), new NotificationServiceStub(),
            new SafetyCircleRepositoryStub());

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.CloseAsync(
                Guid.NewGuid(),
                repository.Entity.SosRequestId,
                new CloseSosRequest()));
    }

    [TestMethod]
    public async Task GetActiveForMapAsync_FiltersBySupporterAndSafetyCircleAudience()
    {
        var viewerId = Guid.NewGuid();
        var supporterRequest = CreateActiveRequest(notifyContacts: true);
        var circleRequest = CreateActiveRequest(notifySafetyCircle: true);
        var privateRequest = CreateActiveRequest();
        var repository = new SosRequestRepositoryStub
        {
            Entity = privateRequest,
            ActiveRequests = [supporterRequest, circleRequest, privateRequest]
        };
        var circles = new SafetyCircleRepositoryStub
        {
            ParticipantUserIds = new HashSet<Guid> { circleRequest.RequesterUserId }
        };
        var service = new SosRequestService(
            repository, new UserRepositoryStub(), new NotificationServiceStub(), circles);

        var customerVisible = await service.GetActiveForMapAsync(
            viewerId, AuthConstants.UserLoginType, "Customer");
        var supporterVisible = await service.GetActiveForMapAsync(
            viewerId, AuthConstants.UserLoginType, "Supporter");
        var dispatcherVisible = await service.GetActiveForMapAsync(
            Guid.NewGuid(), AuthConstants.StaffLoginType, "Dispatcher");

        CollectionAssert.AreEquivalent(
            new[] { circleRequest.SosRequestId },
            customerVisible.Select(item => item.SosRequestId).ToArray());
        CollectionAssert.AreEquivalent(
            new[] { supporterRequest.SosRequestId, circleRequest.SosRequestId },
            supporterVisible.Select(item => item.SosRequestId).ToArray());
        CollectionAssert.AreEquivalent(
            new[] { supporterRequest.SosRequestId },
            dispatcherVisible.Select(item => item.SosRequestId).ToArray());
    }

    [TestMethod]
    public async Task CreateAsync_ForwardsConfiguredNotificationAudiences()
    {
        var requesterId = Guid.NewGuid();
        var sosRequestId = Guid.NewGuid();
        var entity = CreateActiveRequest(notifyContacts: true);
        entity.SosRequestId = sosRequestId;
        entity.RequesterUserId = requesterId;
        entity.MessageSnapshot = "Help";
        entity.SettingsSnapshot =
            """{"notifyContacts":true,"notifySafetyCircle":false,"shortcut":"Medical"}""";
        var notifications = new NotificationServiceStub();
        var service = new SosRequestService(
            new SosRequestRepositoryStub { Entity = entity },
            new UserRepositoryStub
            {
                User = new AppUser
                {
                    AppUserId = requesterId,
                    FullName = "Requester",
                    PhoneNumber = "0901234567",
                    NotifyContacts = false,
                    NotifySafetyCircle = true
                }
            },
            notifications,
            new SafetyCircleRepositoryStub());

        await service.CreateAsync(
            requesterId,
            new CreateSosRequest
            {
                ClientRequestId = sosRequestId,
                MessageSnapshot = "Help",
                Latitude = 10.77,
                Longitude = 106.7,
                DangerLevel = "high"
            });

        Assert.AreEqual(1, notifications.SosNotificationCount);
        Assert.IsTrue(notifications.NotifySupportersAndDispatchers);
        Assert.IsFalse(notifications.NotifySafetyCircle);
        Assert.AreEqual(sosRequestId, notifications.SosRequestId);
        Assert.AreEqual("Requester", notifications.RequesterName);
        Assert.AreEqual("0901234567", notifications.RequesterPhoneNumber);
        Assert.AreEqual("Help", notifications.SosContent);
    }

    private static SosRequest CreateActiveRequest(
        bool notifyContacts = false,
        bool notifySafetyCircle = false)
    {
        var requesterId = Guid.NewGuid();
        return new SosRequest
        {
            SosRequestId = Guid.NewGuid(),
            RequesterUserId = requesterId,
            RequesterUser = new AppUser
            {
                AppUserId = requesterId,
                FullName = "Requester",
                NotifyContacts = notifyContacts,
                NotifySafetyCircle = notifySafetyCircle
            },
            SettingsSnapshot = $$"""{"notifyContacts":{{notifyContacts.ToString().ToLowerInvariant()}},"notifySafetyCircle":{{notifySafetyCircle.ToString().ToLowerInvariant()}}}""",
            Location = new Point(106.7, 10.77) { SRID = 4326 },
            LocationCapturedAt = DateTime.UtcNow,
            DangerLevel = "high",
            Status = "active",
            TriggeredAt = DateTime.UtcNow
        };
    }

    private sealed class SosRequestRepositoryStub
        : GenericRepositoryStub<SosRequest>, ISosRequestRepository
    {
        public required SosRequest Entity { get; init; }
        public IReadOnlyList<SosRequest> ActiveRequests { get; init; } = [];
        public int SaveChangesCallCount { get; private set; }

        public Task<SosRequest?> GetByRequestIdAsync(
            Guid sosRequestId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<SosRequest?>(Entity);

        public Task<IReadOnlyList<SosRequest>> GetActiveAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(ActiveRequests);

        public Task<SosRequest?> GetForUpdateAsync(
            Guid sosRequestId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Entity.SosRequestId == sosRequestId ? Entity : null);

        public Task<(SosRequest Entity, bool Created)> AddIdempotentAsync(
            SosRequest entity,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((entity, true));

        public override Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }
    }

    private sealed class SafetyCircleRepositoryStub
        : GenericRepositoryStub<SafetyCircleMember>, ISafetyCircleRepository
    {
        public IReadOnlySet<Guid> ParticipantUserIds { get; init; } = new HashSet<Guid>();

        public Task<IReadOnlySet<Guid>> GetAcceptedParticipantUserIdsAsync(
            Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(ParticipantUserIds);

        public Task<SafetyCircle?> GetOverviewByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircle?>(null);
        public Task<SafetyCircle?> GetOrCreateOverviewByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircle?>(null);
        public Task<IReadOnlyList<SafetyCircleMember>> GetMembershipsByUserAsync(Guid memberUserId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SafetyCircleMember>>([]);
        public Task<IReadOnlyList<SafetyCircleMember>> GetMembersByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SafetyCircleMember>>([]);
        public Task<SafetyCircleMember?> GetMemberAsync(Guid ownerUserId, Guid memberId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<AppUser?> GetActiveUserByConnectionCodeAsync(string connectionCode, CancellationToken cancellationToken = default) => Task.FromResult<AppUser?>(null);
        public Task<ISafetyCircleJoinTransaction?> BeginJoinRequestAsync(Guid circleId, CancellationToken cancellationToken = default) => Task.FromResult<ISafetyCircleJoinTransaction?>(null);
        public Task SaveJoinRequestAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<SafetyCircleMember?> GetMemberByCircleAndUserAsync(Guid circleId, Guid memberUserId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<SafetyCircle?> GetCircleWithParticipantsAsync(Guid circleId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircle?>(null);
        public Task<SafetyCircleMember?> GetPendingRequestAsync(Guid ownerUserId, Guid memberId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
    }

    private sealed class UserRepositoryStub
        : GenericRepositoryStub<AppUser>, IUserRepository
    {
        public AppUser? User { get; init; }

        public override Task<AppUser?> GetByIdAsync(
            object[] keyValues,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(User);

        public Task<IReadOnlyList<AppUser>> GetUsersAsync(string? role, string? status, string? search, bool? ekyc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<AppUser>>([]);
        public IQueryable<AppUser> GetUsersQuery() => Array.Empty<AppUser>().AsQueryable();
        public Task<AppUser?> GetDetailByCodeAsync(string code, CancellationToken cancellationToken = default) => Task.FromResult<AppUser?>(null);
    }

    private sealed class NotificationServiceStub : INotificationService
    {
        public int SosNotificationCount { get; private set; }
        public Guid SosRequestId { get; private set; }
        public string? RequesterName { get; private set; }
        public string? RequesterPhoneNumber { get; private set; }
        public string? SosContent { get; private set; }
        public bool NotifySupportersAndDispatchers { get; private set; }
        public bool NotifySafetyCircle { get; private set; }

        public Task<IReadOnlyList<NotificationResponse>> GetUserNotificationsAsync(
            Guid actorId, string loginType, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<NotificationResponse>>([]);

        public Task<NotificationDetailResponse?> GetNotificationDetailAsync(
            Guid notificationId, Guid actorId, string loginType,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<NotificationDetailResponse?>(null);

        public Task<NotificationResponse> QueueSafetyCircleRequestAsync(
            Guid requesterId, Guid ownerUserId, Guid circleMemberId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<NotificationResponse> QueueSafetyCircleRequestResultAsync(
            Guid ownerUserId, Guid requesterId, Guid circleMemberId, bool approved,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task PublishSafetyCircleRequestAsync(
            Guid recipientUserId, NotificationResponse notification,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task NotifySosAsync(
            Guid requesterId, string requesterName, string? requesterPhoneNumber,
            string sosContent, Guid sosRequestId,
            bool notifySupportersAndDispatchers, bool notifySafetyCircle,
            CancellationToken cancellationToken = default)
        {
            SosNotificationCount++;
            SosRequestId = sosRequestId;
            RequesterName = requesterName;
            RequesterPhoneNumber = requesterPhoneNumber;
            SosContent = sosContent;
            NotifySupportersAndDispatchers = notifySupportersAndDispatchers;
            NotifySafetyCircle = notifySafetyCircle;
            return Task.CompletedTask;
        }
    }

    private abstract class GenericRepositoryStub<TEntity>
        : IGenericRepository<TEntity> where TEntity : class
    {
        public Task<(IReadOnlyList<TEntity> Items, int TotalCount)> GetPageAsync(
            Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, object>> orderBy,
            int page, int pageSize, CancellationToken cancellationToken = default,
            params Expression<Func<TEntity, object>>[] includes) => throw new NotSupportedException();

        public virtual Task<TEntity?> GetByIdAsync(
            object[] keyValues,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<TEntity?>(null);

        public Task<IReadOnlyList<TEntity>> GetAllAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TEntity>>([]);

        public Task<TEntity?> FirstOrDefaultAsync(
            Expression<Func<TEntity, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<TEntity?>(null);

        public Task<bool> ExistsAsync(
            Expression<Func<TEntity, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<int> CountAsync(
            Expression<Func<TEntity, bool>>? predicate = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task AddAsync(
            TEntity entity,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AddRangeAsync(
            IEnumerable<TEntity> entities,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public void Update(TEntity entity) { }

        public void Delete(TEntity entity) { }

        public void DeleteRange(IEnumerable<TEntity> entities) { }

        public virtual Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(0);
    }
}

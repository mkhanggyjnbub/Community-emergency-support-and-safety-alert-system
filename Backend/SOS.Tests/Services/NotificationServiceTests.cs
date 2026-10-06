using System.Linq.Expressions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Contracts.Notifications;

namespace SOS.Tests.Services;

[TestClass]
public sealed class NotificationServiceTests
{
    [TestMethod]
    public async Task List_UsesAuthenticatedRecipientAndDoesNotMarkRead()
    {
        var actorId = Guid.NewGuid();
        var notification = MakeNotification();
        var repository = new NotificationRepositoryStub
        {
            Recipient = new NotificationRecipient
            {
                NotificationId = notification.NotificationId,
                AppUserId = actorId,
                Notification = notification
            }
        };
        var service = CreateService(repository);

        var result = await service.GetUserNotificationsAsync(actorId, AuthConstants.UserLoginType);

        Assert.AreEqual(actorId, repository.LastActorId);
        Assert.IsFalse(repository.LastIsStaff);
        Assert.HasCount(1, result);
        Assert.IsFalse(result[0].IsRead);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    public async Task List_UsesStaffRecipientForStaffSession()
    {
        var staffId = Guid.NewGuid();
        var notification = MakeNotification();
        var repository = new NotificationRepositoryStub
        {
            Recipient = new NotificationRecipient
            {
                NotificationId = notification.NotificationId,
                StaffId = staffId,
                Notification = notification
            }
        };
        var service = CreateService(repository);

        var result = await service.GetUserNotificationsAsync(staffId, AuthConstants.StaffLoginType);

        Assert.IsTrue(repository.LastIsStaff);
        Assert.HasCount(1, result);
    }

    [TestMethod]
    public async Task Detail_OnlyMarksTheMatchedRecipientRead()
    {
        var actorId = Guid.NewGuid();
        var notification = MakeNotification();
        var repository = new NotificationRepositoryStub
        {
            Recipient = new NotificationRecipient
            {
                NotificationId = notification.NotificationId,
                AppUserId = actorId,
                Notification = notification
            }
        };
        var service = CreateService(repository);

        var denied = await service.GetNotificationDetailAsync(
            notification.NotificationId, Guid.NewGuid(), AuthConstants.UserLoginType);
        var allowed = await service.GetNotificationDetailAsync(
            notification.NotificationId, actorId, AuthConstants.UserLoginType);
        var repeated = await service.GetNotificationDetailAsync(
            notification.NotificationId, actorId, AuthConstants.UserLoginType);

        Assert.IsNull(denied);
        Assert.IsNotNull(allowed);
        Assert.IsTrue(allowed.IsRead);
        Assert.IsNotNull(repository.Recipient!.ReadAt);
        Assert.AreEqual(1, repository.SaveCount);
        Assert.AreEqual(allowed.ReadAt, repeated?.ReadAt);
        Assert.AreEqual("Full content", notification.Content);
    }

    [TestMethod]
    public async Task QueueSafetyCircleRequest_StagesOneNotificationForOwner()
    {
        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub();
        var service = CreateService(repository);

        var response = await service.QueueSafetyCircleRequestAsync(
            Guid.NewGuid(), ownerId, memberId);

        Assert.IsNotNull(repository.Added);
        Assert.AreEqual(NotificationConstants.SafetyCircleRequestType, repository.Added.NotificationType);
        Assert.AreEqual(memberId, repository.Added.TargetId);
        Assert.HasCount(1, repository.Added.NotificationRecipients);
        Assert.AreEqual(ownerId, repository.Added.NotificationRecipients.Single().AppUserId);
        Assert.AreEqual(repository.Added.NotificationId,
            repository.Added.NotificationRecipients.Single().NotificationId);
        Assert.AreEqual(0, repository.SaveCount);
        Assert.AreEqual(repository.Added.NotificationId, response.NotificationId);
    }

    [TestMethod]
    public async Task SafetyCircleRequest_PublishesOnlyAfterSave()
    {
        var circleRepository = new SafetyCircleRepositoryStub();
        var notificationRepository = new NotificationRepositoryStub();
        var publisher = new RealtimePublisherStub(() => Assert.IsTrue(circleRepository.Saved));
        var notificationService = new NotificationService(
            notificationRepository, publisher, NullLogger<NotificationService>.Instance);
        var service = new SafetyCircleService(
            circleRepository, notificationService);

        await service.RequestToJoinAsync(Guid.NewGuid(), "OWNER");

        Assert.IsTrue(circleRepository.Saved);
        Assert.IsNotNull(notificationRepository.Added);
        Assert.IsTrue(publisher.Published);
    }

    [TestMethod]
    public async Task SafetyCircleRequest_WhenSaveFails_DoesNotPublish()
    {
        var circleRepository = new SafetyCircleRepositoryStub { FailSave = true };
        var notificationRepository = new NotificationRepositoryStub();
        var publisher = new RealtimePublisherStub();
        var notificationService = new NotificationService(
            notificationRepository, publisher, NullLogger<NotificationService>.Instance);
        var service = new SafetyCircleService(
            circleRepository, notificationService);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => service.RequestToJoinAsync(Guid.NewGuid(), "OWNER"));

        Assert.IsNotNull(notificationRepository.Added);
        Assert.IsFalse(publisher.Published);
    }

    [TestMethod]
    public async Task Overview_MapsSupporterOwnedCircle()
    {
        var supporterId = Guid.NewGuid();
        var circleRepository = new SafetyCircleRepositoryStub
        {
            Overview = new SafetyCircle
            {
                CircleId = Guid.NewGuid(),
                OwnerUserId = supporterId,
                CircleName = "My Safety Circle",
                OwnerUser = new AppUser
                {
                    AppUserId = supporterId,
                    UserType = "Supporter",
                    FullName = "Supporter",
                    ConnectionCode = "SUPPORTER"
                }
            }
        };
        var service = new SafetyCircleService(circleRepository,
            CreateService(new NotificationRepositoryStub()));

        var result = await service.GetOverviewAsync(supporterId);

        Assert.IsNotNull(result);
        Assert.AreEqual(supporterId, circleRepository.LastOverviewOwnerId);
        Assert.AreEqual("Supporter", result.Owner.UserType);
        Assert.AreEqual("My Safety Circle", result.CircleName);
        Assert.HasCount(0, result.Members);
    }

    [TestMethod]
    public async Task Memberships_ShowAcceptedMembersButKeepPendingCirclePrivate()
    {
        var userId = Guid.NewGuid();
        var acceptedCircle = new SafetyCircle
        {
            CircleId = Guid.NewGuid(),
            CircleName = "Neighbors",
            OwnerUser = new AppUser { FullName = "Owner A" }
        };
        acceptedCircle.SafetyCircleMembers.Add(new SafetyCircleMember
        {
            MemberUserId = userId,
            Status = "accepted",
            MemberUser = new AppUser { FullName = "Current user" }
        });
        acceptedCircle.SafetyCircleMembers.Add(new SafetyCircleMember
        {
            MemberUserId = Guid.NewGuid(),
            Status = "invited",
            MemberUser = new AppUser { FullName = "Pending user" }
        });
        var pendingCircle = new SafetyCircle
        {
            CircleId = Guid.NewGuid(),
            CircleName = "Family",
            OwnerUser = new AppUser { FullName = "Owner B" }
        };
        pendingCircle.SafetyCircleMembers.Add(new SafetyCircleMember
        {
            MemberUserId = Guid.NewGuid(),
            Status = "accepted",
            MemberUser = new AppUser { FullName = "Existing member" }
        });
        var repository = new SafetyCircleRepositoryStub
        {
            Memberships =
            [
                new SafetyCircleMember
                {
                    MemberUserId = userId,
                    CircleId = acceptedCircle.CircleId,
                    Status = "accepted",
                    Circle = acceptedCircle
                },
                new SafetyCircleMember
                {
                    MemberUserId = userId,
                    CircleId = pendingCircle.CircleId,
                    Status = "invited",
                    Circle = pendingCircle
                }
            ]
        };
        var service = new SafetyCircleService(repository,
            CreateService(new NotificationRepositoryStub()));

        var result = await service.GetMembershipsAsync(userId);

        Assert.AreEqual(userId, repository.LastMembershipUserId);
        Assert.HasCount(2, result);
        Assert.AreEqual("accepted", result[0].Status);
        Assert.HasCount(1, result[0].Members);
        Assert.AreEqual("Current user", result[0].Members[0].FullName);
        Assert.AreEqual("invited", result[1].Status);
        Assert.HasCount(0, result[1].Members);
    }

    [TestMethod]
    public async Task Memberships_RejectEmptyUserId()
    {
        var service = new SafetyCircleService(new SafetyCircleRepositoryStub(),
            CreateService(new NotificationRepositoryStub()));

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.GetMembershipsAsync(Guid.Empty));
    }

    private static NotificationService CreateService(NotificationRepositoryStub repository) =>
        new(repository, new RealtimePublisherStub(), NullLogger<NotificationService>.Instance);

    private static Notification MakeNotification() => new()
    {
        NotificationId = Guid.NewGuid(),
        NotificationType = "test",
        Title = "Test",
        Content = "Full content",
        CreatedAt = DateTime.UtcNow
    };

    private sealed class RealtimePublisherStub(Action? onPublish = null) : INotificationRealtimePublisher
    {
        public bool Published { get; private set; }

        public Task PublishToUserAsync(
            Guid recipientUserId, NotificationResponse notification,
            CancellationToken cancellationToken = default)
        {
            onPublish?.Invoke();
            Published = true;
            return Task.CompletedTask;
        }
    }

    private sealed class SafetyCircleRepositoryStub : ISafetyCircleRepository
    {
        public Task<SafetyCircle?> GetCircleWithParticipantsAsync(Guid circleId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircle?>(null);
        public bool FailSave { get; init; }
        public bool Saved { get; private set; }
        public SafetyCircle? Overview { get; init; }
        public Guid LastOverviewOwnerId { get; private set; }
        public IReadOnlyList<SafetyCircleMember> Memberships { get; init; } = [];
        public Guid LastMembershipUserId { get; private set; }

        public Task<AppUser?> GetActiveUserByConnectionCodeAsync(
            string connectionCode, CancellationToken cancellationToken = default) =>
            Task.FromResult<AppUser?>(new AppUser
            {
                AppUserId = Overview?.OwnerUserId ?? Guid.NewGuid(),
                ConnectionCode = connectionCode, Status = "active"
            });

        public Task<SafetyCircleMember?> GetMemberByCircleAndUserAsync(
            Guid circleId, Guid memberUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<SafetyCircleMember?>(null);

        public Task<ISafetyCircleJoinTransaction?> BeginJoinRequestAsync(
            Guid circleId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ISafetyCircleJoinTransaction?>(new JoinTransactionStub());

        public async Task SaveJoinRequestAsync(CancellationToken cancellationToken = default) =>
            await SaveChangesAsync(cancellationToken);

        public Task AddAsync(SafetyCircleMember entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (FailSave) throw new InvalidOperationException("database unavailable");
            Saved = true;
            return Task.FromResult(1);
        }

        public Task<SafetyCircle?> GetOverviewByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircle?>(null);
        public Task<SafetyCircle?> GetCircleWithParticipantsAsync(Guid circleId, CancellationToken cancellationToken = default) =>
            Task.FromResult<SafetyCircle?>(null);
        public Task<SafetyCircle?> GetOrCreateOverviewByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default)
        {
            LastOverviewOwnerId = ownerUserId;
            return Task.FromResult<SafetyCircle?>(Overview ?? new SafetyCircle
            {
                CircleId = Guid.NewGuid(), OwnerUserId = ownerUserId, CircleName = "Family",
                OwnerUser = new AppUser { AppUserId = ownerUserId, FullName = "Owner", ConnectionCode = "OWNER" }
            });
        }
        public Task<IReadOnlyList<SafetyCircleMember>> GetMembershipsByUserAsync(Guid memberUserId, CancellationToken cancellationToken = default)
        {
            LastMembershipUserId = memberUserId;
            return Task.FromResult(Memberships);
        }
        public Task<IReadOnlyList<SafetyCircleMember>> GetMembersByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SafetyCircleMember>>([]);
        public Task<SafetyCircleMember?> GetMemberAsync(Guid ownerUserId, Guid memberId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<SafetyCircleMember?> GetPendingRequestAsync(Guid ownerUserId, Guid memberId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<SafetyCircleMember?> GetByIdAsync(object[] keyValues, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<IReadOnlyList<SafetyCircleMember>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SafetyCircleMember>>([]);
        public Task<SafetyCircleMember?> FirstOrDefaultAsync(Expression<Func<SafetyCircleMember, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<bool> ExistsAsync(Expression<Func<SafetyCircleMember, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<int> CountAsync(Expression<Func<SafetyCircleMember, bool>>? predicate = null, CancellationToken cancellationToken = default) => Task.FromResult(0);
        public Task AddRangeAsync(IEnumerable<SafetyCircleMember> entities, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(SafetyCircleMember entity) { }
        public void Delete(SafetyCircleMember entity) { }
        public void DeleteRange(IEnumerable<SafetyCircleMember> entities) { }
    }

    private sealed class JoinTransactionStub : ISafetyCircleJoinTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class NotificationRepositoryStub : INotificationRepository
    {
        public NotificationRecipient? Recipient { get; init; }
        public Notification? Added { get; private set; }
        public Guid LastActorId { get; private set; }
        public bool LastIsStaff { get; private set; }
        public int SaveCount { get; private set; }

        public Task<IReadOnlyList<NotificationRecipient>> GetNotificationsByRecipientAsync(
            Guid actorId, bool isStaff, CancellationToken cancellationToken = default)
        {
            LastActorId = actorId;
            LastIsStaff = isStaff;
            return Task.FromResult<IReadOnlyList<NotificationRecipient>>(
                Recipient is not null &&
                (isStaff ? Recipient.StaffId == actorId : Recipient.AppUserId == actorId)
                    ? [Recipient] : []);
        }

        public Task<NotificationRecipient?> GetRecipientNotificationAsync(
            Guid notificationId, Guid actorId, bool isStaff,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Recipient?.NotificationId == notificationId &&
                (isStaff ? Recipient.StaffId == actorId : Recipient.AppUserId == actorId)
                ? Recipient : null);

        public Task AddAsync(Notification entity, CancellationToken cancellationToken = default)
        {
            Added = entity;
            return Task.CompletedTask;
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }

        public Task<Notification?> GetByIdAsync(object[] keyValues, CancellationToken cancellationToken = default) => Task.FromResult<Notification?>(null);
        public Task<IReadOnlyList<Notification>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Notification>>([]);
        public Task<Notification?> FirstOrDefaultAsync(Expression<Func<Notification, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult<Notification?>(null);
        public Task<bool> ExistsAsync(Expression<Func<Notification, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<int> CountAsync(Expression<Func<Notification, bool>>? predicate = null, CancellationToken cancellationToken = default) => Task.FromResult(0);
        public Task AddRangeAsync(IEnumerable<Notification> entities, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(Notification entity) { }
        public void Delete(Notification entity) { }
        public void DeleteRange(IEnumerable<Notification> entities) { }
    }
}

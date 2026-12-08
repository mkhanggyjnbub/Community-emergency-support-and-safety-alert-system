using System.Linq.Expressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.BLL.DTOs.Notifications;

namespace SOS.Tests.Services;

[TestClass]
public sealed class NotificationServiceTests
{
    [TestMethod]
    public async Task RescueAccepted_PushesCustomerOnlyAfterNotificationIsSaved()
    {
        var requesterId = Guid.NewGuid();
        var sosId = Guid.NewGuid();
        var rescueId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub { PushTokens = ["customer-token"] };
        var push = new Mock<INotificationPushSender>();
        push.Setup(sender => sender.SendEmergencyAsync(
                It.IsAny<IReadOnlyCollection<string>>(), rescueId,
                It.IsAny<string>(), It.IsAny<string>(), "Supporter", "Supporter",
                It.IsAny<DateTime>(), NotificationConstants.RescueAcceptedType,
                It.IsAny<CancellationToken>(), NotificationConstants.SosRequestTarget, sosId))
            .Callback(() => Assert.AreEqual(1, repository.SaveCount))
            .ReturnsAsync(new PushSendResult(1, 0, null));
        var service = new NotificationService(repository, new SafetyCircleRepositoryStub(),
            new UserRepositoryStub(), new StaffRepositoryStub(), new RealtimePublisherStub(),
            NullLogger<NotificationService>.Instance, pushSender: push.Object);

        await service.QueueRescueAcceptedAsync(requesterId, Guid.NewGuid(),
            "Supporter", sosId, rescueId);

        Assert.AreEqual(requesterId, repository.Added!.NotificationRecipients.Single().AppUserId);
        push.VerifyAll();
    }

    [TestMethod]
    public async Task RescueAccepted_SaveFailure_DoesNotPush()
    {
        var repository = new NotificationRepositoryStub
        {
            PushTokens = ["customer-token"], SaveFailure = new InvalidOperationException("save failed")
        };
        var push = new Mock<INotificationPushSender>();
        var service = new NotificationService(repository, new SafetyCircleRepositoryStub(),
            new UserRepositoryStub(), new StaffRepositoryStub(), new RealtimePublisherStub(),
            NullLogger<NotificationService>.Instance, pushSender: push.Object);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.QueueRescueAcceptedAsync(Guid.NewGuid(), Guid.NewGuid(),
                "Supporter", Guid.NewGuid(), Guid.NewGuid()));

        push.Verify(sender => sender.SendEmergencyAsync(
            It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<Guid>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<DateTime>(), It.IsAny<string>(), It.IsAny<CancellationToken>(),
            It.IsAny<string>(), It.IsAny<Guid?>()), Times.Never);
    }
    [TestMethod]
    [TestCategory("UT043-01")]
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
    [TestCategory("UT043-02")]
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
    [TestCategory("UT043-03")]
    public async Task GetUserNotificationsAsync_WithUnsupportedLoginType_RejectsRequest()
    {
        var repository = new NotificationRepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository).GetUserNotificationsAsync(Guid.NewGuid(), "UNKNOWN"));

        Assert.AreEqual(0, repository.ListLookupCount);
    }

    [TestMethod]
    [TestCategory("UT043-04")]
    public async Task GetUserNotificationsAsync_WithEmptyActorId_RejectsBeforeLookup()
    {
        var repository = new NotificationRepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository).GetUserNotificationsAsync(
                Guid.Empty, AuthConstants.UserLoginType));

        Assert.AreEqual(0, repository.ListLookupCount);
    }

    [TestMethod]
    [TestCategory("UT044-01")]
    public async Task Detail_OnlyMarksTheMatchedRecipientRead()
    {
        var actorId = Guid.NewGuid();
        var senderActorId = Guid.NewGuid();
        const string senderActorCode = "DEMO-SUPPORTER-001";
        var notification = MakeNotification();
        notification.CreatedByAppUserId = senderActorId;
        notification.CreatedByAppUser = new AppUser
        {
            AppUserId = senderActorId,
            ConnectionCode = senderActorCode,
            UserType = "Supporter",
            Email = "supporter@example.com",
            FullName = "Demo Supporter",
            Status = "active",
            ContentTemplate = string.Empty
        };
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
        Assert.AreEqual(senderActorId, allowed.SenderActorId);
        Assert.AreEqual(senderActorCode, allowed.SenderActorCode);
        Assert.AreEqual("Full content", notification.Content);
    }

    [TestMethod]
    [TestCategory("UT044-02")]
    public async Task GetNotificationDetailAsync_WhenNotificationDoesNotExist_ReturnsNullWithoutSaving()
    {
        var repository = new NotificationRepositoryStub();

        var result = await CreateService(repository).GetNotificationDetailAsync(
            Guid.NewGuid(), Guid.NewGuid(), AuthConstants.UserLoginType);

        Assert.IsNull(result);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT044-03")]
    public async Task GetNotificationDetailAsync_WithEmptyNotificationId_RejectsBeforeLookup()
    {
        var repository = new NotificationRepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository).GetNotificationDetailAsync(
                Guid.Empty, Guid.NewGuid(), AuthConstants.UserLoginType));

        Assert.AreEqual(0, repository.DetailLookupCount);
    }

    [TestMethod]
    [TestCategory("UT044-04")]
    public async Task GetNotificationDetailAsync_ForDifferentRecipient_ReturnsNullWithoutSaving()
    {
        var notification = MakeNotification();
        var repository = new NotificationRepositoryStub
        {
            Recipient = new NotificationRecipient
            {
                NotificationId = notification.NotificationId,
                AppUserId = Guid.NewGuid(),
                Notification = notification
            }
        };

        var result = await CreateService(repository).GetNotificationDetailAsync(
            notification.NotificationId, Guid.NewGuid(), AuthConstants.UserLoginType);

        Assert.IsNull(result);
        Assert.IsNull(repository.Recipient.ReadAt);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    public async Task DeleteNotificationAsync_ForAppUser_HardDeletesOwnedRecipient()
    {
        var actorId = Guid.NewGuid();
        var notification = MakeNotification();
        var recipient = new NotificationRecipient
        {
            NotificationId = notification.NotificationId,
            AppUserId = actorId,
            Notification = notification
        };
        var repository = new NotificationRepositoryStub { Recipient = recipient };

        await CreateService(repository).DeleteNotificationAsync(
            notification.NotificationId, actorId, AuthConstants.UserLoginType);

        Assert.AreSame(recipient, repository.DeletedRecipient);
        Assert.IsFalse(recipient.IsHidden);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    public async Task DeleteNotificationAsync_ForStaff_SoftDeletesOwnedRecipient()
    {
        var staffId = Guid.NewGuid();
        var notification = MakeNotification();
        var recipient = new NotificationRecipient
        {
            NotificationId = notification.NotificationId,
            StaffId = staffId,
            Notification = notification
        };
        var repository = new NotificationRepositoryStub { Recipient = recipient };

        await CreateService(repository).DeleteNotificationAsync(
            notification.NotificationId, staffId, AuthConstants.StaffLoginType);

        Assert.IsNull(repository.DeletedRecipient);
        Assert.IsTrue(recipient.IsHidden);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    [DataRow(NotificationConstants.SentStatus)]
    [DataRow(NotificationConstants.FailedStatus)]
    [DataRow(NotificationConstants.ScheduledStatus)]
    public async Task DeleteCreatedNotificationAsync_ForStaff_HidesOwnedNotification(string status)
    {
        var notification = MakeNotification();
        notification.LifecycleStatus = status;
        var service = CreateServiceForManagedDeletion(notification);

        await service.DeleteCreatedNotificationAsync(notification.NotificationId, notification.CreatedByStaffId!.Value);

        Assert.IsTrue(notification.IsHiddenByCreator);
        Assert.AreEqual(status, notification.LifecycleStatus);
    }

    [TestMethod]
    public async Task DeleteCreatedNotificationAsync_WhenDeliveryStarted_ReportsConflict()
    {
        var notification = MakeNotification();
        notification.LifecycleStatus = NotificationConstants.ProcessingStatus;
        var service = CreateServiceForManagedDeletion(notification);

        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.DeleteCreatedNotificationAsync(
            notification.NotificationId, notification.CreatedByStaffId!.Value));

        Assert.IsFalse(notification.IsHiddenByCreator);
    }

    private static NotificationService CreateServiceForManagedDeletion(Notification notification)
    {
        var staffId = Guid.NewGuid();
        notification.CreatedByStaffId = staffId;
        notification.NotificationType = NotificationConstants.NormalType;
        var repository = new NotificationRepositoryStub();
        repository.AddedEntities.Add(notification);
        return new NotificationService(
            repository, new SafetyCircleRepositoryStub(), new UserRepositoryStub(),
            new StaffRepositoryStub
            {
                Staff =
                [
                    new Staff
                    {
                        StaffId = staffId,
                        Position = "Administrator",
                        Status = "active",
                        FullName = "Admin"
                    }
                ]
            },
            new RealtimePublisherStub(), NullLogger<NotificationService>.Instance);
    }

    [TestMethod]
    public async Task CreateManagedNotificationAsync_WhenScheduled_PersistsRecipientSnapshot()
    {
        var now = new DateTimeOffset(2026, 11, 3, 5, 0, 0, TimeSpan.Zero);
        var staffId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub
        {
            TargetAppUserIds = [recipientId]
        };
        var publisher = new RealtimePublisherStub();
        var service = new NotificationService(
            repository, new SafetyCircleRepositoryStub(), new UserRepositoryStub(),
            new StaffRepositoryStub
            {
                Staff =
                [
                    new Staff
                    {
                        StaffId = staffId,
                        Position = "Administrator",
                        Status = "active",
                        FullName = "Admin"
                    }
                ]
            },
            publisher, NullLogger<NotificationService>.Instance,
            timeProvider: new FixedTimeProvider(now));

        var result = await service.CreateManagedNotificationAsync(staffId, new CreateNotificationRequest
        {
            Title = "Scheduled notice",
            Content = "Scheduled content",
            TargetAudiences = ["customer"],
            RecipientScope = "all",
            ScheduledAt = now.AddMinutes(5).UtcDateTime
        });

        Assert.IsNotNull(repository.Added);
        Assert.AreEqual(NotificationConstants.ScheduledStatus, result.LifecycleStatus);
        Assert.AreEqual(1, result.RecipientCount);
        Assert.AreEqual(recipientId, repository.Added.NotificationRecipients.Single().AppUserId);
        Assert.AreEqual(1, repository.SaveCount);
        Assert.HasCount(0, publisher.UserPublishAttempts);
    }

    [TestMethod]
    public async Task CreateManagedNotificationAsync_PushesNormalNoticeToUser()
    {
        var creatorId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub
        {
            TargetAppUserIds = [userId],
            PushTokens = ["user-token"]
        };
        var push = new Mock<INotificationPushSender>();
        push.Setup(sender => sender.SendEmergencyAsync(
                It.Is<IReadOnlyCollection<string>>(tokens => tokens.Contains("user-token")),
                It.IsAny<Guid>(), "Notice", "Notice body", "Administrator", "Administrator",
                It.IsAny<DateTime>(), NotificationConstants.NormalType,
                It.IsAny<CancellationToken>(), null, null))
            .Callback(() => Assert.IsTrue(repository.SaveCount > 0))
            .ReturnsAsync(new PushSendResult(1, 0, null));
        var service = new NotificationService(repository, new SafetyCircleRepositoryStub(),
            new UserRepositoryStub(), new StaffRepositoryStub
            {
                Staff = [new Staff
                {
                    StaffId = creatorId, Position = "Administrator", Status = "active",
                    FullName = "Administrator"
                }]
            }, new RealtimePublisherStub(), NullLogger<NotificationService>.Instance,
            pushSender: push.Object);

        await service.CreateManagedNotificationAsync(creatorId, new CreateNotificationRequest
        {
            Title = "Notice", Content = "Notice body",
            TargetAudiences = ["customer"], RecipientScope = "all"
        });

        push.VerifyAll();
    }

    [TestMethod]
    [TestCategory("BR200-01")]
    [DataRow(-1, false)]
    [DataRow(0, false)]
    [DataRow(1, true)]
    public async Task CreateManagedNotificationAsync_ScheduleMustBeStrictlyFuture(
        int ticksFromNow, bool accepted)
    {
        var now = new DateTimeOffset(2026, 11, 3, 5, 0, 0, TimeSpan.Zero);
        var staffId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub { TargetAppUserIds = [Guid.NewGuid()] };
        var service = new NotificationService(
            repository, new SafetyCircleRepositoryStub(), new UserRepositoryStub(),
            new StaffRepositoryStub
            {
                Staff =
                [
                    new Staff
                    {
                        StaffId = staffId, Position = "Administrator",
                        Status = "active", FullName = "Admin"
                    }
                ]
            },
            new RealtimePublisherStub(), NullLogger<NotificationService>.Instance,
            timeProvider: new FixedTimeProvider(now));
        var request = new CreateNotificationRequest
        {
            Title = "Scheduled notice", Content = "Scheduled content",
            TargetAudiences = ["customer"], RecipientScope = "all",
            ScheduledAt = now.AddTicks(ticksFromNow).UtcDateTime
        };

        if (accepted)
        {
            var result = await service.CreateManagedNotificationAsync(staffId, request);
            Assert.AreEqual(NotificationConstants.ScheduledStatus, result.LifecycleStatus);
            Assert.IsNotNull(repository.Added);
            Assert.AreEqual(request.ScheduledAt, repository.Added.ScheduledAt);
            Assert.AreEqual(1, repository.SaveCount);
        }
        else
        {
            var error = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
                service.CreateManagedNotificationAsync(staffId, request));
            CollectionAssert.Contains(error.Errors.ToArray(), "ScheduledAt must be in the future.");
            Assert.IsNull(repository.Added);
            Assert.AreEqual(0, repository.SaveCount);
        }
    }

    [TestMethod]
    public async Task ProcessDueScheduledNotificationsAsync_WithSnapshottedRecipient_SendsAndCompletes()
    {
        var recipientId = Guid.NewGuid();
        var notification = new Notification
        {
            NotificationId = Guid.NewGuid(),
            NotificationType = NotificationConstants.NormalType,
            Title = "Scheduled notice",
            Content = "Scheduled content",
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            LifecycleStatus = NotificationConstants.ProcessingStatus,
            TargetAudiences = ["customer"],
            RecipientScope = "all",
            DeliveryAttempts = 1
        };
        notification.NotificationRecipients.Add(new NotificationRecipient
        {
            RecipientId = Guid.NewGuid(),
            NotificationId = notification.NotificationId,
            AppUserId = recipientId,
            DeliveryStatus = NotificationConstants.PendingDeliveryStatus
        });
        var repository = new NotificationRepositoryStub { ClaimedNotifications = [notification] };
        var publisher = new RealtimePublisherStub();
        var service = new NotificationService(
            repository, new SafetyCircleRepositoryStub(), new UserRepositoryStub(),
            new StaffRepositoryStub(), publisher, NullLogger<NotificationService>.Instance);

        await service.ProcessDueScheduledNotificationsAsync();

        Assert.AreEqual(NotificationConstants.SentStatus, notification.LifecycleStatus);
        Assert.IsNotNull(notification.SentAt);
        Assert.AreEqual(NotificationConstants.DispatchedDeliveryStatus,
            notification.NotificationRecipients.Single().DeliveryStatus);
        CollectionAssert.Contains(publisher.PublishedRecipientIds, recipientId);
    }

    [TestMethod]
    public async Task ProcessPolicyChangeBroadcast_IncludesActiveCreatorAndOtherTargets()
    {
        var creatorId = Guid.NewGuid();
        var otherStaffId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var notification = new Notification
        {
            NotificationId = Guid.NewGuid(),
            CreatedByStaffId = creatorId,
            NotificationType = "credibility_access_changed",
            Title = "Policy changed",
            Content = "The credibility access policy changed.",
            TargetType = "credibility_restriction_rule",
            TargetId = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow.AddMinutes(-1),
            LifecycleStatus = NotificationConstants.ProcessingStatus,
            TargetAudiences = ["customer", "supporter", "staff"],
            RecipientScope = "all",
            DeliveryAttempts = 1
        };
        var repository = new NotificationRepositoryStub
        {
            ClaimedNotifications = [notification],
            TargetAppUserIds = [userId],
            TargetStaffIds = [creatorId, otherStaffId]
        };
        var publisher = new RealtimePublisherStub();
        var service = new NotificationService(
            repository, new SafetyCircleRepositoryStub(), new UserRepositoryStub(),
            new StaffRepositoryStub(), publisher, NullLogger<NotificationService>.Instance);

        await service.ProcessDueScheduledNotificationsAsync();

        CollectionAssert.AreEquivalent(
            new[] { creatorId, otherStaffId },
            notification.NotificationRecipients.Where(item => item.StaffId.HasValue)
                .Select(item => item.StaffId!.Value).ToArray());
        Assert.AreEqual(userId, notification.NotificationRecipients.Single(item => item.AppUserId.HasValue).AppUserId);
        Assert.AreEqual(NotificationConstants.SentStatus, notification.LifecycleStatus);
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
    public async Task NotifyMapModerationResult_PersistsAndPublishesToCreator()
    {
        var reviewerId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var checkpointId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub();
        var publisher = new RealtimePublisherStub();
        var service = new NotificationService(
            repository,
            new SafetyCircleRepositoryStub(),
            new UserRepositoryStub(),
            new StaffRepositoryStub(),
            publisher,
            NullLogger<NotificationService>.Instance);

        var response = await service.NotifyMapModerationResultAsync(
            reviewerId,
            creatorId,
            NotificationConstants.CheckpointTarget,
            checkpointId,
            "Flooded crossing",
            true,
            "Verified photo and location");

        Assert.IsNotNull(repository.Added);
        Assert.AreEqual(NotificationConstants.MapModerationResultType,
            repository.Added.NotificationType);
        Assert.AreEqual(reviewerId, repository.Added.CreatedByStaffId);
        Assert.AreEqual(NotificationConstants.CheckpointTarget, repository.Added.TargetType);
        Assert.AreEqual(checkpointId, repository.Added.TargetId);
        Assert.AreEqual(creatorId, repository.Added.NotificationRecipients.Single().AppUserId);
        StringAssert.Contains(repository.Added.Content, "Flooded crossing");
        StringAssert.Contains(repository.Added.Content, "approved");
        Assert.AreEqual(1, repository.SaveCount);
        CollectionAssert.Contains(publisher.PublishedRecipientIds, creatorId);
        Assert.AreEqual(repository.Added.NotificationId, response.NotificationId);
    }

    [TestMethod]
    public async Task NotifySupportPointChanged_PersistsAndPublishesToSupporter()
    {
        var administratorId = Guid.NewGuid();
        var supporterId = Guid.NewGuid();
        var historyId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub();
        var publisher = new RealtimePublisherStub();
        var service = new NotificationService(
            repository,
            new SafetyCircleRepositoryStub(),
            new UserRepositoryStub(),
            new StaffRepositoryStub(),
            publisher,
            NullLogger<NotificationService>.Instance);

        await service.NotifySupportPointChangedAsync(
            administratorId, supporterId, historyId, -8, 22, "Manual correction");

        Assert.IsNotNull(repository.Added);
        Assert.AreEqual(NotificationConstants.SupportPointChangedType,
            repository.Added.NotificationType);
        Assert.AreEqual(administratorId, repository.Added.CreatedByStaffId);
        Assert.AreEqual(NotificationConstants.SupportPointHistoryTarget,
            repository.Added.TargetType);
        Assert.AreEqual(historyId, repository.Added.TargetId);
        Assert.AreEqual(supporterId,
            repository.Added.NotificationRecipients.Single().AppUserId);
        StringAssert.Contains(repository.Added.Content, "-8");
        StringAssert.Contains(repository.Added.Content, "22");
        StringAssert.Contains(repository.Added.Content, "Manual correction");
        Assert.AreEqual(1, repository.SaveCount);
        CollectionAssert.Contains(publisher.PublishedRecipientIds, supporterId);
    }

    [TestMethod]
    [DataRow("Administrator")]
    [DataRow("Dispatcher")]
    [DataRow("MapModerator")]
    public async Task NotifyCredibilityRestoreRequested_SendsOnlyToActiveStaffForTheRequestRole(string staffRole)
    {
        var requesterId = Guid.NewGuid();
        var restoreRequestId = Guid.NewGuid();
        var activeReviewerId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub();
        var publisher = new RealtimePublisherStub();
        var staffRepository = new StaffRepositoryStub
        {
            Staff =
            [
                new Staff
                {
                    StaffId = activeReviewerId,
                    Position = staffRole,
                    Status = "active"
                },
                new Staff
                {
                    StaffId = Guid.NewGuid(),
                    Position = staffRole,
                    Status = "inactive"
                },
                new Staff
                {
                    StaffId = Guid.NewGuid(),
                    Position = staffRole == "Administrator" ? "Dispatcher" : "Administrator",
                    Status = "active"
                }
            ]
        };
        var service = new NotificationService(
            repository,
            new SafetyCircleRepositoryStub(),
            new UserRepositoryStub(),
            staffRepository,
            publisher,
            NullLogger<NotificationService>.Instance);

        await service.NotifyCredibilityRestoreRequestedAsync(
            requesterId, restoreRequestId, staffRole: staffRole);

        Assert.IsNotNull(repository.Added);
        Assert.AreEqual(NotificationConstants.CredibilityRestoreRequestedType,
            repository.Added.NotificationType);
        Assert.AreEqual(requesterId, repository.Added.CreatedByAppUserId);
        Assert.AreEqual(NotificationConstants.PointRestoreRequestTarget,
            repository.Added.TargetType);
        Assert.AreEqual(restoreRequestId, repository.Added.TargetId);
        Assert.HasCount(1, repository.Added.NotificationRecipients);
        Assert.AreEqual(activeReviewerId,
            repository.Added.NotificationRecipients.Single().StaffId);
        Assert.AreEqual(1, repository.SaveCount);
        CollectionAssert.AreEqual(
            new[] { activeReviewerId },
            publisher.PublishedStaffRecipientIds.ToArray());
    }

    [TestMethod]
    [DataRow(50, 49, "Warning", "Restricted", "Your credibility is now Restricted")]
    [DataRow(20, 19, "Restricted", "Critical", "Your credibility is now Critical")]
    [DataRow(49, 50, "Restricted", "Warning", "Your credibility is now Warning")]
    [DataRow(89, 90, "Good", "Excellent", "Your credibility restrictions have been lifted")]
    public async Task NotifyCredibilityLevelChanged_UsesAccessSpecificMessage(
        int previousScore,
        int newScore,
        string previousLevel,
        string newLevel,
        string expectedTitle)
    {
        var userId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub();

        await CreateService(repository).NotifyCredibilityLevelChangedAsync(
            userId, previousScore, newScore, previousLevel, newLevel);

        Assert.IsNotNull(repository.Added);
        Assert.AreEqual(NotificationConstants.CredibilityAccessChangedType,
            repository.Added.NotificationType);
        Assert.AreEqual(expectedTitle, repository.Added.Title);
        Assert.AreEqual(NotificationConstants.CredibilityTarget,
            repository.Added.TargetType);
        Assert.AreEqual(userId, repository.Added.TargetId);
        Assert.AreEqual(userId,
            repository.Added.NotificationRecipients.Single().AppUserId);
        StringAssert.Contains(repository.Added.Content, previousScore.ToString());
        StringAssert.Contains(repository.Added.Content, newScore.ToString());
    }

    [TestMethod]
    public async Task NotifyViolationApplied_DescribesAllAppliedConsequences()
    {
        var userId = Guid.NewGuid();
        var violationRecordId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub();

        await CreateService(repository).NotifyViolationAppliedAsync(
            Guid.NewGuid(), userId, violationRecordId,
            20, 7, 64, 1440, false, "Unsafe rescue conduct");

        Assert.IsNotNull(repository.Added);
        Assert.AreEqual(NotificationConstants.ViolationPenaltyAppliedType,
            repository.Added.NotificationType);
        Assert.AreEqual(NotificationConstants.ViolationRecordTarget,
            repository.Added.TargetType);
        Assert.AreEqual(violationRecordId, repository.Added.TargetId);
        StringAssert.Contains(repository.Added.Content, "20 credibility point(s)");
        StringAssert.Contains(repository.Added.Content, "7 Support Point(s)");
        StringAssert.Contains(repository.Added.Content, "1 day");
        StringAssert.Contains(repository.Added.Content, "Unsafe rescue conduct");
    }

    [TestMethod]
    [DataRow("update", "Map update request approved", "approved changes are now applied")]
    [DataRow("delete", "Map deletion request approved", "removed from the active map")]
    public async Task NotifyMapModerationResult_ForChangeRequest_DescribesReviewedAction(
        string changeRequestType,
        string expectedTitle,
        string expectedContent)
    {
        var repository = new NotificationRepositoryStub();
        var service = CreateService(repository);

        await service.NotifyMapModerationResultAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            NotificationConstants.CheckpointTarget,
            Guid.NewGuid(),
            "Flooded crossing",
            true,
            "Confirmed by moderator",
            changeRequestType);

        Assert.IsNotNull(repository.Added);
        Assert.AreEqual(expectedTitle, repository.Added.Title);
        StringAssert.Contains(repository.Added.Content, expectedContent);
        StringAssert.Contains(repository.Added.Content, "Confirmed by moderator");
    }

    [TestMethod]
    public async Task NotifyMapModerationRequest_PersistsAndPublishesToActiveMapModerators()
    {
        var requesterId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var moderatorOne = Guid.NewGuid();
        var moderatorTwo = Guid.NewGuid();
        var repository = new NotificationRepositoryStub();
        var publisher = new RealtimePublisherStub();
        var staffRepository = new StaffRepositoryStub
        {
            Staff =
            [
                new Staff { StaffId = moderatorOne, Position = "MapModerator", Status = "active" },
                new Staff { StaffId = moderatorTwo, Position = "MapModerator", Status = "active" },
                new Staff { StaffId = Guid.NewGuid(), Position = "Dispatcher", Status = "active" },
                new Staff { StaffId = Guid.NewGuid(), Position = "MapModerator", Status = "inactive" }
            ]
        };
        var service = new NotificationService(
            repository,
            new SafetyCircleRepositoryStub(),
            new UserRepositoryStub(),
            staffRepository,
            publisher,
            NullLogger<NotificationService>.Instance);

        await service.NotifyMapModerationRequestAsync(
            requesterId,
            NotificationConstants.CheckpointTarget,
            targetId,
            "Flooded crossing",
            "create");

        Assert.IsNotNull(repository.Added);
        Assert.AreEqual(NotificationConstants.MapModerationRequestType,
            repository.Added.NotificationType);
        Assert.AreEqual(requesterId, repository.Added.CreatedByAppUserId);
        Assert.AreEqual(targetId, repository.Added.TargetId);
        Assert.AreEqual("New checkpoint awaiting review", repository.Added.Title);
        Assert.HasCount(2, repository.Added.NotificationRecipients);
        CollectionAssert.AreEquivalent(
            new[] { moderatorOne, moderatorTwo },
            repository.Added.NotificationRecipients.Select(item => item.StaffId!.Value).ToArray());
        CollectionAssert.AreEquivalent(
            new[] { moderatorOne, moderatorTwo },
            publisher.PublishedStaffRecipientIds.ToArray());
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    [DataRow(true, "approved")]
    [DataRow(false, "declined")]
    public async Task QueueSafetyCircleRequestResult_StagesOneNotificationForRequester(
        bool approved, string expectedDecision)
    {
        var ownerId = Guid.NewGuid();
        var requesterId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub();
        var service = CreateService(repository);

        var response = await service.QueueSafetyCircleRequestResultAsync(
            ownerId, requesterId, memberId, approved);

        Assert.IsNotNull(repository.Added);
        Assert.AreEqual(ownerId, repository.Added.CreatedByAppUserId);
        Assert.AreEqual(NotificationConstants.SafetyCircleRequestResultType,
            repository.Added.NotificationType);
        StringAssert.Contains(repository.Added.Title, expectedDecision);
        StringAssert.Contains(repository.Added.Content, expectedDecision);
        Assert.AreEqual(NotificationConstants.SafetyCircleMembershipTarget,
            repository.Added.TargetType);
        Assert.AreEqual(memberId, repository.Added.TargetId);
        Assert.HasCount(1, repository.Added.NotificationRecipients);
        Assert.AreEqual(requesterId,
            repository.Added.NotificationRecipients.Single().AppUserId);
        Assert.AreEqual(0, repository.SaveCount);
        Assert.AreEqual(repository.Added.NotificationId, response.NotificationId);
    }

    [TestMethod]
    public async Task QueueSafetyCircleMemberJoined_StagesPersonalizedNotificationsForBothUsers()
    {
        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var circleMemberId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub();
        var service = CreateService(repository);

        var deliveries = await service.QueueSafetyCircleMemberJoinedAsync(
            ownerId, memberId, circleMemberId, "New Member", "Family Circle");

        Assert.HasCount(2, repository.AddedEntities);
        Assert.HasCount(2, deliveries);
        CollectionAssert.AreEquivalent(
            new[] { ownerId, memberId },
            deliveries.Select(delivery => delivery.RecipientUserId).ToArray());
        Assert.IsTrue(repository.AddedEntities.All(notification =>
            notification.NotificationType == NotificationConstants.SafetyCircleMemberJoinedType &&
            notification.TargetType == NotificationConstants.SafetyCircleMembershipTarget &&
            notification.TargetId == circleMemberId));
        StringAssert.Contains(repository.AddedEntities[0].Content, "New Member");
        StringAssert.Contains(repository.AddedEntities[1].Content, "Family Circle");
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT045-01")]
    public async Task SosAlert_NotifiesAcceptedSafetyCircleMembersOnce()
    {
        var requesterId = Guid.NewGuid();
        var acceptedMemberId = Guid.NewGuid();
        var invitedMemberId = Guid.NewGuid();
        var sosRequestId = Guid.NewGuid();
        var circle = new SafetyCircle
        {
            CircleId = Guid.NewGuid(),
            OwnerUserId = requesterId,
            CircleName = "Family"
        };
        circle.SafetyCircleMembers.Add(new SafetyCircleMember
        {
            CircleId = circle.CircleId,
            MemberUserId = acceptedMemberId,
            Status = "accepted"
        });
        circle.SafetyCircleMembers.Add(new SafetyCircleMember
        {
            CircleId = circle.CircleId,
            MemberUserId = invitedMemberId,
            Status = "invited"
        });
        var circleRepository = new SafetyCircleRepositoryStub { Overview = circle };
        var notificationRepository = new NotificationRepositoryStub();
        var publisher = new RealtimePublisherStub();
        var service = new NotificationService(
            notificationRepository, circleRepository,
            new UserRepositoryStub(), new StaffRepositoryStub(), publisher,
            NullLogger<NotificationService>.Instance);

        await service.NotifySosAsync(
            requesterId, "Test User", "0901234567", "Cần giúp đỡ",
            sosRequestId, false, true);
        await service.NotifySosAsync(
            requesterId, "Test User", "0901234567", "Cần giúp đỡ",
            sosRequestId, false, true);

        Assert.IsNotNull(notificationRepository.Added);
        Assert.AreEqual(sosRequestId, notificationRepository.Added.NotificationId);
        Assert.AreEqual(NotificationConstants.SosAlertType,
            notificationRepository.Added.NotificationType);
        Assert.AreEqual("Name: Test User", notificationRepository.Added.Title);
        Assert.AreEqual("Phone: 0901234567\nContent: Cần giúp đỡ",
            notificationRepository.Added.Content);
        Assert.HasCount(1, notificationRepository.Added.NotificationRecipients);
        Assert.AreEqual(acceptedMemberId,
            notificationRepository.Added.NotificationRecipients.Single().AppUserId);
        Assert.AreEqual(1, notificationRepository.SaveCount);
        CollectionAssert.AreEquivalent(
            new[] { acceptedMemberId }, publisher.PublishedRecipientIds.ToArray());
    }

    [TestMethod]
    [TestCategory("UT045-02")]
    public async Task SosAlert_NotifiesActiveSupportersAndDispatchers()
    {
        var requesterId = Guid.NewGuid();
        var supporterId = Guid.NewGuid();
        var dispatcherId = Guid.NewGuid();
        var sosRequestId = Guid.NewGuid();
        var notificationRepository = new NotificationRepositoryStub();
        var publisher = new RealtimePublisherStub();
        var service = new NotificationService(
            notificationRepository,
            new SafetyCircleRepositoryStub(),
            new UserRepositoryStub
            {
                Users =
                [
                    new AppUser
                    {
                        AppUserId = supporterId,
                        UserType = "Supporter",
                        Status = "active",
                        SupporterStatus = "active",
                        IsAvailableForSupport = true
                    }
                ]
            },
            new StaffRepositoryStub
            {
                Staff =
                [
                    new Staff
                    {
                        StaffId = dispatcherId,
                        Position = "Dispatcher",
                        Status = "active"
                    }
                ]
            },
            publisher,
            NullLogger<NotificationService>.Instance);

        await service.NotifySosAsync(
            requesterId, "Test User", "0901234567", "Cần giúp đỡ",
            sosRequestId, true, false);

        Assert.IsNotNull(notificationRepository.Added);
        Assert.AreEqual(NotificationConstants.SosAlertType,
            notificationRepository.Added.NotificationType);
        Assert.HasCount(2, notificationRepository.Added.NotificationRecipients);
        Assert.AreEqual(supporterId,
            notificationRepository.Added.NotificationRecipients.Single(
                recipient => recipient.AppUserId is not null).AppUserId);
        Assert.AreEqual(dispatcherId,
            notificationRepository.Added.NotificationRecipients.Single(
                recipient => recipient.StaffId is not null).StaffId);
        CollectionAssert.AreEquivalent(
            new[] { supporterId }, publisher.PublishedRecipientIds.ToArray());
        CollectionAssert.AreEquivalent(
            new[] { dispatcherId }, publisher.PublishedStaffRecipientIds.ToArray());
    }

    [TestMethod]
    [TestCategory("UT045-03")]
    public async Task NotifySosAsync_WithEmptyRequestId_RejectsWithoutCreatingNotification()
    {
        var repository = new NotificationRepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => CreateService(repository).NotifySosAsync(
            Guid.NewGuid(), "Requester", null, "Help", Guid.Empty, true, true));

        Assert.IsNull(repository.Added);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT045-04")]
    public async Task NotifySosAsync_WithNoEligibleAudience_DoesNotCreateNotification()
    {
        var repository = new NotificationRepositoryStub();

        await CreateService(repository).NotifySosAsync(
            Guid.NewGuid(), "Requester", null, "Help", Guid.NewGuid(), false, false);

        Assert.IsNull(repository.Added);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT045-05")]
    public async Task NotifySosAsync_WhenUserPublicationFails_PersistsAndLogsWarning()
    {
        var requesterId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub();
        var publisher = new RealtimePublisherStub
        {
            UserFailure = new InvalidOperationException("User publication failed.")
        };
        var logger = new LoggerStub<NotificationService>();
        var circle = new SafetyCircle
        {
            CircleId = Guid.NewGuid(),
            OwnerUserId = requesterId
        };
        circle.SafetyCircleMembers.Add(new SafetyCircleMember
        {
            CircleId = circle.CircleId,
            MemberUserId = recipientId,
            Status = "accepted"
        });
        var service = new NotificationService(
            repository,
            new SafetyCircleRepositoryStub { Overview = circle },
            new UserRepositoryStub(), new StaffRepositoryStub(), publisher, logger);

        await service.NotifySosAsync(
            requesterId, "Requester", null, "Help", Guid.NewGuid(), false, true);

        Assert.IsNotNull(repository.Added);
        Assert.AreEqual(1, repository.SaveCount);
        CollectionAssert.Contains(publisher.UserPublishAttempts, recipientId);
        Assert.IsTrue(logger.Messages.Any(message =>
            message.Contains("could not be delivered", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    [TestCategory("UT045-06")]
    public async Task NotifySosAsync_WhenStaffPublicationFails_PersistsAndLogsWarning()
    {
        var dispatcherId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub();
        var publisher = new RealtimePublisherStub
        {
            StaffFailure = new InvalidOperationException("Staff publication failed.")
        };
        var logger = new LoggerStub<NotificationService>();
        var service = new NotificationService(
            repository, new SafetyCircleRepositoryStub(), new UserRepositoryStub(),
            new StaffRepositoryStub
            {
                Staff =
                [
                    new Staff
                    {
                        StaffId = dispatcherId,
                        Position = "Dispatcher",
                        Status = "active"
                    }
                ]
            },
            publisher, logger);

        await service.NotifySosAsync(
            Guid.NewGuid(), "Requester", null, "Help", Guid.NewGuid(), true, false);

        Assert.IsNotNull(repository.Added);
        Assert.AreEqual(1, repository.SaveCount);
        CollectionAssert.Contains(publisher.StaffPublishAttempts, dispatcherId);
        Assert.IsTrue(logger.Messages.Any(message =>
            message.Contains("could not be delivered to staff", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    [TestCategory("UT045-07")]
    public async Task NotifySosAsync_WhenSaveFails_DoesNotPublish()
    {
        var requesterId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var failure = new InvalidOperationException("Notification save failed.");
        var repository = new NotificationRepositoryStub { SaveFailure = failure };
        var publisher = new RealtimePublisherStub();
        var circle = new SafetyCircle
        {
            CircleId = Guid.NewGuid(),
            OwnerUserId = requesterId
        };
        circle.SafetyCircleMembers.Add(new SafetyCircleMember
        {
            CircleId = circle.CircleId,
            MemberUserId = recipientId,
            Status = "accepted"
        });
        var service = new NotificationService(
            repository,
            new SafetyCircleRepositoryStub { Overview = circle },
            new UserRepositoryStub(), new StaffRepositoryStub(), publisher,
            NullLogger<NotificationService>.Instance);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.NotifySosAsync(
                requesterId, "Requester", null, "Help", Guid.NewGuid(), false, true));

        Assert.AreSame(failure, exception);
        Assert.IsNotNull(repository.Added);
        Assert.AreEqual(1, repository.SaveCount);
        Assert.HasCount(0, publisher.UserPublishAttempts);
        Assert.HasCount(0, publisher.StaffPublishAttempts);
    }

    [TestMethod]
    public async Task SafetyCircleRequest_PublishesOnlyAfterSave()
    {
        var circleRepository = new SafetyCircleRepositoryStub();
        var notificationRepository = new NotificationRepositoryStub();
        var publisher = new RealtimePublisherStub(() => Assert.IsTrue(circleRepository.Saved));
        var notificationService = new NotificationService(
            notificationRepository, circleRepository,
            new UserRepositoryStub(), new StaffRepositoryStub(), publisher,
            NullLogger<NotificationService>.Instance);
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
            notificationRepository, circleRepository,
            new UserRepositoryStub(), new StaffRepositoryStub(), publisher,
            NullLogger<NotificationService>.Instance);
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

    [TestMethod]
    public async Task QueueSosClosedAsync_ExcludesSupportersWhoDidNotAcceptTheSos()
    {
        var requesterId = Guid.NewGuid();
        var activeSupporterId = Guid.NewGuid();
        var declinedSupporterId = Guid.NewGuid();
        var safetyCircleMemberId = Guid.NewGuid();
        var sosRequestId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub
        {
            AppUserRecipientIds =
                [activeSupporterId, declinedSupporterId, safetyCircleMemberId]
        };
        var safetyCircles = new SafetyCircleRepositoryStub
        {
            AcceptedParticipantUserIds = new HashSet<Guid>
                { requesterId, safetyCircleMemberId }
        };
        var realtime = new RealtimePublisherStub();
        var service = new NotificationService(
            repository,
            safetyCircles,
            new UserRepositoryStub(),
            new StaffRepositoryStub(),
            realtime,
            NullLogger<NotificationService>.Instance);

        await service.QueueSosClosedAsync(
            requesterId,
            sosRequestId,
            "accidental",
            "The SOS was activated accidentally.",
            [activeSupporterId]);

        Assert.IsNotNull(repository.Added);
        var recipientIds = repository.Added.NotificationRecipients
            .Where(item => item.AppUserId.HasValue)
            .Select(item => item.AppUserId!.Value)
            .ToArray();
        CollectionAssert.AreEquivalent(
            new[] { activeSupporterId, safetyCircleMemberId },
            recipientIds);
        CollectionAssert.DoesNotContain(recipientIds, declinedSupporterId);
        CollectionAssert.AreEquivalent(
            new[] { activeSupporterId, safetyCircleMemberId },
            realtime.PublishedRecipientIds);
    }

    private static NotificationService CreateService(NotificationRepositoryStub repository) =>
        new(repository, new SafetyCircleRepositoryStub(),
            new UserRepositoryStub(), new StaffRepositoryStub(),
            new RealtimePublisherStub(), NullLogger<NotificationService>.Instance);

    [TestMethod]
    [DataRow(-10, NotificationConstants.CredibilityHistoryTarget)]
    [DataRow(10, NotificationConstants.CredibilityTarget)]
    public async Task CredibilityPointChangeLinksDeductionToItsHistory(int delta, string expectedTarget)
    {
        var repository = new NotificationRepositoryStub();
        var owner = Guid.NewGuid();
        var historyId = Guid.NewGuid();

        await CreateService(repository).NotifyCredibilityPointChangedAsync(
            Guid.NewGuid(), owner, historyId, delta, 60, "Adjustment");

        Assert.AreEqual(expectedTarget, repository.Added!.TargetType);
        Assert.AreEqual(delta < 0 ? historyId : owner, repository.Added.TargetId);
    }

    [TestMethod]
    [DataRow("report_penalty", NotificationConstants.ViolationRecordTarget)]
    [DataRow(NotificationConstants.ViolationPenaltyAppliedType, NotificationConstants.ViolationRecordTarget)]
    [DataRow(NotificationConstants.CredibilityPointChangedType, NotificationConstants.CredibilityHistoryTarget)]
    public async Task PenaltyDetailResolvesOnlyOwnDeductionAndCurrentRequestStatus(string type, string targetType)
    {
        var owner = Guid.NewGuid();
        var notification = MakeNotification();
        var history = new CredibilityHistory { HistoryId = Guid.NewGuid(), UserId = owner, PointDelta = -10, Reason = "Penalty" };
        notification.NotificationType = type;
        notification.TargetType = targetType;
        notification.TargetId = targetType == NotificationConstants.CredibilityHistoryTarget ? history.HistoryId : Guid.NewGuid();
        history.PointRestoreRequests.Add(new PointRestoreRequest { RequesterUserId = owner, Status = "pending" });
        var repository = new NotificationRepositoryStub {
            Recipient = new NotificationRecipient { NotificationId = notification.NotificationId, AppUserId = owner, Notification = notification },
            PenaltyHistory = history
        };
        var service = CreateService(repository);
        var result = await service.GetNotificationDetailAsync(notification.NotificationId, owner, AuthConstants.UserLoginType);
        Assert.AreEqual(history.HistoryId, result!.RestorationHistory!.HistoryId);
        Assert.AreEqual("pending", result.RestorationHistory.RestoreRequestStatus);
        Assert.IsNull(await service.GetNotificationDetailAsync(notification.NotificationId, Guid.NewGuid(), AuthConstants.UserLoginType));
        history.UserId = Guid.NewGuid();
        result = await service.GetNotificationDetailAsync(notification.NotificationId, owner, AuthConstants.UserLoginType);
        Assert.IsNull(result!.RestorationHistory);
    }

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
        public List<Guid> PublishedRecipientIds { get; } = [];
        public List<Guid> PublishedStaffRecipientIds { get; } = [];
        public List<Guid> UserPublishAttempts { get; } = [];
        public List<Guid> StaffPublishAttempts { get; } = [];
        public Exception? UserFailure { get; init; }
        public Exception? StaffFailure { get; init; }

        public Task PublishToUserAsync(
            Guid recipientUserId, NotificationResponse notification,
            CancellationToken cancellationToken = default)
        {
            onPublish?.Invoke();
            UserPublishAttempts.Add(recipientUserId);
            if (UserFailure is not null) throw UserFailure;
            Published = true;
            PublishedRecipientIds.Add(recipientUserId);
            return Task.CompletedTask;
        }

        public Task PublishToStaffAsync(
            Guid recipientStaffId, NotificationResponse notification,
            CancellationToken cancellationToken = default)
        {
            onPublish?.Invoke();
            StaffPublishAttempts.Add(recipientStaffId);
            if (StaffFailure is not null) throw StaffFailure;
            Published = true;
            PublishedStaffRecipientIds.Add(recipientStaffId);
            return Task.CompletedTask;
        }
    }

    private sealed class LoggerStub<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }

    private sealed class SafetyCircleRepositoryStub : ISafetyCircleRepository
    {
        public Task<(IReadOnlyList<SafetyCircleMember> Items, int TotalCount)> GetPageAsync(
            Expression<Func<SafetyCircleMember, bool>> predicate, Expression<Func<SafetyCircleMember, object>> orderBy,
            int page, int pageSize, CancellationToken cancellationToken = default,
            params Expression<Func<SafetyCircleMember, object>>[] includes) => throw new NotSupportedException();

        public bool FailSave { get; init; }
        public bool Saved { get; private set; }
        public SafetyCircle? Overview { get; init; }
        public Guid LastOverviewOwnerId { get; private set; }
        public IReadOnlyList<SafetyCircleMember> Memberships { get; init; } = [];
        public IReadOnlySet<Guid> AcceptedParticipantUserIds { get; init; } =
            new HashSet<Guid>();
        public Guid LastMembershipUserId { get; private set; }

        public Task<AppUser?> GetActiveUserByConnectionCodeAsync(
            string connectionCode, CancellationToken cancellationToken = default) =>
            Task.FromResult<AppUser?>(new AppUser
            {
                AppUserId = Overview?.OwnerUserId ?? Guid.NewGuid(),
                ConnectionCode = connectionCode, Status = "active"
            });

        public Task<SafetyCircle?> GetCircleWithParticipantsAsync(
            Guid circleId, CancellationToken cancellationToken = default) =>
            Task.FromResult<SafetyCircle?>(null);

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

        public Task<SafetyCircle?> GetOverviewByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default)
        {
            LastOverviewOwnerId = ownerUserId;
            return Task.FromResult(Overview);
        }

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
        public Task<IReadOnlySet<Guid>> GetAcceptedParticipantUserIdsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(AcceptedParticipantUserIds);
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

    private sealed class UserRepositoryStub
        : GenericRepositoryStub<AppUser>, IUserRepository
    {
        public IReadOnlyList<AppUser> Users { get; init; } = [];

        public Task<IReadOnlyList<AppUser>> GetUsersAsync(
            string? role, string? status, string? search, bool? ekyc,
            CancellationToken cancellationToken = default) => Task.FromResult(Users);

        public IQueryable<AppUser> GetUsersQuery() => Users.AsQueryable();

        public Task<AppUser?> GetDetailByCodeAsync(
            string code, CancellationToken cancellationToken = default) =>
            Task.FromResult<AppUser?>(null);
    }

    private sealed class StaffRepositoryStub
        : GenericRepositoryStub<Staff>, IStaffRepository
    {
        public IReadOnlyList<Staff> Staff { get; init; } = [];

        public Task<IReadOnlyList<Staff>> GetStaffsAsync(
            string? role, string? status, string? search,
            CancellationToken cancellationToken = default) => Task.FromResult(Staff);

        public IQueryable<Staff> GetStaffsQuery() => Staff.AsQueryable();

        public new Task<Staff?> FirstOrDefaultAsync(
            Expression<Func<Staff, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Staff.AsQueryable().FirstOrDefault(predicate));

        public Task<Staff?> GetDetailByCodeAsync(
            string code, CancellationToken cancellationToken = default) =>
            Task.FromResult<Staff?>(null);
    }

    private abstract class GenericRepositoryStub<TEntity>
        : IGenericRepository<TEntity> where TEntity : class
    {
        public Task<(IReadOnlyList<TEntity> Items, int TotalCount)> GetPageAsync(
            Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, object>> orderBy,
            int page, int pageSize, CancellationToken cancellationToken = default,
            params Expression<Func<TEntity, object>>[] includes) => throw new NotSupportedException();

        public Task<TEntity?> GetByIdAsync(
            object[] keyValues, CancellationToken cancellationToken = default) =>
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
            CancellationToken cancellationToken = default) => Task.FromResult(false);

        public Task<int> CountAsync(
            Expression<Func<TEntity, bool>>? predicate = null,
            CancellationToken cancellationToken = default) => Task.FromResult(0);

        public Task AddAsync(
            TEntity entity, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AddRangeAsync(
            IEnumerable<TEntity> entities,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default) => Task.FromResult(0);

        public void Update(TEntity entity) { }
        public void Delete(TEntity entity) { }
        public void DeleteRange(IEnumerable<TEntity> entities) { }
    }

    private sealed class NotificationRepositoryStub : INotificationRepository
    {
        public CredibilityHistory? PenaltyHistory { get; set; }
        public Task<CredibilityHistory?> GetPenaltyHistoryAsync(Guid violationId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(PenaltyHistory);

        public Task<CredibilityHistory?> GetCredibilityDeductionAsync(Guid historyId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(PenaltyHistory?.HistoryId == historyId ? PenaltyHistory : null);

        public Task<(IReadOnlyList<Notification> Items, int TotalCount)> GetPageAsync(
            Expression<Func<Notification, bool>> predicate, Expression<Func<Notification, object>> orderBy,
            int page, int pageSize, CancellationToken cancellationToken = default,
            params Expression<Func<Notification, object>>[] includes) => throw new NotSupportedException();

        public NotificationRecipient? Recipient { get; init; }
        public NotificationRecipient? DeletedRecipient { get; private set; }
        public Notification? Added { get; private set; }
        public List<Notification> AddedEntities { get; } = [];
        public Guid LastActorId { get; private set; }
        public bool LastIsStaff { get; private set; }
        public int SaveCount { get; private set; }
        public int ListLookupCount { get; private set; }
        public int DetailLookupCount { get; private set; }
        public Exception? SaveFailure { get; init; }
        public IReadOnlyList<Guid> TargetAppUserIds { get; init; } = [];
        public IReadOnlyList<Guid> TargetStaffIds { get; init; } = [];
        public IReadOnlyList<Notification> ClaimedNotifications { get; init; } = [];
        public IReadOnlyList<Guid> AppUserRecipientIds { get; init; } = [];
        public IReadOnlyList<string> PushTokens { get; init; } = [];

        public Task<IReadOnlyList<Guid>> GetAppUserRecipientIdsAsync(
            Guid notificationId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(AppUserRecipientIds);

        public Task<IReadOnlyList<NotificationRecipient>> GetNotificationsByRecipientAsync(
            Guid actorId, bool isStaff, CancellationToken cancellationToken = default)
        {
            ListLookupCount++;
            LastActorId = actorId;
            LastIsStaff = isStaff;
            return Task.FromResult<IReadOnlyList<NotificationRecipient>>(
                Recipient is not null &&
                (isStaff ? Recipient.StaffId == actorId : Recipient.AppUserId == actorId)
                    ? [Recipient] : []);
        }

        public Task<NotificationRecipient?> GetRecipientNotificationAsync(
            Guid notificationId, Guid actorId, bool isStaff,
            CancellationToken cancellationToken = default)
        {
            DetailLookupCount++;
            return Task.FromResult(Recipient?.NotificationId == notificationId &&
                (isStaff ? Recipient.StaffId == actorId : Recipient.AppUserId == actorId)
                ? Recipient : null);
        }

        public Task AddAsync(Notification entity, CancellationToken cancellationToken = default)
        {
            Added = entity;
            AddedEntities.Add(entity);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Notification>> GetCreatedNotificationsAsync(
            Guid staffId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Notification>>(AddedEntities
                .Where(notification => notification.CreatedByStaffId == staffId).ToArray());

        public Task<Notification?> GetCreatedNotificationAsync(
            Guid notificationId, Guid staffId, bool tracking,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(AddedEntities.FirstOrDefault(notification =>
                notification.NotificationId == notificationId && notification.CreatedByStaffId == staffId &&
                !notification.IsHiddenByCreator));

        public async Task<int> DeleteCreatedNotificationAsync(
            Guid notificationId, Guid staffId,
            CancellationToken cancellationToken = default)
        {
            var notification = await GetCreatedNotificationAsync(notificationId, staffId, false, cancellationToken);
            if (notification is null || notification.LifecycleStatus == NotificationConstants.ProcessingStatus)
                return 0;

            notification.IsHiddenByCreator = true;
            return 1;
        }

        public void DeleteRecipient(NotificationRecipient recipient) => DeletedRecipient = recipient;

        public Task<(IReadOnlyList<Guid> AppUserIds, IReadOnlyList<Guid> StaffIds)> ResolveTargetsAsync(
            IReadOnlyCollection<string> audiences, string? provinceCode,
            string? communeCode, string? canonicalAddress,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((TargetAppUserIds, TargetStaffIds));

        public Task<IReadOnlyList<Notification>> ClaimDueScheduledAsync(
            DateTime utcNow, int batchSize, CancellationToken cancellationToken = default) =>
            Task.FromResult(ClaimedNotifications);

        public Task<IReadOnlyList<string>> GetActivePushTokensAsync(
            IReadOnlyCollection<Guid> appUserIds, CancellationToken cancellationToken = default) =>
            Task.FromResult(PushTokens);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            if (SaveFailure is not null) throw SaveFailure;
            return Task.FromResult(1);
        }

        public Task<Notification?> GetByIdAsync(object[] keyValues, CancellationToken cancellationToken = default) => Task.FromResult<Notification?>(null);
        public Task<IReadOnlyList<Notification>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Notification>>([]);
        public Task<Notification?> FirstOrDefaultAsync(Expression<Func<Notification, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult<Notification?>(null);
        public Task<bool> ExistsAsync(Expression<Func<Notification, bool>> predicate, CancellationToken cancellationToken = default) =>
            Task.FromResult(Added is not null && predicate.Compile()(Added));
        public Task<int> CountAsync(Expression<Func<Notification, bool>>? predicate = null, CancellationToken cancellationToken = default) => Task.FromResult(0);
        public Task AddRangeAsync(IEnumerable<Notification> entities, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(Notification entity) { }
        public void Delete(Notification entity) { }
        public void DeleteRange(IEnumerable<Notification> entities) { }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}

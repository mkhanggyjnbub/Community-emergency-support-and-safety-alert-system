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
    [TestCategory("UT277-01")]
    public async Task UT277_01_QueueRescueAcceptedAsync_SavedNotice_PushesToRequester()
    {
        // Arrange: Chuẩn bị người hỗ trợ đã nhận SOS.
        // Act: Gọi QueueRescueAcceptedAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh lưu thông báo trước khi gửi push cho người yêu cầu.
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
    [TestCategory("UT277-02")]
    public async Task UT277_02_QueueRescueAcceptedAsync_SaveFailure_SkipsPush()
    {
        // Arrange: Chuẩn bị lưu thông báo nhận cứu hộ bị lỗi.
        // Act: Gọi QueueRescueAcceptedAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không gửi push.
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
    public async Task UT043_01_GetUserNotificationsAsync_AuthenticatedRecipient_DoesNotMarkRead()
    {
        // Chức năng và mục đích: người nhận xem inbox mà không tự đánh dấu đã đọc.
        // Arrange: một thông báo thuộc User. Act: xem inbox. Assert: đúng chủ, chưa đọc và không ghi DB.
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
    public async Task UT043_02_GetUserNotificationsAsync_ListUsesStaffRecipientForStaffSession_QueriesTheStaffRecipientAndReturnsOneItem()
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
    public async Task UT043_03_GetUserNotificationsAsync_WithUnsupportedLoginType_RejectsRequest()
    {
        var repository = new NotificationRepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository).GetUserNotificationsAsync(Guid.NewGuid(), "UNKNOWN"));

        Assert.AreEqual(0, repository.ListLookupCount);
    }

    [TestMethod]
    [TestCategory("UT043-04")]
    public async Task UT043_04_GetUserNotificationsAsync_WithEmptyActorId_RejectsBeforeLookup()
    {
        var repository = new NotificationRepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository).GetUserNotificationsAsync(
                Guid.Empty, AuthConstants.UserLoginType));

        Assert.AreEqual(0, repository.ListLookupCount);
    }

    [TestMethod]
    [TestCategory("UT044-01")]
    public async Task UT044_01_GetNotificationDetailAsync_OwnRecipient_MarksOnlyFirstRead()
    {
        // Chức năng và mục đích: mở chi tiết chỉ đổi trạng thái đọc của người nhận hợp lệ.
        // Arrange: một thông báo có nội dung đầy đủ. Act: người lạ rồi chủ mở hai lần. Assert: chỉ chủ đọc, ghi một lần.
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
    public async Task UT044_02_GetNotificationDetailAsync_WhenNotificationDoesNotExist_ReturnsNullWithoutSaving()
    {
        var repository = new NotificationRepositoryStub();

        var result = await CreateService(repository).GetNotificationDetailAsync(
            Guid.NewGuid(), Guid.NewGuid(), AuthConstants.UserLoginType);

        Assert.IsNull(result);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT044-03")]
    public async Task UT044_03_GetNotificationDetailAsync_WithEmptyNotificationId_RejectsBeforeLookup()
    {
        var repository = new NotificationRepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository).GetNotificationDetailAsync(
                Guid.Empty, Guid.NewGuid(), AuthConstants.UserLoginType));

        Assert.AreEqual(0, repository.DetailLookupCount);
    }

    [TestMethod]
    [TestCategory("UT044-04")]
    public async Task UT044_04_GetNotificationDetailAsync_ForDifferentRecipient_ReturnsNullWithoutSaving()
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
    [TestCategory("UT268-01")]
    public async Task UT268_01_DeleteNotificationAsync_AppUserOwner_RemovesOwnRecipient()
    {
        // Arrange: thông báo thuộc người dùng hiện tại.
        var actorId = Guid.NewGuid();
        var notification = MakeNotification();
        var recipient = new NotificationRecipient
        {
            NotificationId = notification.NotificationId,
            AppUserId = actorId,
            Notification = notification
        };
        var repository = new NotificationRepositoryStub { Recipient = recipient };

        // Act: chủ hộp thư xóa thông báo.
        await CreateService(repository).DeleteNotificationAsync(
            notification.NotificationId, actorId, AuthConstants.UserLoginType);

        // Assert: xóa đúng bản ghi người nhận và lưu một lần.
        Assert.AreSame(recipient, repository.DeletedRecipient);
        Assert.IsFalse(recipient.IsHidden);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT268-02")]
    public async Task UT268_02_DeleteNotificationAsync_StaffOwner_HidesOwnRecipient()
    {
        // Arrange: thông báo thuộc nhân viên hiện tại.
        var staffId = Guid.NewGuid();
        var notification = MakeNotification();
        var recipient = new NotificationRecipient
        {
            NotificationId = notification.NotificationId,
            StaffId = staffId,
            Notification = notification
        };
        var repository = new NotificationRepositoryStub { Recipient = recipient };

        // Act: nhân viên xóa thông báo khỏi hộp thư.
        await CreateService(repository).DeleteNotificationAsync(
            notification.NotificationId, staffId, AuthConstants.StaffLoginType);

        // Assert: bản ghi được ẩn thay vì xóa cứng và lưu một lần.
        Assert.IsNull(repository.DeletedRecipient);
        Assert.IsTrue(recipient.IsHidden);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    [DataRow(NotificationConstants.SentStatus, DisplayName = "UT267_01_DeleteCreatedNotificationAsync_ForStaff_HidesOwnedNotification")]
    [DataRow(NotificationConstants.FailedStatus, DisplayName = "UT267_02_DeleteCreatedNotificationAsync_ForStaff_HidesOwnedNotification")]
    [DataRow(NotificationConstants.ScheduledStatus, DisplayName = "UT267_03_DeleteCreatedNotificationAsync_ForStaff_HidesOwnedNotification")]
    public async Task DeleteCreatedNotificationAsync_ForStaff_HidesOwnedNotification(string status)
    {
        // Arrange: Chuẩn bị nhân viên xóa thông báo do mình tạo.
        // Act: Gọi luồng DeleteNotification qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống ẩn theo người tạo và giữ trạng thái gửi.
        var notification = MakeNotification();
        notification.LifecycleStatus = status;
        var service = CreateServiceForManagedDeletion(notification);

        await service.DeleteCreatedNotificationAsync(notification.NotificationId, notification.CreatedByStaffId!.Value);

        Assert.IsTrue(notification.IsHiddenByCreator);
        Assert.AreEqual(status, notification.LifecycleStatus);
    }

    [TestMethod]
    [TestCategory("UT267-04")]
    public async Task UT267_04_DeleteCreatedNotificationAsync_WhenDeliveryStarted_ReportsConflict()
    {
        // Arrange: Chuẩn bị thông báo đang được gửi.
        // Act: Gọi luồng DeleteNotification qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống báo xung đột và không ẩn.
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
    [TestCategory("UT266-01")]
    public async Task UT266_01_CreateManagedNotificationAsync_ScheduledAudience_PersistsRecipientSnapshot()
    {
        // Chức năng và mục đích: Administrator tạo thông báo hẹn giờ cho đúng tập người nhận.
        // Arrange: một Customer đích và thời điểm tương lai. Act: tạo thông báo. Assert: scheduled, lưu snapshot, chưa phát realtime.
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
    [TestCategory("UT266-02")]
    public async Task UT266_02_CreateManagedNotificationAsync_CreateManagedNotificationAsync_PushesNormalNoticeToUser()
    {
        // Arrange: Chuẩn bị quản trị viên gửi thông báo trực tiếp đến khách hàng.
        // Act: Gọi luồng CreateNotification qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống chỉ gửi push sau khi lưu.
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
    // Thiết kế nghiệm thu: UTD-14.04-03, gồm cả ba mốc thời gian kiểm thử.
    [TestCategory("BR200-01")]
    [DataRow(-1, false, DisplayName = "UT266_03_CreateManagedNotificationAsync_CreateManagedNotificationAsync_ScheduleMustBeStrictlyFuture")]
    [DataRow(0, false, DisplayName = "UT266_04_CreateManagedNotificationAsync_CreateManagedNotificationAsync_ScheduleMustBeStrictlyFuture")]
    [DataRow(1, true, DisplayName = "UT266_05_CreateManagedNotificationAsync_CreateManagedNotificationAsync_ScheduleMustBeStrictlyFuture")]
    public async Task CreateManagedNotificationAsync_ScheduleMustBeStrictlyFuture(
        int ticksFromNow, bool accepted)
    {
        // Arrange: Chuẩn bị thời gian gửi ở sát hai phía của giờ hiện tại.
        // Act: Gọi luồng CreateNotification qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống chỉ nhận lịch nằm trong tương lai.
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
    [TestCategory("UT276-01")]
    public async Task UT276_01_ProcessDueScheduledNotificationsAsync_WithSnapshottedRecipient_SendsAndCompletes()
    {
        // Arrange: Chuẩn bị thông báo đến hạn đã được nhận xử lý.
        // Act: Gọi luồng CreateNotification qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống gửi đúng người nhận đã lưu và cập nhật trạng thái đã gửi.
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
    [TestCategory("UT276-02")]
    public async Task UT276_02_ProcessDueScheduledNotificationsAsync_Broadcast_IncludesEligibleRecipients()
    {
        // Arrange: Chuẩn bị thông báo đổi quy tắc uy tín đang xử lý.
        // Act: Gọi ProcessDueScheduledNotificationsAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh gửi đúng cả người tạo và các nhóm đích.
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
    [TestCategory("UT279-01")]
    public async Task UT279_01_QueueSafetyCircleRequestAsync_Owner_StagesOneRecipient()
    {
        // Arrange: Chuẩn bị yêu cầu tham gia vòng an toàn.
        // Act: Gọi QueueSafetyCircleRequestAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh xếp đúng một thông báo cho chủ vòng.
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
    [TestCategory("UT273-01")]
    public async Task UT273_01_NotifyMapModerationResultAsync_Approved_SavesAndPublishesToCreator()
    {
        // Arrange: Chuẩn bị checkpoint đã được điều hành viên duyệt.
        // Act: Gọi NotifyMapModerationResultAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh lưu và gửi kết quả cho đúng người tạo.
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
    [TestCategory("UT274-01")]
    public async Task UT274_01_NotifySupportPointChangedAsync_Deduction_SendsBalanceAndHistory()
    {
        // Arrange: Chuẩn bị điều chỉnh trừ điểm hỗ trợ.
        // Act: Gọi NotifySupportPointChangedAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh gửi đúng số điểm trừ, số dư, lý do và đường dẫn lịch sử.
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
    [DataRow("Administrator", DisplayName = "UT271_01_NotifyCredibilityRestoreRequestedAsync_ReviewerRole_ExcludesInactiveAndOtherRoles")]
    [DataRow("Dispatcher", DisplayName = "UT271_02_NotifyCredibilityRestoreRequestedAsync_ReviewerRole_ExcludesInactiveAndOtherRoles")]
    [DataRow("MapModerator", DisplayName = "UT271_03_NotifyCredibilityRestoreRequestedAsync_ReviewerRole_ExcludesInactiveAndOtherRoles")]
    public async Task NotifyCredibilityRestoreRequested_SendsOnlyToActiveStaffForTheRequestRole(string staffRole)
    {
        // Arrange: Chuẩn bị yêu cầu hoàn điểm có vai trò duyệt xác định.
        // Act: Gọi NotifyCredibilityRestoreRequestedAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ gửi cho nhân viên đúng vai trò và đang hoạt động.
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
    [DataRow(50, 49, "Warning", "Restricted", "Your credibility is now Restricted", DisplayName = "UT269_01_NotifyCredibilityLevelChangedAsync_ScoreTransition_UsesExpectedTitle")]
    [DataRow(20, 19, "Restricted", "Critical", "Your credibility is now Critical", DisplayName = "UT269_02_NotifyCredibilityLevelChangedAsync_ScoreTransition_UsesExpectedTitle")]
    [DataRow(49, 50, "Restricted", "Warning", "Your credibility is now Warning", DisplayName = "UT269_03_NotifyCredibilityLevelChangedAsync_ScoreTransition_UsesExpectedTitle")]
    [DataRow(89, 90, "Good", "Excellent", "Your credibility restrictions have been lifted", DisplayName = "UT269_04_NotifyCredibilityLevelChangedAsync_ScoreTransition_UsesExpectedTitle")]
    public async Task NotifyCredibilityLevelChanged_UsesAccessSpecificMessage(
        int previousScore,
        int newScore,
        string previousLevel,
        string newLevel,
        string expectedTitle)
    {
        // Arrange: Chuẩn bị điểm uy tín vượt ngưỡng ở từng bộ dữ liệu.
        // Act: Gọi NotifyCredibilityLevelChangedAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh dùng tiêu đề tương ứng và nêu cả điểm cũ lẫn mới.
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
    [TestCategory("UT275-01")]
    public async Task UT275_01_NotifyViolationAppliedAsync_AppliedPenalty_ShowsAllConsequences()
    {
        // Arrange: Chuẩn bị đã áp hình phạt do vi phạm.
        // Act: Gọi NotifyViolationAppliedAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh nêu đủ điểm trừ, thời gian đình chỉ và nguyên nhân.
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
    [DataRow("update", "Map update request approved", "approved changes are now applied", DisplayName = "UT273_02_NotifyMapModerationResultAsync_ChangeRequest_DescribesDecision")]
    [DataRow("delete", "Map deletion request approved", "removed from the active map", DisplayName = "UT273_03_NotifyMapModerationResultAsync_ChangeRequest_DescribesDecision")]
    public async Task NotifyMapModerationResult_ForChangeRequest_DescribesReviewedAction(
        string changeRequestType,
        string expectedTitle,
        string expectedContent)
    {
        // Arrange: Chuẩn bị yêu cầu sửa hoặc xóa checkpoint đã được duyệt.
        // Act: Gọi NotifyMapModerationResultAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh hiển thị tiêu đề và nội dung đúng loại thay đổi.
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
    [TestCategory("UT272-01")]
    public async Task UT272_01_NotifyMapModerationRequestAsync_ActiveModerators_ReceivesNotice()
    {
        // Arrange: Chuẩn bị checkpoint mới cần được kiểm duyệt.
        // Act: Gọi NotifyMapModerationRequestAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh gửi đúng nhóm điều hành viên bản đồ đang hoạt động.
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
    [DataRow(true, "approved", DisplayName = "UT280_01_QueueSafetyCircleRequestResultAsync_Decision_StagesRequesterNotice")]
    [DataRow(false, "declined", DisplayName = "UT280_02_QueueSafetyCircleRequestResultAsync_Decision_StagesRequesterNotice")]
    public async Task QueueSafetyCircleRequestResult_StagesOneNotificationForRequester(
        bool approved, string expectedDecision)
    {
        // Arrange: Chuẩn bị chủ vòng chấp thuận hoặc từ chối yêu cầu.
        // Act: Gọi QueueSafetyCircleRequestResultAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh xếp đúng thông báo kết quả cho người gửi yêu cầu.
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
    [TestCategory("UT278-01")]
    public async Task UT278_01_QueueSafetyCircleMemberJoinedAsync_TwoUsers_StagesPersonalizedNotices()
    {
        // Arrange: Chuẩn bị thành viên mới đã được thêm vào vòng.
        // Act: Gọi QueueSafetyCircleMemberJoinedAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chuẩn bị thông báo riêng cho chủ vòng và thành viên.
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
    public async Task UT045_01_NotifySosAsync_SosAlertNotifiesAcceptedSafetyCircleMembersOnce_SosAlertNotifiesAcceptedSafetyCircleMembersOnce()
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
    public async Task UT045_02_NotifySosAsync_SosAlertNotifiesActiveSupportersAndDispatchers_SosAlertNotifiesActiveSupportersAndDispatchers()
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
    public async Task UT045_03_NotifySosAsync_WithEmptyRequestId_RejectsWithoutCreatingNotification()
    {
        var repository = new NotificationRepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => CreateService(repository).NotifySosAsync(
            Guid.NewGuid(), "Requester", null, "Help", Guid.Empty, true, true));

        Assert.IsNull(repository.Added);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT045-04")]
    public async Task UT045_04_NotifySosAsync_WithNoEligibleAudience_DoesNotCreateNotification()
    {
        var repository = new NotificationRepositoryStub();

        await CreateService(repository).NotifySosAsync(
            Guid.NewGuid(), "Requester", null, "Help", Guid.NewGuid(), false, false);

        Assert.IsNull(repository.Added);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT045-05")]
    public async Task UT045_05_NotifySosAsync_WhenUserPublicationFails_PersistsAndLogsWarning()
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
    public async Task UT045_06_NotifySosAsync_WhenStaffPublicationFails_PersistsAndLogsWarning()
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
    public async Task UT045_07_NotifySosAsync_WhenSaveFails_DoesNotPublish()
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
    [TestCategory("UT028-06")]
    public async Task UT028_06_RequestToJoinAsync_SavedRequest_PublishesAfterCommit()
    {
        // Arrange: Chuẩn bị lưu thành công yêu cầu tham gia.
        // Act: Gọi RequestToJoinAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ gửi thông báo sau khi lưu.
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
    [TestCategory("UT028-07")]
    public async Task UT028_07_RequestToJoinAsync_SaveFailure_SkipsPublication()
    {
        // Arrange: Chuẩn bị lưu yêu cầu tham gia thất bại.
        // Act: Gọi RequestToJoinAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh giữ lỗi và không phát thông báo.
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
    [TestCategory("UT316-01")]
    public async Task UT316_01_GetOverviewAsync_SupporterOwner_MapsOwnedCircle()
    {
        // Arrange: Chuẩn bị Supporter có vòng mới chưa có thành viên.
        // Act: Gọi GetOverviewAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả đúng chủ vòng và danh sách trống.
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
    [TestCategory("UT315-01")]
    public async Task UT315_01_GetMembershipsAsync_MixedMemberships_HidesInvitedRoster()
    {
        // Arrange: Chuẩn bị có vòng chấp thuận và vòng mới được mời.
        // Act: Gọi GetMembershipsAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ hiện thành viên của vòng đã chấp thuận.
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
    [TestCategory("UT315-02")]
    public async Task UT315_02_GetMembershipsAsync_EmptyUserId_RejectsLookup()
    {
        // Arrange: Chuẩn bị mã người dùng rỗng.
        // Act: Gọi GetMembershipsAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối truy vấn vòng.
        var service = new SafetyCircleService(new SafetyCircleRepositoryStub(),
            CreateService(new NotificationRepositoryStub()));

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.GetMembershipsAsync(Guid.Empty));
    }

    [TestMethod]
    [TestCategory("UT281-01")]
    public async Task UT281_01_QueueSosClosedAsync_DeclinedSupporter_ExcludesRecipient()
    {
        // Arrange: Chuẩn bị SOS đóng có người hỗ trợ đã nhận và đã từ chối.
        // Act: Gọi QueueSosClosedAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không gửi cho người đã từ chối.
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

    private static NotificationService CreateManagedService(NotificationRepositoryStub repository, Guid staffId) =>
        new(repository, new SafetyCircleRepositoryStub(), new UserRepositoryStub(),
            new StaffRepositoryStub
            {
                Staff = [new Staff { StaffId = staffId, Position = "Administrator", Status = "active", FullName = "Admin" }]
            }, new RealtimePublisherStub(), NullLogger<NotificationService>.Instance);

    [TestMethod]
    [TestCategory("UT283-01")]
    public async Task UT283_01_SearchReceivedNotificationsAsync_StaffKeyword_NormalizesAndScopesRecipient()
    {
        // Chức năng và mục đích: Staff tìm thông báo nhận được theo từ khóa của chính mình.
        // Arrange: Administrator active, repository ghi nhận bộ lọc. Act: tìm chuỗi có khoảng trắng. Assert: từ khóa chuẩn hóa và staff ID đúng.
        var staffId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub();

        var result = await CreateManagedService(repository, staffId).SearchReceivedNotificationsAsync(
            staffId, new ReceivedNotificationQuery { Search = "  Rescue  " });

        Assert.AreEqual(0, result.TotalCount);
        Assert.AreEqual(staffId, repository.LastSearchStaffId);
        Assert.AreEqual("Rescue", repository.LastReceivedFilter?.SearchTerm);
    }

    [TestMethod]
    [TestCategory("UT283-02")]
    public async Task UT283_02_SearchReceivedNotificationsAsync_UnreadAndSender_PassesScopedFilter()
    {
        // Chức năng và mục đích: Staff lọc thông báo chưa đọc và người gửi.
        // Arrange: Administrator active. Act: lọc unread từ Dispatcher. Assert: repository nhận đúng điều kiện và staff ID.
        var staffId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub();

        await CreateManagedService(repository, staffId).SearchReceivedNotificationsAsync(
            staffId, new ReceivedNotificationQuery { ReadStatus = "unread", SenderActor = "Dispatcher" });

        Assert.AreEqual(staffId, repository.LastSearchStaffId);
        Assert.AreEqual(false, repository.LastReceivedFilter?.IsRead);
        Assert.AreEqual("dispatcher", repository.LastReceivedFilter?.SenderActor);
    }

    [TestMethod]
    [TestCategory("UT284-01")]
    public async Task UT284_01_UpdateScheduledNotificationAsync_OwnScheduledNotice_ReplacesContentAndRecipients()
    {
        // Chức năng và mục đích: người tạo sửa thông báo scheduled trước khi xử lý.
        // Arrange: Administrator tạo notice hẹn giờ cho Customer. Act: đổi tiêu đề, nội dung và giờ. Assert: lưu thay đổi, giữ đúng chủ.
        var staffId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var repository = new NotificationRepositoryStub { TargetAppUserIds = [recipientId] };
        var service = CreateManagedService(repository, staffId);
        var created = await service.CreateManagedNotificationAsync(staffId, new CreateNotificationRequest
        {
            Title = "Initial title", Content = "Initial content", TargetAudiences = ["customer"],
            RecipientScope = "all", ScheduledAt = DateTime.UtcNow.AddMinutes(10)
        });

        var updated = await service.UpdateScheduledNotificationAsync(created.NotificationId, staffId,
            new UpdateScheduledNotificationRequest
            {
                Title = "Updated title", Content = "Updated content", TargetAudiences = ["customer"],
                RecipientScope = "all", ScheduledAt = DateTime.UtcNow.AddMinutes(20)
            });

        Assert.AreEqual(created.NotificationId, updated.NotificationId);
        Assert.AreEqual("Updated title", updated.Title);
        Assert.AreEqual("Updated content", updated.Content);
        Assert.AreEqual(recipientId, repository.Added?.NotificationRecipients.Single().AppUserId);
        Assert.AreEqual(2, repository.SaveCount);
    }

    [TestMethod]
    [DataRow(-10, NotificationConstants.CredibilityHistoryTarget, DisplayName = "UT270_01_NotifyCredibilityPointChangedAsync_PositiveOrNegative_TargetsCorrectScreen")]
    [DataRow(10, NotificationConstants.CredibilityTarget, DisplayName = "UT270_02_NotifyCredibilityPointChangedAsync_PositiveOrNegative_TargetsCorrectScreen")]
    public async Task CredibilityPointChangeLinksDeductionToItsHistory(int delta, string expectedTarget)
    {
        // Arrange: Chuẩn bị tăng hoặc trừ điểm uy tín.
        // Act: Gọi NotifyCredibilityPointChangedAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh tạo liên kết đúng màn hình tương ứng.
        var repository = new NotificationRepositoryStub();
        var owner = Guid.NewGuid();
        var historyId = Guid.NewGuid();

        await CreateService(repository).NotifyCredibilityPointChangedAsync(
            Guid.NewGuid(), owner, historyId, delta, 60, "Adjustment");

        Assert.AreEqual(expectedTarget, repository.Added!.TargetType);
        Assert.AreEqual(delta < 0 ? historyId : owner, repository.Added.TargetId);
    }

    [TestMethod]
    [DataRow("report_penalty", NotificationConstants.ViolationRecordTarget, DisplayName = "UT044_05_GetNotificationDetailAsync_PenaltyNotice_ProtectsDeductionHistory")]
    [DataRow(NotificationConstants.ViolationPenaltyAppliedType, NotificationConstants.ViolationRecordTarget, DisplayName = "UT044_06_GetNotificationDetailAsync_PenaltyNotice_ProtectsDeductionHistory")]
    [DataRow(NotificationConstants.CredibilityPointChangedType, NotificationConstants.CredibilityHistoryTarget, DisplayName = "UT044_07_GetNotificationDetailAsync_PenaltyNotice_ProtectsDeductionHistory")]
    public async Task PenaltyDetailResolvesOnlyOwnDeductionAndCurrentRequestStatus(string type, string targetType)
    {
        // Arrange: Chuẩn bị thông báo về khoản trừ điểm của người nhận.
        // Act: Gọi GetNotificationDetailAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ chủ sở hữu xem được lịch sử và trạng thái yêu cầu.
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
        public Guid? LastSearchStaffId { get; private set; }
        public ReceivedNotificationFilter? LastReceivedFilter { get; private set; }

        public Task<(IReadOnlyList<NotificationRecipient> Items, int TotalCount)> SearchReceivedNotificationsAsync(
            Guid staffId, ReceivedNotificationFilter filter, CancellationToken cancellationToken = default)
        {
            LastSearchStaffId = staffId;
            LastReceivedFilter = filter;
            return Task.FromResult<(IReadOnlyList<NotificationRecipient>, int)>(([], 0));
        }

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

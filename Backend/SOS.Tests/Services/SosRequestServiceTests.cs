using System.Linq.Expressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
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
    [TestCategory("UT024-01")]
    public async Task UT024_01_CloseAsync_CloseAsyncClosesOwnedRequestIdempotently_CloseAsyncClosesOwnedRequestIdempotently()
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
        var realtime = new Mock<ISosRealtimePublisher>();
        var service = new SosRequestService(
            repository, new UserRepositoryStub(), new NotificationServiceStub(),
            new SafetyCircleRepositoryStub(), realtime: realtime.Object);
        var closedAt = DateTimeOffset.UtcNow;

        var first = await service.CloseAsync(
            ownerUserId,
            sosRequestId,
            new CloseSosRequest { ClosedAt = closedAt, ReasonCode = "safe" });
        var repeated = await service.CloseAsync(
            ownerUserId,
            sosRequestId,
            new CloseSosRequest { ClosedAt = closedAt.AddMinutes(1), ReasonCode = "safe" });

        Assert.AreEqual("resolved", first.Status);
        Assert.AreEqual("safe", first.ReasonCode);
        Assert.AreEqual("safe", repository.Entity.CloseReasonCode);
        Assert.AreEqual(first.ClosedAt, repeated.ClosedAt);
        Assert.AreEqual(1, repository.SaveChangesCallCount);
        realtime.Verify(publisher => publisher.PublishSosUpdatedAsync(
            sosRequestId,
            "resolved",
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT024-06")]
    public async Task UT024_06_CloseAsync_CloseAsyncOtherReasonCancelsActiveRescueAssignments_CloseAsyncOtherReasonCancelsActiveRescueAssignments()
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
        var rescue = new RescueRequest
        {
            RescueRequestId = Guid.NewGuid(),
            SosRequestId = sosRequestId,
            SupporterUserId = Guid.NewGuid(),
            Status = "accepted"
        };
        var rescues = new Mock<IRescueRepository>();
        rescues.Setup(item => item.GetActiveBySosAsync(
                sosRequestId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([rescue]);
        var notifications = new NotificationServiceStub();
        var service = new SosRequestService(
            repository,
            new UserRepositoryStub(),
            notifications,
            new SafetyCircleRepositoryStub(),
            rescueRepository: rescues.Object);

        var response = await service.CloseAsync(
            ownerUserId,
            sosRequestId,
            new CloseSosRequest
            {
                ReasonCode = "other",
                ReasonDetail = "A family member arrived."
            });

        Assert.AreEqual("cancelled", response.Status);
        Assert.AreEqual("other", response.ReasonCode);
        Assert.AreEqual("A family member arrived.", response.ReasonDetail);
        Assert.AreEqual("cancelled", rescue.Status);
        Assert.AreEqual("A family member arrived.", rescue.CancelReason);
        CollectionAssert.AreEqual(
            new[] { rescue.SupporterUserId },
            notifications.ClosedSosActiveSupporterIds.ToArray());
    }

    [TestMethod]
    [TestCategory("UT024-02")]
    public async Task UT024_02_CloseAsync_CloseAsyncRejectsAnotherOwner_CloseAsyncRejectsAnotherOwner()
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
    [TestCategory("UT024-03")]
    public async Task UT024_03_CloseAsync_WhenRequestDoesNotExist_ThrowsWithoutSaving()
    {
        var repository = new SosRequestRepositoryStub
        {
            Entity = new SosRequest { SosRequestId = Guid.NewGuid(), RequesterUserId = Guid.NewGuid() }
        };
        var service = CreateService(repository);

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => service.CloseAsync(
            repository.Entity.RequesterUserId, Guid.NewGuid(), new CloseSosRequest()));

        Assert.AreEqual(0, repository.SaveChangesCallCount);
    }

    [TestMethod]
    [TestCategory("UT024-04")]
    public async Task UT024_04_CloseAsync_WithEmptyRequestId_RejectsBeforeRepositoryLookup()
    {
        var repository = new SosRequestRepositoryStub
        {
            Entity = new SosRequest { SosRequestId = Guid.NewGuid(), RequesterUserId = Guid.NewGuid() }
        };
        var service = CreateService(repository);

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.CloseAsync(repository.Entity.RequesterUserId, Guid.Empty, new CloseSosRequest()));

        Assert.AreEqual("A requester and SOS request are required.", exception.Message);
        Assert.AreEqual(0, repository.GetForUpdateCallCount);
    }

    [TestMethod]
    [TestCategory("UT024-05")]
    public async Task UT024_05_CloseAsync_WithNullRequest_RejectsBeforeRepositoryLookup()
    {
        var repository = new SosRequestRepositoryStub
        {
            Entity = new SosRequest { SosRequestId = Guid.NewGuid(), RequesterUserId = Guid.NewGuid() }
        };
        var service = CreateService(repository);

        var exception = await Assert.ThrowsExactlyAsync<ArgumentNullException>(() =>
            service.CloseAsync(repository.Entity.RequesterUserId, repository.Entity.SosRequestId, null!));

        Assert.AreEqual("request", exception.ParamName);
        Assert.AreEqual(0, repository.GetForUpdateCallCount);
    }

    [TestMethod]
    [TestCategory("UT025-01")]
    public async Task UT025_01_GetActiveForMapAsync_GetActiveForMapAsyncFiltersBySupporterAndSafetyCircleAudience_GetActiveForMapAsyncFiltersBySupporterAndSafetyCircleAudience()
    {
        var viewerId = Guid.NewGuid();
        var supporterRequest = CreateActiveRequest(notifyContacts: true);
        var unacceptedSupporterRequest = CreateActiveRequest(notifyContacts: true);
        supporterRequest.RescueRequests.Add(new RescueRequest
        {
            RescueRequestId = Guid.NewGuid(),
            SosRequestId = supporterRequest.SosRequestId,
            SupporterUserId = viewerId,
            Status = "accepted"
        });
        var circleRequest = CreateActiveRequest(notifySafetyCircle: true);
        var privateRequest = CreateActiveRequest();
        var repository = new SosRequestRepositoryStub
        {
            Entity = privateRequest,
            ActiveRequests = [supporterRequest, unacceptedSupporterRequest, circleRequest, privateRequest]
        };
        var circles = new SafetyCircleRepositoryStub
        {
            ParticipantUserIds = new HashSet<Guid> { circleRequest.RequesterUserId }
        };
        var service = new SosRequestService(
            repository, new UserRepositoryStub
            {
                User = new AppUser
                {
                    AppUserId = viewerId,
                    UserType = "Supporter",
                    Status = "active",
                    SupporterStatus = "active",
                    IsAvailableForSupport = true
                }
            }, new NotificationServiceStub(), circles);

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
            new[] { supporterRequest.SosRequestId, unacceptedSupporterRequest.SosRequestId },
            dispatcherVisible.Select(item => item.SosRequestId).ToArray());
    }

    [TestMethod]
    [TestCategory("UT323-01")]
    public async Task UT323_01_GetForDispatcherMonitoringAsync_GetForDispatcherMonitoringAsyncIncludesResolvedRequests_GetForDispatcherMonitoringAsyncIncludesResolvedRequests()
    {
        var active = CreateActiveRequest(notifyContacts: true);
        var resolved = CreateActiveRequest(notifyContacts: true);
        resolved.Status = "resolved";
        var repository = new SosRequestRepositoryStub
        {
            Entity = active,
            MonitoringRequests = [active, resolved]
        };
        var service = CreateService(repository);

        var result = await service.GetForDispatcherMonitoringAsync(
            Guid.NewGuid(), AuthConstants.StaffLoginType, "Dispatcher");

        CollectionAssert.AreEquivalent(
            new[] { active.SosRequestId, resolved.SosRequestId },
            result.Select(item => item.SosRequestId).ToArray());
        Assert.AreEqual(
            "resolved",
            result.Single(item => item.SosRequestId == resolved.SosRequestId).ProgressStage);
        Assert.AreEqual(1, repository.GetMonitoringCallCount);
    }

    [TestMethod]
    [TestCategory("UT025-06")]
    public async Task UT025_06_GetActiveForMapAsync_GetActiveForMapAsyncUnavailableSupporterDoesNotSeeCommunityAudience_GetActiveForMapAsyncUnavailableSupporterDoesNotSeeCommunityAudience()
    {
        var viewerId = Guid.NewGuid();
        var request = CreateActiveRequest(notifyContacts: true);
        var repository = new SosRequestRepositoryStub
        {
            Entity = request,
            ActiveRequests = [request]
        };
        var users = new UserRepositoryStub
        {
            User = new AppUser
            {
                AppUserId = viewerId,
                UserType = "Supporter",
                Status = "active",
                SupporterStatus = "active",
                IsAvailableForSupport = false
            }
        };
        var service = new SosRequestService(
            repository, users, new NotificationServiceStub(), new SafetyCircleRepositoryStub());

        var result = await service.GetActiveForMapAsync(
            viewerId, AuthConstants.UserLoginType, "Supporter");

        Assert.HasCount(0, result);
        Assert.AreEqual(1, users.GetByIdCallCount);
    }

    [TestMethod]
    [TestCategory("UT025-02")]
    public async Task UT025_02_GetActiveForMapAsync_OwnActiveRequest_ReturnsProgressWithoutPrivateContact()
    {
        // Arrange: SOS đang hoạt động thuộc người dùng, có người hỗ trợ đã nhận và đã đến.
        var actorId = Guid.NewGuid();
        var own = CreateActiveRequest();
        own.RequesterUserId = actorId;
        own.RequesterUser.AppUserId = actorId;
        own.RequesterUser.PhoneNumber = "0909123456";
        own.RequesterUser.AvatarUrl = "https://example.test/requester.jpg";
        own.RescueRequests.Add(new RescueRequest
        {
            RescueRequestId = Guid.NewGuid(),
            SosRequestId = own.SosRequestId,
            SupporterUserId = Guid.NewGuid(),
            Status = "accepted"
        });
        own.RescueRequests.Add(new RescueRequest
        {
            RescueRequestId = Guid.NewGuid(),
            SosRequestId = own.SosRequestId,
            SupporterUserId = Guid.NewGuid(),
            Status = "cancelled"
        });
        own.RescueRequests.Add(new RescueRequest
        {
            RescueRequestId = Guid.NewGuid(),
            SosRequestId = own.SosRequestId,
            SupporterUserId = Guid.NewGuid(),
            AdditionalRescueRequestId = Guid.NewGuid(),
            Status = "arrived"
        });
        var repository = new SosRequestRepositoryStub { Entity = own, ActiveRequests = [own] };
        var service = CreateService(repository);

        // Act: chủ SOS xem yêu cầu trong phạm vi của mình.
        var result = await service.GetActiveForMapAsync(actorId, AuthConstants.UserLoginType, "Customer");

        // Assert: hiển thị tiến độ và số người hỗ trợ, không lộ liên hệ trong danh sách.
        Assert.HasCount(1, result);
        Assert.AreEqual(own.SosRequestId, result[0].SosRequestId);
        Assert.AreEqual(2, result[0].AcceptedSupporterCount);
        Assert.AreEqual("on_the_way", result[0].ProgressStage);
        Assert.IsNull(typeof(ActiveSosMapResponse).GetProperty("RequesterPhoneNumber"));
        Assert.IsNull(typeof(ActiveSosMapResponse).GetProperty("RequesterAvatarUrl"));
    }

    [TestMethod]
    [TestCategory("UT324-01")]
    public async Task UT324_01_GetMapDetailAsync_Owner_ReturnsPermittedContact()
    {
        // Arrange: SOS đang hoạt động thuộc chủ tài khoản và có thông tin liên hệ.
        var actorId = Guid.NewGuid();
        var own = CreateActiveRequest();
        own.RequesterUserId = actorId;
        own.RequesterUser.AppUserId = actorId;
        own.RequesterUser.PhoneNumber = "0909123456";
        own.RequesterUser.AvatarUrl = "https://example.test/requester.jpg";
        var repository = new SosRequestRepositoryStub { Entity = own, ActiveRequests = [own] };
        var service = CreateService(repository);

        // Act: chủ sở hữu mở chi tiết SOS.
        var result = await service.GetMapDetailAsync(
            own.SosRequestId, actorId, AuthConstants.UserLoginType, "Customer");

        // Assert: chi tiết và liên hệ được trả cho đúng chủ.
        Assert.AreEqual(own.SosRequestId, result.SosRequestId);
        Assert.AreEqual("Requester", result.RequesterName);
        Assert.AreEqual("0909123456", result.RequesterPhoneNumber);
        Assert.AreEqual("https://example.test/requester.jpg", result.RequesterAvatarUrl);
    }

    [TestMethod]
    [TestCategory("UT324-02")]
    public async Task UT324_02_GetMapDetailAsync_UnrelatedCustomer_ReturnsNotFound()
    {
        // Arrange: SOS thuộc người dùng khác.
        var request = CreateActiveRequest();
        var repository = new SosRequestRepositoryStub { Entity = request, ActiveRequests = [request] };
        var service = CreateService(repository);

        // Act/Assert: khách không liên quan không được xem chi tiết.
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.GetMapDetailAsync(
                request.SosRequestId,
                Guid.NewGuid(),
                AuthConstants.UserLoginType,
                "Customer"));
    }

    [TestMethod]
    [TestCategory("UT324-03")]
    public async Task UT324_03_GetMapDetailAsync_ClosedOwnerRequest_ReturnsNotFound()
    {
        // Arrange: chủ sở hữu có SOS đã đóng.
        var actorId = Guid.NewGuid();
        var request = CreateActiveRequest();
        request.RequesterUserId = actorId;
        request.RequesterUser.AppUserId = actorId;
        request.Status = "closed";
        var repository = new SosRequestRepositoryStub { Entity = request };
        var service = CreateService(repository);

        // Act/Assert: yêu cầu đã đóng không xuất hiện trong chi tiết SOS đang hoạt động.
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.GetMapDetailAsync(
                request.SosRequestId,
                actorId,
                AuthConstants.UserLoginType,
                "Customer"));
    }

    [TestMethod]
    [TestCategory("UT025-07")]
    public async Task UT025_07_GetActiveForMapAsync_GetActiveForMapAsyncReportsAssistingWhenSupporterHasArrived_GetActiveForMapAsyncReportsAssistingWhenSupporterHasArrived()
    {
        var actorId = Guid.NewGuid();
        var own = CreateActiveRequest();
        own.RequesterUserId = actorId;
        own.RequesterUser.AppUserId = actorId;
        own.RescueRequests.Add(new RescueRequest
        {
            RescueRequestId = Guid.NewGuid(),
            SosRequestId = own.SosRequestId,
            SupporterUserId = Guid.NewGuid(),
            Status = "arrived"
        });
        var repository = new SosRequestRepositoryStub { Entity = own, ActiveRequests = [own] };
        var service = CreateService(repository);

        var result = await service.GetActiveForMapAsync(
            actorId, AuthConstants.UserLoginType, "Customer");

        Assert.HasCount(1, result);
        Assert.AreEqual("assisting", result[0].ProgressStage);
    }

    [TestMethod]
    [TestCategory("UT025-03")]
    public async Task UT025_03_GetActiveForMapAsync_WithEmptyActorId_RejectsBeforeRepositoryLookup()
    {
        var entity = CreateActiveRequest();
        var repository = new SosRequestRepositoryStub { Entity = entity, ActiveRequests = [entity] };
        var service = CreateService(repository);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.GetActiveForMapAsync(Guid.Empty, AuthConstants.UserLoginType, "Customer"));

        Assert.AreEqual(0, repository.GetActiveCallCount);
    }

    [TestMethod]
    [TestCategory("UT025-04")]
    public async Task UT025_04_GetActiveForMapAsync_WithLatestLocation_UsesLatestCoordinatesAndTimestamp()
    {
        var actorId = Guid.NewGuid();
        var request = CreateActiveRequest();
        request.RequesterUserId = actorId;
        request.RequesterUser.AppUserId = actorId;
        request.Location = new Point(106.1, 10.1) { SRID = 4326 };
        request.LocationCapturedAt = DateTime.SpecifyKind(new DateTime(2026, 1, 1), DateTimeKind.Utc);
        request.LastLocation = new Point(106.9, 10.9) { SRID = 4326 };
        request.LastLocationCapturedAt = DateTime.SpecifyKind(new DateTime(2026, 1, 2), DateTimeKind.Utc);
        var repository = new SosRequestRepositoryStub { Entity = request, ActiveRequests = [request] };
        var service = CreateService(repository);

        var result = await service.GetActiveForMapAsync(
            actorId, AuthConstants.UserLoginType, "Customer");

        Assert.HasCount(1, result);
        Assert.AreEqual(10.9, result[0].Latitude);
        Assert.AreEqual(106.9, result[0].Longitude);
        Assert.AreEqual(new DateTimeOffset(request.LastLocationCapturedAt.Value), result[0].LocationCapturedAt);
    }

    [TestMethod]
    [TestCategory("UT025-05")]
    public async Task UT025_05_GetActiveForMapAsync_ForMapModeratorWithoutAudience_ReturnsEmptyWithoutParticipantLookup()
    {
        var request = CreateActiveRequest();
        var repository = new SosRequestRepositoryStub { Entity = request, ActiveRequests = [request] };
        var circles = new SafetyCircleRepositoryStub();
        var service = new SosRequestService(
            repository, new UserRepositoryStub(), new NotificationServiceStub(), circles);

        var result = await service.GetActiveForMapAsync(
            Guid.NewGuid(), AuthConstants.StaffLoginType, "MapModerator");

        Assert.HasCount(0, result);
        Assert.AreEqual(0, circles.ParticipantLookupCallCount);
        Assert.AreEqual(1, repository.GetActiveCallCount);
    }

    [TestMethod]
    [TestCategory("UT325-04")]
    public async Task UT325_04_GetTrackingForDispatcherAsync_GetTrackingForDispatcherAsyncReturnsRequesterAndSupporterProgress_GetTrackingForDispatcherAsyncReturnsRequesterAndSupporterProgress()
    {
        var request = CreateActiveRequest(notifyContacts: true);
        request.MessageSnapshot = "Need medical assistance";
        request.LastLocation = new Point(106.72, 10.78) { SRID = 4326 };
        request.LastLocationCapturedAt = DateTime.SpecifyKind(
            new DateTime(2026, 11, 11, 8, 30, 0), DateTimeKind.Utc);
        var supporterLocationCapturedAt = DateTime.SpecifyKind(
            new DateTime(2026, 11, 11, 8, 31, 0), DateTimeKind.Utc);
        var additionalRequestId = Guid.NewGuid();
        var requestingRescueRequestId = Guid.NewGuid();
        request.AdditionalRescueRequests.Add(new AdditionalRescueRequest
        {
            AdditionalRescueRequestId = additionalRequestId,
            SosRequestId = request.SosRequestId,
            RequestingRescueRequestId = requestingRescueRequestId,
            RequestingSupporterUserId = Guid.NewGuid(),
            Reason = "Need lifting assistance",
            RequestedSupporterCount = 2,
            AcceptedSupporterCount = 1,
            Status = "active",
            CreatedAt = DateTime.UtcNow.AddMinutes(-4),
            ExpiresAt = DateTime.UtcNow.AddMinutes(11)
        });
        request.RescueRequests.Add(new RescueRequest
        {
            RescueRequestId = Guid.NewGuid(),
            SosRequestId = request.SosRequestId,
            SupporterUserId = Guid.NewGuid(),
            AdditionalRescueRequestId = additionalRequestId,
            Status = "en_route",
            AssignedAt = DateTime.UtcNow.AddMinutes(-3),
            RespondedAt = DateTime.UtcNow.AddMinutes(-2),
            SupporterUser = new AppUser
            {
                AppUserId = Guid.NewGuid(),
                FullName = "Tran Minh",
                AvatarUrl = "https://example.test/supporter.jpg",
                PhoneNumber = "0909123456",
                SupportLocation = new Point(106.71, 10.77) { SRID = 4326 },
                SupportLocationCapturedAt = supporterLocationCapturedAt
            }
        });
        var repository = new SosRequestRepositoryStub { Entity = request };
        var service = CreateService(repository);

        var result = await service.GetTrackingForDispatcherAsync(
            request.SosRequestId,
            AuthConstants.StaffLoginType,
            "Dispatcher");

        Assert.AreEqual(request.SosRequestId, result.SosRequestId);
        Assert.AreEqual("Requester", result.RequesterName);
        Assert.AreEqual(10.78, result.Latitude);
        Assert.AreEqual(106.72, result.Longitude);
        Assert.HasCount(1, result.Supporters);
        Assert.AreEqual("en_route", result.Supporters[0].Status);
        Assert.AreEqual(additionalRequestId, result.Supporters[0].AdditionalRescueRequestId);
        Assert.AreEqual("https://example.test/supporter.jpg", result.Supporters[0].SupporterAvatarUrl);
        Assert.AreEqual("0909123456", result.Supporters[0].SupporterPhoneNumber);
        Assert.AreEqual(10.77, result.Supporters[0].Latitude);
        Assert.AreEqual(106.71, result.Supporters[0].Longitude);
        Assert.HasCount(1, result.AdditionalRescueRequests);
        Assert.AreEqual(additionalRequestId,
            result.AdditionalRescueRequests[0].AdditionalRescueRequestId);
        Assert.AreEqual(requestingRescueRequestId,
            result.AdditionalRescueRequests[0].RequestingRescueRequestId);
        Assert.AreEqual("Need lifting assistance", result.AdditionalRescueRequests[0].Reason);
        Assert.AreEqual(1, result.AdditionalRescueRequests[0].AcceptedSupporterCount);
        Assert.AreEqual(2, result.AdditionalRescueRequests[0].RequestedSupporterCount);
    }

    [TestMethod]
    [TestCategory("UT326-01")]
    public async Task UT326_01_GetTrackingForRequesterAsync_GetTrackingForRequesterAsyncReturnsOnlyOwnedActiveRequest_GetTrackingForRequesterAsyncReturnsOnlyOwnedActiveRequest()
    {
        var request = CreateActiveRequest(notifyContacts: false);
        var repository = new SosRequestRepositoryStub { Entity = request };
        var service = CreateService(repository);

        var result = await service.GetTrackingForRequesterAsync(
            request.SosRequestId,
            request.RequesterUserId);

        Assert.AreEqual(request.SosRequestId, result.SosRequestId);
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.GetTrackingForRequesterAsync(
                request.SosRequestId,
                Guid.NewGuid()));
    }

    [TestMethod]
    [TestCategory("UT325-01")]
    public async Task UT325_01_GetTrackingForDispatcherAsync_GetTrackingForDispatcherAsyncDoesNotExposeLocationAfterAssignmentEnds_GetTrackingForDispatcherAsyncDoesNotExposeLocationAfterAssignmentEnds()
    {
        var request = CreateActiveRequest(notifyContacts: true);
        request.RescueRequests.Add(new RescueRequest
        {
            RescueRequestId = Guid.NewGuid(),
            SosRequestId = request.SosRequestId,
            SupporterUserId = Guid.NewGuid(),
            Status = "completed",
            AssignedAt = DateTime.UtcNow.AddMinutes(-10),
            CompletedAt = DateTime.UtcNow,
            SupporterUser = new AppUser
            {
                AppUserId = Guid.NewGuid(),
                FullName = "Le Anh",
                SupportLocation = new Point(106.8, 10.8) { SRID = 4326 },
                SupportLocationCapturedAt = DateTime.UtcNow
            }
        });
        var service = CreateService(new SosRequestRepositoryStub { Entity = request });

        var result = await service.GetTrackingForDispatcherAsync(
            request.SosRequestId,
            AuthConstants.StaffLoginType,
            "Dispatcher");

        Assert.IsNull(result.Supporters[0].Latitude);
        Assert.IsNull(result.Supporters[0].Longitude);
        Assert.IsNull(result.Supporters[0].LocationCapturedAt);
    }

    [TestMethod]
    [TestCategory("UT325-03")]
    public async Task UT325_03_GetTrackingForDispatcherAsync_GetTrackingForDispatcherAsyncRejectsNonDispatcher_GetTrackingForDispatcherAsyncRejectsNonDispatcher()
    {
        var request = CreateActiveRequest();
        var repository = new SosRequestRepositoryStub { Entity = request };
        var service = CreateService(repository);

        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.GetTrackingForDispatcherAsync(
                request.SosRequestId,
                AuthConstants.UserLoginType,
                "Supporter"));

        Assert.AreEqual(0, repository.GetTrackingCallCount);
    }

    [TestMethod]
    [TestCategory("UT325-02")]
    public async Task UT325_02_GetTrackingForDispatcherAsync_GetTrackingForDispatcherAsyncHidesRequestOutsideDispatcherAudience_GetTrackingForDispatcherAsyncHidesRequestOutsideDispatcherAudience()
    {
        var request = CreateActiveRequest(notifyContacts: false);
        var repository = new SosRequestRepositoryStub { Entity = request };
        var service = CreateService(repository);

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.GetTrackingForDispatcherAsync(
                request.SosRequestId,
                AuthConstants.StaffLoginType,
                "Dispatcher"));

        Assert.AreEqual(1, repository.GetTrackingCallCount);
    }

    [TestMethod]
    [TestCategory("UT023-02")]
    public async Task UT023_02_CreateAsync_CreateAsyncForwardsConfiguredNotificationAudiences_CreateAsyncForwardsConfiguredNotificationAudiences()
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

    [TestMethod]
    [TestCategory("UT023-03")]
    public async Task UT023_03_CreateAsync_WhenRequesterDoesNotExist_ThrowsBeforeSosLookup()
    {
        var entity = CreateActiveRequest();
        var repository = new SosRequestRepositoryStub { Entity = entity };
        var service = CreateService(repository, new UserRepositoryStub());

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => service.CreateAsync(
            Guid.NewGuid(), ValidCreateRequest(Guid.NewGuid())));

        Assert.AreEqual(0, repository.GetByRequestIdCallCount);
    }

    [TestMethod]
    [TestCategory("UT023-04")]
    public async Task UT023_04_CreateAsync_WhenClientRequestBelongsToAnotherUser_RejectsWithoutAdding()
    {
        var actorId = Guid.NewGuid();
        var entity = CreateActiveRequest();
        var repository = new SosRequestRepositoryStub { Entity = entity };
        var service = CreateService(repository, new UserRepositoryStub
        {
            User = new AppUser { AppUserId = actorId, FullName = "Actor" }
        });

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.CreateAsync(actorId, ValidCreateRequest(entity.SosRequestId)));

        Assert.AreEqual("The SOS request ID is already owned by another user.", exception.Message);
        Assert.AreEqual(0, repository.AddIdempotentCallCount);
    }

    [TestMethod]
    [TestCategory("UT023-01")]
    public async Task UT023_01_CreateAsync_WithNewClientRequest_PersistsPendingSosWithoutNotification()
    {
        var actorId = Guid.NewGuid();
        var repository = new SosRequestRepositoryStub
        {
            Entity = CreateActiveRequest(),
            ReturnExistingByRequestId = false
        };
        var notifications = new NotificationServiceStub();
        var realtime = new Mock<ISosRealtimePublisher>();
        var service = new SosRequestService(repository, new UserRepositoryStub
        {
            User = new AppUser
            {
                AppUserId = actorId, FullName = "Actor",
                NotifyContacts = false, NotifySafetyCircle = false
            }
        }, notifications, new SafetyCircleRepositoryStub(), realtime: realtime.Object);
        var request = ValidCreateRequest(Guid.NewGuid());

        var result = await service.CreateAsync(actorId, request);

        Assert.IsTrue(result.Created);
        Assert.AreEqual(request.ClientRequestId, result.SosRequestId);
        Assert.AreEqual(1, repository.AddIdempotentCallCount);
        Assert.AreEqual(0, notifications.SosNotificationCount);
        realtime.Verify(publisher => publisher.PublishSosUpdatedAsync(
            request.ClientRequestId,
            "pending",
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT023-05")]
    public async Task UT023_05_CreateAsync_WithEmptyClientRequestId_RejectsBeforeRepositoryLookup()
    {
        var repository = new SosRequestRepositoryStub { Entity = CreateActiveRequest() };
        var users = new UserRepositoryStub();
        var service = CreateService(repository, users);
        var request = ValidCreateRequest(Guid.Empty);

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.CreateAsync(Guid.NewGuid(), request));

        Assert.AreEqual("request", exception.ParamName);
        Assert.AreEqual(0, users.GetByIdCallCount);
        Assert.AreEqual(0, repository.GetByRequestIdCallCount);
    }

    [TestMethod]
    [TestCategory("UT023-06")]
    public async Task UT023_06_CreateAsync_WithWhitespaceMessage_RejectsBeforeRepositoryLookup()
    {
        var repository = new SosRequestRepositoryStub { Entity = CreateActiveRequest() };
        var users = new UserRepositoryStub();
        var service = CreateService(repository, users);
        var request = new CreateSosRequest
        {
            ClientRequestId = Guid.NewGuid(),
            MessageSnapshot = "   ",
            Latitude = 10.77,
            Longitude = 106.7,
            DangerLevel = "high"
        };

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.CreateAsync(Guid.NewGuid(), request));

        Assert.AreEqual("request", exception.ParamName);
        Assert.AreEqual(0, users.GetByIdCallCount);
        Assert.AreEqual(0, repository.GetByRequestIdCallCount);
    }

    [TestMethod]
    [TestCategory("UT023-07")]
    public async Task UT023_07_CreateAsync_WithMalformedExistingSettings_UsesRequesterAudienceFallback()
    {
        var requesterId = Guid.NewGuid();
        var entity = CreateActiveRequest();
        entity.RequesterUserId = requesterId;
        entity.SettingsSnapshot = "{ malformed";
        entity.MessageSnapshot = "Help";
        var repository = new SosRequestRepositoryStub { Entity = entity };
        var notifications = new NotificationServiceStub();
        var service = new SosRequestService(repository, new UserRepositoryStub
        {
            User = new AppUser
            {
                AppUserId = requesterId, FullName = "Requester",
                NotifyContacts = true, NotifySafetyCircle = false
            }
        }, notifications, new SafetyCircleRepositoryStub());

        var result = await service.CreateAsync(
            requesterId, ValidCreateRequest(entity.SosRequestId));

        Assert.IsFalse(result.Created);
        Assert.AreEqual(1, notifications.SosNotificationCount);
        Assert.IsTrue(notifications.NotifySupportersAndDispatchers);
        Assert.IsFalse(notifications.NotifySafetyCircle);
        Assert.AreEqual(0, repository.AddIdempotentCallCount);
    }

    [TestMethod]
    [TestCategory("UT023-08")]
    public async Task UT023_08_CreateAsync_WhenNotificationFails_PropagatesAfterCreation()
    {
        var requesterId = Guid.NewGuid();
        var repository = new SosRequestRepositoryStub
        {
            Entity = CreateActiveRequest(),
            ReturnExistingByRequestId = false
        };
        var notifications = new NotificationServiceStub
        {
            Failure = new InvalidOperationException("notification unavailable")
        };
        var service = new SosRequestService(repository, new UserRepositoryStub
        {
            User = new AppUser
            {
                AppUserId = requesterId, FullName = "Requester",
                NotifyContacts = true, NotifySafetyCircle = false
            }
        }, notifications, new SafetyCircleRepositoryStub());

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.CreateAsync(requesterId, ValidCreateRequest(Guid.NewGuid())));

        Assert.AreEqual("notification unavailable", exception.Message);
        Assert.AreEqual(1, repository.AddIdempotentCallCount);
        Assert.AreEqual(1, notifications.SosNotificationCount);
    }

    private static CreateSosRequest ValidCreateRequest(Guid requestId) => new()
    {
        ClientRequestId = requestId, MessageSnapshot = "Help",
        Latitude = 10.77, Longitude = 106.7, DangerLevel = "high"
    };

    private static SosRequestService CreateService(SosRequestRepositoryStub repository,
        UserRepositoryStub? users = null) => new(repository, users ?? new UserRepositoryStub(),
        new NotificationServiceStub(), new SafetyCircleRepositoryStub());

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
        public IReadOnlyList<SosRequest> MonitoringRequests { get; init; } = [];
        public int SaveChangesCallCount { get; private set; }
        public int GetForUpdateCallCount { get; private set; }
        public int GetActiveCallCount { get; private set; }
        public int GetMonitoringCallCount { get; private set; }
        public int GetByRequestIdCallCount { get; private set; }
        public int GetTrackingCallCount { get; private set; }
        public int AddIdempotentCallCount { get; private set; }
        public bool ReturnExistingByRequestId { get; init; } = true;

        public Task<SosRequest?> GetByRequestIdAsync(
            Guid sosRequestId,
            CancellationToken cancellationToken = default)
        {
            GetByRequestIdCallCount++;
            return Task.FromResult<SosRequest?>(ReturnExistingByRequestId ? Entity : null);
        }

        public Task<SosRequest?> GetTrackingAsync(
            Guid sosRequestId,
            CancellationToken cancellationToken = default)
        {
            GetTrackingCallCount++;
            return Task.FromResult<SosRequest?>(
                Entity.SosRequestId == sosRequestId ? Entity : null);
        }

        public Task<IReadOnlyList<AdditionalRescueRequest>> GetAdditionalRescueRequestsAsync(
            int limit,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AdditionalRescueRequest>>([]);

        public Task<IReadOnlyList<SosRequest>> GetActiveAsync(
            CancellationToken cancellationToken = default)
        {
            GetActiveCallCount++;
            return Task.FromResult(ActiveRequests);
        }

        public Task<IReadOnlyList<SosRequest>> GetMonitoringAsync(
            CancellationToken cancellationToken = default)
        {
            GetMonitoringCallCount++;
            return Task.FromResult(MonitoringRequests);
        }

        public Task<SosRequest?> GetForUpdateAsync(
            Guid sosRequestId,
            CancellationToken cancellationToken = default)
        {
            GetForUpdateCallCount++;
            return Task.FromResult(Entity.SosRequestId == sosRequestId ? Entity : null);
        }

        public Task<bool> TryUpdateLocationAsync(
            Guid sosRequestId, Guid requesterUserId, Point location, decimal? accuracyM,
            DateTime capturedAt, CancellationToken cancellationToken = default)
        {
            var updated = Entity.SosRequestId == sosRequestId &&
                Entity.RequesterUserId == requesterUserId &&
                Entity.Status is "pending" or "active" or "pending_confirmation" &&
                (Entity.LastLocationCapturedAt ?? Entity.LocationCapturedAt) < capturedAt;
            if (updated)
            {
                Entity.LastLocation = location;
                Entity.LastLocationCapturedAt = capturedAt;
                Entity.LocationAccuracyM = accuracyM;
            }
            return Task.FromResult(updated);
        }

        public Task<(SosRequest Entity, bool Created)> AddIdempotentAsync(
            SosRequest entity,
            CancellationToken cancellationToken = default)
        {
            AddIdempotentCallCount++;
            return Task.FromResult((entity, true));
        }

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
        public int ParticipantLookupCallCount { get; private set; }

        public Task<IReadOnlySet<Guid>> GetAcceptedParticipantUserIdsAsync(
            Guid userId, CancellationToken cancellationToken = default)
        {
            ParticipantLookupCallCount++;
            return Task.FromResult(ParticipantUserIds);
        }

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
        public int GetByIdCallCount { get; private set; }

        public override Task<AppUser?> GetByIdAsync(
            object[] keyValues,
            CancellationToken cancellationToken = default)
        {
            GetByIdCallCount++;
            return Task.FromResult(User);
        }

        public Task<IReadOnlyList<AppUser>> GetUsersAsync(string? role, string? status, string? search, bool? ekyc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<AppUser>>([]);
        public IQueryable<AppUser> GetUsersQuery() => Array.Empty<AppUser>().AsQueryable();
        public Task<AppUser?> GetDetailByCodeAsync(string code, CancellationToken cancellationToken = default) => Task.FromResult<AppUser?>(null);
    }

    private sealed class NotificationServiceStub : INotificationService
    {
        public Exception? Failure { get; init; }
        public int SosNotificationCount { get; private set; }
        public Guid SosRequestId { get; private set; }
        public string? RequesterName { get; private set; }
        public string? RequesterPhoneNumber { get; private set; }
        public string? SosContent { get; private set; }
        public bool NotifySupportersAndDispatchers { get; private set; }
        public bool NotifySafetyCircle { get; private set; }
        public IReadOnlyCollection<Guid> ClosedSosActiveSupporterIds { get; private set; } = [];

        public Task QueueSosClosedAsync(
            Guid requesterId,
            Guid sosRequestId,
            string reasonCode,
            string reason,
            IReadOnlyCollection<Guid>? activeSupporterIds = null,
            CancellationToken cancellationToken = default)
        {
            ClosedSosActiveSupporterIds = activeSupporterIds ?? [];
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<NotificationResponse>> GetUserNotificationsAsync(
            Guid actorId, string loginType, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<NotificationResponse>>([]);

        public Task<NotificationPageResponse<NotificationResponse>> SearchReceivedNotificationsAsync(
            Guid staffId, ReceivedNotificationQuery query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new NotificationPageResponse<NotificationResponse>
            {
                Items = [],
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = 0,
                TotalPages = 0
            });

        public Task<NotificationDetailResponse?> GetNotificationDetailAsync(
            Guid notificationId, Guid actorId, string loginType,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<NotificationDetailResponse?>(null);

        public Task DeleteNotificationAsync(
            Guid notificationId, Guid actorId, string loginType,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<CreatedNotificationResponse> CreateManagedNotificationAsync(
            Guid staffId, CreateNotificationRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<CreatedNotificationResponse>> GetCreatedNotificationsAsync(
            Guid staffId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CreatedNotificationResponse>>([]);

        public Task<NotificationPageResponse<CreatedNotificationResponse>> SearchCreatedNotificationsAsync(
            Guid staffId, CreatedNotificationQuery query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new NotificationPageResponse<CreatedNotificationResponse>
            {
                Items = [],
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = 0,
                TotalPages = 0
            });

        public Task<CreatedNotificationResponse?> GetCreatedNotificationAsync(
            Guid notificationId, Guid staffId, CancellationToken cancellationToken = default) =>
            Task.FromResult<CreatedNotificationResponse?>(null);

        public Task DeleteCreatedNotificationAsync(
            Guid notificationId, Guid staffId,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<CreatedNotificationResponse> UpdateScheduledNotificationAsync(
            Guid notificationId, Guid staffId, UpdateScheduledNotificationRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task RegisterPushTokenAsync(
            Guid actorId, string loginType, Guid sessionId, RegisterPushTokenRequest request,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ProcessDueScheduledNotificationsAsync(
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<NotificationResponse> QueueSafetyCircleRequestAsync(
            Guid requesterId, Guid ownerUserId, Guid circleMemberId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<NotificationResponse> QueueSafetyCircleRequestResultAsync(
            Guid ownerUserId, Guid requesterId, Guid circleMemberId, bool approved,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<UserNotificationDelivery>> QueueSafetyCircleMemberJoinedAsync(
            Guid ownerUserId, Guid memberUserId, Guid circleMemberId,
            string memberName, string circleName,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<NotificationResponse> QueueSafetyCircleMemberRemovedAsync(
            Guid ownerUserId, Guid removedUserId, Guid circleMemberId,
            string ownerName, string circleName, DateTime removedAt,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task PublishUserNotificationAsync(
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
            if (Failure is not null) throw Failure;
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

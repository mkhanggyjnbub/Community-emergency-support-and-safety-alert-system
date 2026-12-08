using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NetTopologySuite.Geometries;
using SOS.BLL.Exceptions;
using SOS.BLL.DTOs.Rescue;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;

namespace SOS.Tests.Services;

[TestClass]
public sealed class RescueServiceTests
{
    [TestMethod]
    [TestCategory("UT306-03")]
    public async Task UT306_03_GetAvailableAsync_AvailableSos_HidesRequesterDetails()
    {
        // Chức năng và mục đích: Supporter xem SOS khả dụng mà chưa được lộ danh tính người gọi.
        // Arrange: SOS pending và Supporter có vị trí. Act: xem yêu cầu. Assert: có khoảng cách thô, không lộ tên hay tọa độ chính xác.
        var supporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        var notifications = new Mock<INotificationRepository>();
        var staleAssignment = new RescueRequest
        {
            RescueRequestId = Guid.CreateVersion7(),
            SosRequestId = Guid.CreateVersion7(),
            SupporterUserId = supporterId,
            Status = "accepted",
            SosRequest = new SosRequest { Status = "resolved" }
        };
        rescues.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((System.Linq.Expressions.Expression<Func<RescueRequest, bool>> predicate,
                CancellationToken _) => predicate.Compile()(staleAssignment)
                    ? staleAssignment
                    : null);
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                UserType = "Supporter",
                Status = "active",
                SupporterStatus = "active",
                IsAvailableForSupport = true,
                SupportLocation = new Point(106.70, 10.77) { SRID = 4326 }
            });
        notifications.Setup(repository => repository.GetNotificationsByRecipientAsync(
                supporterId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NotificationRecipient
            {
                AppUserId = supporterId,
                Notification = new Notification
                {
                    NotificationType = "sos_alert",
                    TargetType = "sos_request",
                    TargetId = sosId
                }
            }]);
        sosRequests.Setup(repository => repository.GetActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new SosRequest
            {
                SosRequestId = sosId,
                RequesterUserId = requesterId,
                RequesterUser = new AppUser { AppUserId = requesterId, FullName = "Hidden requester" },
                Location = new Point(106.705, 10.775) { SRID = 4326 },
                LocationCapturedAt = DateTime.UtcNow,
                DangerLevel = "high",
                Status = "pending",
                TriggeredAt = DateTime.UtcNow
            }]);
        rescues.Setup(repository => repository.GetPageAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, object>>>(),
                1, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<RescueRequest>(), 0));
        var service = new RescueService(
            rescues.Object, sosRequests.Object, users.Object, notifications.Object, TimeProvider.System);

        var result = await service.GetAvailableAsync(supporterId);

        Assert.HasCount(1, result);
        Assert.AreEqual("Within 1 km", result[0].DistanceBand);
        Assert.IsNull(typeof(SOS.BLL.DTOs.Rescue.AvailableRescueResponse).GetProperty("RequesterName"));
        Assert.IsNull(typeof(SOS.BLL.DTOs.Rescue.AvailableRescueResponse).GetProperty("Latitude"));
    }

    [TestMethod]
    [TestCategory("UT306-01")]
    public async Task UT306_01_GetAvailableAsync_StaleOwnSos_ExcludesRequest()
    {
        // Arrange: Chuẩn bị thông báo cũ trỏ đến SOS của chính người hỗ trợ.
        // Act: Gọi GetAvailableAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh loại yêu cầu của chính mình khỏi danh sách.
        var supporterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        var notifications = new Mock<INotificationRepository>();
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                UserType = "Supporter",
                Status = "active",
                SupporterStatus = "active",
                IsAvailableForSupport = true,
                SupportLocation = new Point(106.70, 10.77) { SRID = 4326 }
            });
        notifications.Setup(repository => repository.GetNotificationsByRecipientAsync(
                supporterId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NotificationRecipient
            {
                AppUserId = supporterId,
                Notification = new Notification
                {
                    NotificationType = "sos_alert",
                    TargetType = "sos_request",
                    TargetId = sosId
                }
            }]);
        sosRequests.Setup(repository => repository.GetActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new SosRequest
            {
                SosRequestId = sosId,
                RequesterUserId = supporterId,
                RequesterUser = new AppUser { AppUserId = supporterId, FullName = "Same Supporter" },
                Location = new Point(106.705, 10.775) { SRID = 4326 },
                LocationCapturedAt = DateTime.UtcNow,
                DangerLevel = "high",
                Status = "pending",
                TriggeredAt = DateTime.UtcNow
            }]);
        rescues.Setup(repository => repository.GetPageAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, object>>>(),
                1, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<RescueRequest>(), 0));
        var service = new RescueService(
            rescues.Object, sosRequests.Object, users.Object, notifications.Object, TimeProvider.System);

        var result = await service.GetAvailableAsync(supporterId);

        Assert.IsEmpty(result);
    }

    [TestMethod]
    [TestCategory("UT306-02")]
    public async Task UT306_02_GetAvailableAsync_BusySupporter_ReturnsCurrentAssignment()
    {
        // Arrange: Chuẩn bị người hỗ trợ đang có nhiệm vụ.
        // Act: Gọi GetAvailableAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ trả nhiệm vụ hiện tại.
        var supporterId = Guid.CreateVersion7();
        var currentSosId = Guid.CreateVersion7();
        var otherSosId = Guid.CreateVersion7();
        var currentRescueId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        var notifications = new Mock<INotificationRepository>();
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                UserType = "Supporter",
                Status = "active",
                SupporterStatus = "active",
                IsAvailableForSupport = true,
                SupportLocation = new Point(106.70, 10.77) { SRID = 4326 }
            });
        var busy = new RescueRequest
        {
            RescueRequestId = currentRescueId,
            SosRequestId = currentSosId,
            SupporterUserId = supporterId,
            Status = "accepted",
            AssignedAt = DateTime.UtcNow
        };
        rescues.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(busy);
        rescues.Setup(repository => repository.GetPageAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, object>>>(),
                1, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<RescueRequest> { busy }, 1));
        notifications.Setup(repository => repository.GetNotificationsByRecipientAsync(
                supporterId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { currentSosId, otherSosId }.Select(id => new NotificationRecipient
            {
                AppUserId = supporterId,
                Notification = new Notification
                {
                    NotificationType = "sos_alert",
                    TargetType = "sos_request",
                    TargetId = id
                }
            }).ToArray());
        sosRequests.Setup(repository => repository.GetActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { currentSosId, otherSosId }.Select(id => new SosRequest
            {
                SosRequestId = id,
                RequesterUserId = Guid.CreateVersion7(),
                RequesterUser = new AppUser { FullName = "Requester" },
                Location = new Point(106.705, 10.775) { SRID = 4326 },
                LocationCapturedAt = DateTime.UtcNow,
                DangerLevel = "high",
                Status = "active",
                TriggeredAt = DateTime.UtcNow
            }).ToArray());
        var service = new RescueService(
            rescues.Object, sosRequests.Object, users.Object, notifications.Object, TimeProvider.System);

        var result = await service.GetAvailableAsync(supporterId);

        Assert.HasCount(1, result);
        Assert.AreEqual(currentSosId, result[0].SosRequestId);
        Assert.AreEqual(currentRescueId, result[0].RescueRequestId);
    }

    [TestMethod]
    [TestCategory("UT307-01")]
    public async Task UT307_01_GetDetailAsync_OwnAssignment_ReturnsProtectedDetails()
    {
        // Chức năng và mục đích: xem chi tiết SOS khi Supporter sở hữu nhiệm vụ.
        // Arrange: nhiệm vụ accepted thuộc Supporter. Act: xem chi tiết. Assert: đúng liên hệ người gọi và truy vấn giới hạn theo chủ.
        var supporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var now = DateTime.UtcNow;
        var rescues = new Mock<IRescueRepository>();
        rescues.Setup(repository => repository.GetDetailAsync(
                rescueId, supporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueRequest
            {
                RescueRequestId = rescueId,
                SosRequestId = sosId,
                SupporterUserId = supporterId,
                Status = "accepted",
                AssignedAt = now,
                RespondedAt = now,
                SosRequest = new SosRequest
                {
                    SosRequestId = sosId,
                    RequesterUserId = requesterId,
                    RequesterUser = new AppUser
                    {
                        AppUserId = requesterId,
                        FullName = "Requester",
                        PhoneNumber = "0901234567"
                    },
                    MessageSnapshot = "Need medical help",
                    Location = new Point(106.7, 10.77) { SRID = 4326 },
                    LocationCapturedAt = now,
                    DangerLevel = "high",
                    Status = "active",
                    TriggeredAt = now.AddMinutes(-2)
                }
            });
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var detail = await service.GetDetailAsync(supporterId, rescueId);

        Assert.AreEqual("Requester", detail.RequesterName);
        Assert.AreEqual("0901234567", detail.RequesterPhoneNumber);
        Assert.AreEqual("Need medical help", detail.Message);
        Assert.AreEqual(10.77, detail.Latitude, 0.0001);
        rescues.Verify(repository => repository.GetDetailAsync(
            rescueId, supporterId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    // Thiết kế nghiệm thu: UTD-15.02-01 (tác động thấp).
    [TestCategory("UT151-01")]
    public async Task UT151_01_GetHistoryAsync_SecondPage_MapsSosDetails()
    {
        // Chức năng và mục đích: xem trang lịch sử cứu hộ của Supporter.
        // Arrange: repository trả trang 2 của 11 nhiệm vụ. Act: xem lịch sử. Assert: đúng tổng, phân trang và vị trí SOS cuối.
        var supporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var assignedAt = new DateTime(2026, 11, 3, 8, 30, 0, DateTimeKind.Utc);
        var rescues = new Mock<IRescueRepository>();
        rescues.Setup(repository => repository.GetHistoryAsync(
                supporterId, 2, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<RescueRequest>
            {
                new()
                {
                    RescueRequestId = rescueId,
                    SosRequestId = sosId,
                    SupporterUserId = supporterId,
                    Status = "completed",
                    AssignedAt = assignedAt,
                    RespondedAt = assignedAt.AddMinutes(1),
                    CompletedAt = assignedAt.AddMinutes(20),
                    SosRequest = new SosRequest
                    {
                        SosRequestId = sosId,
                        RequesterUserId = requesterId,
                        MessageSnapshot = "Need medical help",
                        DangerLevel = "high",
                        Status = "resolved",
                        Location = new Point(106.7, 10.77) { SRID = 4326 },
                        LocationCapturedAt = assignedAt.AddMinutes(-2),
                        LastLocation = new Point(106.72, 10.79) { SRID = 4326 },
                        LastLocationCapturedAt = assignedAt.AddMinutes(18),
                        TriggeredAt = assignedAt.AddMinutes(-2),
                        RequesterUser = new AppUser
                        {
                            AppUserId = requesterId,
                            FullName = "Requester",
                            AvatarUrl = "https://example.test/avatar.png"
                        }
                    }
                }
            }, 11));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var response = await service.GetHistoryAsync(supporterId, 2, 10);

        Assert.AreEqual(11, response.TotalCount);
        Assert.AreEqual(2, response.Page);
        Assert.AreEqual(2, response.TotalPages);
        Assert.HasCount(1, response.Items);
        var item = response.Items[0];
        Assert.AreEqual(rescueId, item.RescueRequestId);
        Assert.AreEqual(requesterId, item.RequesterUserId);
        Assert.AreEqual("Requester", item.RequesterName);
        Assert.AreEqual("completed", item.RescueStatus);
        Assert.AreEqual(10.79, item.Latitude, 0.0001);
        Assert.AreEqual(106.72, item.Longitude, 0.0001);
        Assert.AreEqual(
            assignedAt.AddMinutes(18),
            item.LocationCapturedAt.UtcDateTime);
    }

    [TestMethod]
    // Thiết kế nghiệm thu: UTD-15.02-02 (tác động thấp).
    [TestCategory("UT151-02")]
    public async Task UT151_02_GetHistoryAsync_InvalidPagination_RejectsBeforeQuery()
    {
        // Chức năng và mục đích: kiểm tra giới hạn phân trang lịch sử.
        // Arrange: page/size không hợp lệ. Act: xem lịch sử. Assert: từ chối trước khi truy vấn repository.
        var rescues = new Mock<IRescueRepository>();
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.GetHistoryAsync(Guid.CreateVersion7(), 0, 101));

        rescues.Verify(repository => repository.GetHistoryAsync(
            It.IsAny<Guid>(),
            It.IsAny<int>(),
            It.IsAny<int>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "UT303_01_AcceptAsync_Eligibility_ControlsAcceptanceAndActivation")]
    [DataRow(true, DisplayName = "UT303_02_AcceptAsync_Eligibility_ControlsAcceptanceAndActivation")]
    public async Task AcceptAsync_RecordsSupportAndActivatesPendingSos(bool busy)
    {
        // Arrange: Chuẩn bị SOS đang chờ và người hỗ trợ có hoặc không đang bận.
        // Act: Gọi AcceptAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ nhận khi đủ điều kiện rồi chuyển SOS sang hoạt động.
        var supporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        var notifications = new Mock<INotificationRepository>();
        var realtime = new Mock<ISosRealtimePublisher>();
        var lifecycleNotifications = new Mock<INotificationService>();
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                FullName = "Supporter A",
                UserType = "Supporter",
                Status = "active",
                SupporterStatus = "active",
                IsAvailableForSupport = true
            });
        sosRequests.Setup(repository => repository.GetActiveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([new SosRequest
            {
                SosRequestId = sosId,
                RequesterUserId = requesterId,
                RequesterUser = new AppUser { AppUserId = requesterId, FullName = "Requester" },
                Location = new Point(106.70, 10.77) { SRID = 4326 },
                LocationCapturedAt = DateTime.UtcNow,
                DangerLevel = "high",
                Status = "pending",
                TriggeredAt = DateTime.UtcNow
            }]);
        notifications.Setup(repository => repository.GetNotificationsByRecipientAsync(
                supporterId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NotificationRecipient
            {
                AppUserId = supporterId,
                NotificationId = sosId,
                Notification = new Notification
                {
                    NotificationId = sosId,
                    NotificationType = "sos_alert",
                    TargetType = "sos_request",
                    TargetId = sosId
                }
            }]);
        rescues.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((RescueRequest?)null);
        var sos = new SosRequest
        {
            SosRequestId = sosId,
            RequesterUserId = requesterId,
            Status = "pending"
        };
        sosRequests.Setup(repository => repository.GetForUpdateAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sos);

        var coordination = new Mock<ISupporterCoordinationRepository>();
        coordination.Setup(r => r.BusyAsync(supporterId, null, It.IsAny<CancellationToken>())).ReturnsAsync(busy);
        var service = new RescueService(
            rescues.Object,
            sosRequests.Object,
            users.Object,
            notifications.Object,
            TimeProvider.System,
            realtime.Object,
            lifecycleNotifications.Object,
            coordination: coordination.Object,
            work: new Work());
        if (busy)
        {
            await Assert.ThrowsExactlyAsync<ConflictException>(() => service.AcceptAsync(supporterId, sosId));
            rescues.Verify(r => r.AddAsync(It.IsAny<RescueRequest>(), It.IsAny<CancellationToken>()), Times.Never);
            return;
        }

        var response = await service.AcceptAsync(supporterId, sosId);

        Assert.AreEqual(sosId, response.SosRequestId);
        Assert.AreEqual("accepted", response.Status);
        Assert.AreEqual("active", sos.Status);
        rescues.Verify(repository => repository.AddAsync(
            It.Is<RescueRequest>(request =>
                request.SupporterUserId == supporterId &&
                request.SosRequestId == sosId &&
                request.Status == "accepted"),
            It.IsAny<CancellationToken>()), Times.Once);
        rescues.Verify(repository => repository.SaveChangesAsync(
            It.IsAny<CancellationToken>()), Times.Once);
        realtime.Verify(publisher => publisher.PublishRescueStatusChangedAsync(
            sosId,
            response.RescueRequestId,
            "accepted",
            It.IsAny<CancellationToken>()), Times.Once);
        lifecycleNotifications.Verify(service => service.QueueRescueAcceptedAsync(
            requesterId,
            supporterId,
            "Supporter A",
            sosId,
            response.RescueRequestId,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT303-03")]
    public async Task UT303_03_AcceptAsync_PrimaryAlreadyAssigned_RejectsSecond()
    {
        // Arrange: Chuẩn bị SOS đã có người hỗ trợ chính.
        // Act: Gọi AcceptAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối người hỗ trợ chính thứ hai.
        var supporterId = Guid.CreateVersion7();
        var firstSupporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        var notifications = new Mock<INotificationRepository>();
        var primary = new RescueRequest
        {
            RescueRequestId = Guid.CreateVersion7(),
            SosRequestId = sosId,
            SupporterUserId = firstSupporterId,
            Status = "accepted",
            AssignedAt = DateTime.UtcNow.AddMinutes(-1)
        };
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                FullName = "Supporter B",
                UserType = "Supporter",
                Status = "active",
                SupporterStatus = "active",
                IsAvailableForSupport = true
            });
        rescues.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((System.Linq.Expressions.Expression<Func<RescueRequest, bool>> predicate,
                CancellationToken _) => predicate.Compile()(primary) ? primary : null);
        notifications.Setup(repository => repository.GetNotificationsByRecipientAsync(
                supporterId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NotificationRecipient
            {
                AppUserId = supporterId,
                NotificationId = sosId,
                Notification = new Notification
                {
                    NotificationId = sosId,
                    NotificationType = NotificationConstants.SosAlertType,
                    TargetType = NotificationConstants.SosRequestTarget,
                    TargetId = sosId
                }
            }]);
        sosRequests.Setup(repository => repository.GetActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new SosRequest
            {
                SosRequestId = sosId,
                RequesterUserId = requesterId,
                RequesterUser = new AppUser { AppUserId = requesterId, FullName = "Requester" },
                Location = new Point(106.70, 10.77) { SRID = 4326 },
                LocationCapturedAt = DateTime.UtcNow,
                DangerLevel = "high",
                Status = "active",
                TriggeredAt = DateTime.UtcNow
            }]);
        sosRequests.Setup(repository => repository.GetForUpdateAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SosRequest
            {
                SosRequestId = sosId,
                RequesterUserId = requesterId,
                Status = "active"
            });
        var service = new RescueService(
            rescues.Object,
            sosRequests.Object,
            users.Object,
            notifications.Object,
            TimeProvider.System);

        var exception = await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            service.AcceptAsync(supporterId, sosId));

        Assert.AreEqual(
            "This SOS has already been assigned. All available support places have been filled.",
            exception.Message);
        rescues.Verify(repository => repository.AddAsync(
            It.IsAny<RescueRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow(1, DisplayName = "UT303_04_AcceptAsync_ReinforcementSlotsFull_RejectsLateAcceptance")]
    [DataRow(2, DisplayName = "UT303_05_AcceptAsync_ReinforcementSlotsFull_RejectsLateAcceptance")]
    public async Task AcceptAsync_ReinforcementAcceptanceFulfillsRequestAndNotifiesCoordination(int places)
    {
        // Arrange: Chuẩn bị yêu cầu hỗ trợ thêm có số chỗ hữu hạn.
        // Act: Gọi AcceptAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chốt khi đủ số người và từ chối lượt đến sau.
        var supporterId = Guid.CreateVersion7();
        var requestingSupporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var additionalId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        var notifications = new Mock<INotificationRepository>();
        var lifecycleNotifications = new Mock<INotificationService>();
        var additionalRequests = new Mock<IGenericRepository<AdditionalRescueRequest>>();
        var notificationRecipients = new Mock<IGenericRepository<NotificationRecipient>>();
        var additionalRequest = new AdditionalRescueRequest
        {
            AdditionalRescueRequestId = additionalId,
            SosRequestId = sosId,
            RequestingRescueRequestId = Guid.CreateVersion7(),
            RequestingSupporterUserId = requestingSupporterId,
            Reason = "Need help moving the Customer",
            RequestedSupporterCount = places,
            AcceptedSupporterCount = places - 1,
            Status = "active",
            CreatedAt = DateTime.UtcNow.AddMinutes(-1),
            ExpiresAt = DateTime.UtcNow.AddMinutes(14)
        };
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                FullName = "Supporter B",
                UserType = "Supporter",
                Status = "active",
                SupporterStatus = "active",
                IsAvailableForSupport = true
            });
        notifications.Setup(repository => repository.GetNotificationsByRecipientAsync(
                supporterId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NotificationRecipient
            {
                AppUserId = supporterId,
                NotificationId = additionalId,
                Notification = new Notification
                {
                    NotificationId = additionalId,
                    NotificationType = NotificationConstants.AdditionalRescueSupportType,
                    TargetType = NotificationConstants.SosRequestTarget,
                    TargetId = sosId
                }
            }]);
        additionalRequests.Setup(repository => repository.GetPageAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<AdditionalRescueRequest, bool>>>(),
                It.IsAny<System.Linq.Expressions.Expression<Func<AdditionalRescueRequest, object>>>(),
                1, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(([additionalRequest], 1));
        additionalRequests.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<AdditionalRescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(additionalRequest);
        notificationRecipients.Setup(repository => repository.ExistsAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<NotificationRecipient, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        rescues.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((RescueRequest?)null);
        var sos = new SosRequest
        {
            SosRequestId = sosId,
            RequesterUserId = requesterId,
            Status = "active"
        };
        sosRequests.Setup(repository => repository.GetActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new SosRequest
            {
                SosRequestId = sosId,
                RequesterUserId = requesterId,
                RequesterUser = new AppUser { AppUserId = requesterId, FullName = "Requester" },
                Location = new Point(106.70, 10.77) { SRID = 4326 },
                LocationCapturedAt = DateTime.UtcNow,
                DangerLevel = "high",
                Status = "active",
                TriggeredAt = DateTime.UtcNow
            }]);
        sosRequests.Setup(repository => repository.GetForUpdateAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sos);
        var service = new RescueService(
            rescues.Object,
            sosRequests.Object,
            users.Object,
            notifications.Object,
            TimeProvider.System,
            lifecycleNotifications: lifecycleNotifications.Object,
            additionalRequests: additionalRequests.Object,
            notificationRecipients: notificationRecipients.Object);

        var response = await service.AcceptAsync(supporterId, sosId);

        Assert.AreEqual("fulfilled", additionalRequest.Status);
        Assert.AreEqual(places, additionalRequest.AcceptedSupporterCount);
        Assert.IsNotNull(additionalRequest.FulfilledAt);
        rescues.Verify(repository => repository.AddAsync(
            It.Is<RescueRequest>(rescue =>
                rescue.AdditionalRescueRequestId == additionalId),
            It.IsAny<CancellationToken>()), Times.Once);
        lifecycleNotifications.Verify(service => service.QueueAdditionalRescueAcceptedAsync(
            requestingSupporterId,
            supporterId,
            "Supporter B",
            sosId,
            response.RescueRequestId,
            additionalId,
            places,
            places,
            It.IsAny<CancellationToken>()), Times.Once);
        // A later invitee must get an explicit full-capacity response, not a hidden-request error.
        var lateId = Guid.NewGuid();
        notifications.Setup(r => r.GetNotificationsByRecipientAsync(lateId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NotificationRecipient { NotificationId = additionalId, AppUserId = lateId,
                Notification = new Notification { NotificationType = NotificationConstants.AdditionalRescueSupportType,
                    TargetType = NotificationConstants.SosRequestTarget, TargetId = sosId } }]);
        additionalRequests.Setup(r => r.FirstOrDefaultAsync(
            It.IsAny<System.Linq.Expressions.Expression<Func<AdditionalRescueRequest, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AdditionalRescueRequest?)null);
        rescues.SetupSequence(r => r.FirstOrDefaultAsync(
            It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((RescueRequest?)null).ReturnsAsync((RescueRequest?)null)
            .ReturnsAsync(new RescueRequest { SupporterUserId = requestingSupporterId, SosRequestId = sosId, Status = "accepted" });
        var conflict = await Assert.ThrowsExactlyAsync<ConflictException>(() => service.AcceptAsync(lateId, sosId));
        StringAssert.Contains(conflict.Message, "All available support places have been filled");
        Assert.AreEqual(places, additionalRequest.AcceptedSupporterCount);
        rescues.Verify(r => r.AddAsync(It.IsAny<RescueRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT303-06")]
    public async Task UT303_06_AcceptAsync_BusySupporter_RejectsAcceptance()
    {
        // Chức năng và mục đích: Supporter bận nhiệm vụ khác không được nhận SOS mới.
        // Arrange: Supporter có cứu hộ arrived đang hoạt động. Act: nhận SOS mới. Assert: bị từ chối vì nhiệm vụ hiện tại.
        var supporterId = Guid.CreateVersion7();
        var requestedSosId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                UserType = "Supporter",
                Status = "active",
                SupporterStatus = "active",
                IsAvailableForSupport = true
            });
        rescues.SetupSequence(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((RescueRequest?)null)
            .ReturnsAsync(new RescueRequest
            {
                RescueRequestId = Guid.CreateVersion7(),
                SosRequestId = Guid.CreateVersion7(),
                SupporterUserId = supporterId,
                Status = "arrived"
            });
        var service = new RescueService(
            rescues.Object,
            sosRequests.Object,
            users.Object,
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var exception = await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            service.AcceptAsync(supporterId, requestedSosId));

        StringAssert.Contains(exception.Message, "current rescue");
        rescues.Verify(repository => repository.AddAsync(
            It.IsAny<RescueRequest>(), It.IsAny<CancellationToken>()), Times.Never);
        sosRequests.Verify(repository => repository.GetForUpdateAsync(
            It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT304-01")]
    public async Task UT304_01_CancelAsync_ValidReason_StoresAndNotifies()
    {
        // Arrange: Chuẩn bị người hỗ trợ hủy nhiệm vụ có lý do.
        // Act: Gọi CancelAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh lưu lý do, thời điểm, thông báo và tìm người thay.
        var supporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var users = new Mock<IUserRepository>();
        var realtime = new Mock<ISosRealtimePublisher>();
        var lifecycleNotifications = new Mock<INotificationService>();
        var dispatch = new Mock<ISosDispatchService>();
        var rescue = new RescueRequest
        {
            RescueRequestId = rescueId,
            SosRequestId = sosId,
            SupporterUserId = supporterId,
            Status = "accepted",
            AssignedAt = DateTime.UtcNow.AddMinutes(-2),
            SosRequest = new SosRequest
            {
                SosRequestId = sosId,
                RequesterUserId = requesterId,
                Status = "active",
                RequesterUser = new AppUser
                {
                    AppUserId = requesterId,
                    FullName = "Requester"
                }
            }
        };
        rescues.Setup(repository => repository.GetDetailAsync(
                rescueId, supporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(rescue);
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                FullName = "Supporter A"
            });
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            users.Object,
            Mock.Of<INotificationRepository>(),
            TimeProvider.System,
            realtime.Object,
            lifecycleNotifications.Object,
            additionalSupportDispatch: dispatch.Object);

        var result = await service.CancelAsync(
            supporterId,
            rescueId,
            new CancelRescueRequest("Unexpected work emergency"));

        Assert.AreEqual("cancelled", result.Status);
        Assert.AreEqual("Unexpected work emergency", result.CancelReason);
        Assert.AreEqual("cancelled", rescue.Status);
        Assert.AreEqual("Unexpected work emergency", rescue.CancelReason);
        Assert.IsNotNull(rescue.CancelledAt);
        rescues.Verify(repository => repository.SaveChangesAsync(
            It.IsAny<CancellationToken>()), Times.Once);
        realtime.Verify(publisher => publisher.PublishRescueStatusChangedAsync(
            sosId, rescueId, "cancelled", It.IsAny<CancellationToken>()), Times.Once);
        lifecycleNotifications.Verify(notifications => notifications.QueueRescueCancelledAsync(
            requesterId,
            supporterId,
            "Supporter A",
            sosId,
            rescueId,
            "Unexpected work emergency",
            It.IsAny<CancellationToken>()), Times.Once);
        dispatch.Verify(service => service.DispatchAsync(
            rescue.SosRequest,
            true,
            false,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT304-02")]
    public async Task UT304_02_CancelAsync_EmptyReason_RejectsBeforeLookup()
    {
        // Arrange: Chuẩn bị người hỗ trợ hủy mà không có lý do.
        // Act: Gọi CancelAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối trước khi truy vấn.
        var rescues = new Mock<IRescueRepository>();
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.CancelAsync(
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                new CancelRescueRequest("   ")));

        rescues.Verify(repository => repository.GetDetailAsync(
            It.IsAny<Guid>(),
            It.IsAny<Guid>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT305-03")]
    public async Task UT305_03_CreateAdditionalRequestAsync_ActiveRescue_DispatchesRequestedSupporters()
    {
        // Chức năng và mục đích: xin thêm Supporter cho nhiệm vụ đang active.
        // Arrange: nhiệm vụ accepted và cần thêm hai người. Act: tạo yêu cầu bổ sung. Assert: lý do, số lượng và lượt dispatch đúng.
        var supporterId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var notificationId = Guid.CreateVersion7();
        var requestedAt = DateTimeOffset.UtcNow;
        var rescues = new Mock<IRescueRepository>();
        var dispatch = new Mock<ISosDispatchService>();
        var additionalRequests = new Mock<IGenericRepository<AdditionalRescueRequest>>();
        var sos = new SosRequest
        {
            SosRequestId = sosId,
            RequesterUserId = Guid.CreateVersion7(),
            Status = "active",
            DangerLevel = "high",
            Location = new Point(106.7, 10.77) { SRID = 4326 }
        };
        rescues.Setup(repository => repository.GetDetailAsync(
                rescueId, supporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueRequest
            {
                RescueRequestId = rescueId,
                SosRequestId = sosId,
                SupporterUserId = supporterId,
                Status = "accepted",
                SosRequest = sos
            });
        dispatch.Setup(service => service.RequestAdditionalSupportAsync(
                sos,
                It.Is<AdditionalRescueRequest>(request =>
                    request.Reason == "Need help moving the Customer" &&
                    request.RequestedSupporterCount == 2 &&
                    request.RequestingRescueRequestId == rescueId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AdditionalSupportDispatchResult(
                notificationId, 2, 1, requestedAt));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System,
            additionalSupportDispatch: dispatch.Object,
            additionalRequests: additionalRequests.Object);

        var response = await service.CreateAdditionalRequestAsync(
            supporterId,
            rescueId,
            new CreateAdditionalRescueRequest("Need help moving the Customer", 2));

        Assert.AreEqual("Need help moving the Customer", response.Reason);
        Assert.AreEqual(2, response.RequestedSupporterCount);
        Assert.AreEqual("active", response.Status);
        Assert.AreEqual(2, response.SupporterRecipientCount);
        Assert.AreEqual(1, response.DispatcherRecipientCount);
        dispatch.VerifyAll();
    }

    [TestMethod]
    [TestCategory("UT305-01")]
    public async Task UT305_01_CreateAdditionalRequestAsync_InvalidCount_RejectsBeforeLookup()
    {
        // Arrange: Chuẩn bị số người hỗ trợ yêu cầu không hợp lệ.
        // Act: Gọi CreateAdditionalRequestAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối trước khi đọc nhiệm vụ.
        var rescues = new Mock<IRescueRepository>();
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System,
            additionalSupportDispatch: Mock.Of<ISosDispatchService>());

        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.CreateAdditionalRequestAsync(
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                new CreateAdditionalRescueRequest("Need help", 3)));

        rescues.Verify(repository => repository.GetDetailAsync(
            It.IsAny<Guid>(),
            It.IsAny<Guid>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT305-02")]
    public async Task UT305_02_CreateAdditionalRequestAsync_ExistingRequest_ReturnsConflict()
    {
        // Arrange: Chuẩn bị nhiệm vụ đã có yêu cầu tăng cường.
        // Act: Gọi CreateAdditionalRequestAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh báo xung đột khi gửi thêm yêu cầu.
        var supporterId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var dispatch = new Mock<ISosDispatchService>();
        var additionalRequests = new Mock<IGenericRepository<AdditionalRescueRequest>>();
        rescues.Setup(repository => repository.GetDetailAsync(
                rescueId, supporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueRequest
            {
                RescueRequestId = rescueId,
                SosRequestId = sosId,
                SupporterUserId = supporterId,
                Status = "accepted",
                SosRequest = new SosRequest { SosRequestId = sosId, Status = "active" }
            });
        additionalRequests.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<AdditionalRescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AdditionalRescueRequest
            {
                AdditionalRescueRequestId = Guid.CreateVersion7(),
                RequestingRescueRequestId = rescueId,
                Status = "active",
                ExpiresAt = DateTime.UtcNow.AddMinutes(10)
            });
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System,
            additionalSupportDispatch: dispatch.Object,
            additionalRequests: additionalRequests.Object);

        await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            service.CreateAdditionalRequestAsync(
                supporterId,
                rescueId,
                new CreateAdditionalRescueRequest("Need more help", 1)));

        dispatch.Verify(service => service.RequestAdditionalSupportAsync(
            It.IsAny<SosRequest>(),
            It.IsAny<AdditionalRescueRequest>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT309-01")]
    public async Task UT309_01_SubmitCompletionAsync_ValidImage_StartsCustomerConfirmation()
    {
        // Arrange: Chuẩn bị ảnh hoàn thành nhiệm vụ hợp lệ.
        // Act: Gọi SubmitCompletionAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh tải ảnh một lần và bắt đầu xác nhận của khách.
        var supporterId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var rescue = new RescueRequest
        {
            RescueRequestId = rescueId,
            SupporterUserId = supporterId,
            Status = "arrived"
        };
        rescues.Setup(repository => repository.GetDetailAsync(
                rescueId, supporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(rescue);
        var storage = new CompletionImageStorageStub();
        var confirmationId = Guid.CreateVersion7();
        var confirmationStartedAt = DateTimeOffset.UtcNow;
        var confirmationExpiresAt = confirmationStartedAt.AddMinutes(5);
        var completionWorkflow = new Mock<ISosCompletionService>();
        completionWorkflow.Setup(service => service.StartAsync(
                rescueId,
                supporterId,
                storage.Url,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SosCompletionConfirmationResponse(
                confirmationId,
                rescueId,
                1,
                "pending",
                confirmationStartedAt,
                confirmationExpiresAt,
                null,
                null,
                null,
                null));
        var bytes = new byte[] { 255, 216, 255, 0, 255, 217 };
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System,
            completionImages: storage,
            completionWorkflow: completionWorkflow.Object);

        var result = await service.SubmitCompletionAsync(
            supporterId,
            rescueId,
            new SubmitRescueCompletionRequest
            {
                Image = new MemoryStream(bytes),
                ImageFileName = "completion.jpg",
                ImageContentType = "image/jpeg",
                ImageSizeBytes = bytes.Length
            });

        Assert.AreEqual("reserved", result.Status);
        Assert.AreEqual("reserved", rescue.Status);
        Assert.AreEqual(confirmationId, result.ConfirmationId);
        Assert.AreEqual(confirmationExpiresAt, result.ConfirmationExpiresAt);
        Assert.AreEqual(1, storage.UploadCount);
        completionWorkflow.Verify(service => service.StartAsync(
            rescueId,
            supporterId,
            storage.Url,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT132-05")]
    public async Task UT132_05_ReviewCompletionAsync_ApprovedCompletion_AwardsPointsAtomically()
    {
        // Chức năng và mục đích: Dispatcher xét thưởng sau hoàn thành cứu hộ.
        // Arrange: nhiệm vụ chờ duyệt, chính sách thưởng 5 điểm. Act: phê duyệt. Assert: trạng thái approved và 5 điểm được ghi atomically.
        var dispatcherId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var rescue = CreatePendingReviewRescue(rescueId);
        rescues.Setup(repository => repository.GetRewardPolicyDataAsync(
                rescueId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateRewardPolicyData(rescue));
        rescues.Setup(repository => repository.ReviewCompletionAsync(
                rescueId,
                dispatcherId,
                true,
                "Verified",
                5,
                50,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                false,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueReviewPersistenceResult(
                new RescueRequest
                {
                    RescueRequestId = rescueId,
                    DispatcherStaffId = dispatcherId,
                    Status = "completed",
                    RewardReviewStatus = "approved"
                },
                5,
                false,
                false));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var result = await service.ReviewCompletionAsync(
            dispatcherId,
            rescueId,
            new ReviewRescueCompletionRequest(true, " Verified "));

        Assert.AreEqual("completed", result.Status);
        Assert.AreEqual("approved", result.RewardReviewStatus);
        Assert.AreEqual(5, result.AwardedPoints);
        rescues.VerifyAll();
    }

    [TestMethod]
    [TestCategory("UT308-01")]
    public async Task UT308_01_GetReviewDetailAsync_PreviousPairApproval_RequiresOverride()
    {
        // Arrange: Chuẩn bị cặp cứu hộ đã có lần duyệt với 0 điểm.
        // Act: Gọi GetReviewDetailAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả lịch sử và cờ cần ghi đè giới hạn.
        var rescueId = Guid.CreateVersion7();
        var rescue = CreatePendingReviewRescue(rescueId);
        rescue.SupporterUser = new AppUser { AppUserId = rescue.SupporterUserId, FullName = "Supporter" };
        rescue.SosRequest.Location = new NetTopologySuite.Geometries.Point(106.7, 10.8) { SRID = 4326 };
        var priorApproval = new ApprovedRescueReward(
            Guid.CreateVersion7(), rescue.SosRequest.RequesterUserId, "Requester", 0, DateTime.UtcNow.AddHours(-1));
        var policy = CreateRewardPolicyData(rescue, samePairRewardsLast24Hours: 1)
            with { RecentRewards = [priorApproval], LastSamePairRewardAt = priorApproval.ReviewedAt };
        var rescues = new Mock<IRescueRepository>();
        rescues.Setup(repository => repository.GetRewardPolicyDataAsync(
                rescueId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(policy);
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var result = (await service.GetReviewDetailAsync(rescueId)).RewardPolicy!;

        Assert.AreEqual(0, result.PointsAwardedToday);
        Assert.AreEqual(1, result.SamePairRewardsLast24Hours);
        Assert.AreEqual(1, result.SamePairRewardsLast30Days);
        Assert.IsTrue(result.RequiresPairOverride);
        var history = result.RecentRewards.Single();
        Assert.AreEqual(priorApproval.RescueRequestId, history.RescueRequestId);
        Assert.AreEqual(0, history.AwardedPoints);
    }

    [TestMethod]
    [TestCategory("UT132-01")]
    public async Task UT132_01_ReviewCompletionAsync_PairRewardWithin24Hours_RequiresOverride()
    {
        // Arrange: Chuẩn bị cặp đã được thưởng trong 24 giờ.
        // Act: Gọi ReviewCompletionAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối duyệt nếu không ghi đè giới hạn.
        var dispatcherId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var rescue = CreatePendingReviewRescue(rescueId);
        rescues.Setup(repository => repository.GetRewardPolicyDataAsync(
                rescueId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateRewardPolicyData(rescue, samePairRewardsLast24Hours: 1));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.ReviewCompletionAsync(
            dispatcherId,
            rescueId,
            new ReviewRescueCompletionRequest(true, "Verified")));

        VerifyNoReviewPersistence(rescues);
    }

    [TestMethod]
    [TestCategory("UT132-02")]
    public async Task UT132_02_ReviewCompletionAsync_ExplicitPairOverride_AcceptsOverride()
    {
        // Arrange: Chuẩn bị yêu cầu duyệt có ghi đè giới hạn cặp.
        // Act: Gọi ReviewCompletionAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh ghi nhận thao tác ghi đè.
        var dispatcherId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescue = CreatePendingReviewRescue(rescueId);
        var rescues = new Mock<IRescueRepository>();
        rescues.Setup(repository => repository.GetRewardPolicyDataAsync(
                rescueId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateRewardPolicyData(rescue, samePairRewardsLast24Hours: 1));
        rescues.Setup(repository => repository.ReviewCompletionAsync(
                rescueId,
                dispatcherId,
                true,
                "Verified",
                5,
                50,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                true,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueReviewPersistenceResult(
                new RescueRequest
                {
                    RescueRequestId = rescueId,
                    Status = "completed",
                    RewardReviewStatus = "approved"
                },
                5,
                true,
                false));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var result = await service.ReviewCompletionAsync(
            dispatcherId,
            rescueId,
            new ReviewRescueCompletionRequest(true, "Verified", true));

        Assert.IsTrue(result.PairLimitOverridden);
        rescues.VerifyAll();
    }

    [TestMethod]
    [TestCategory("UT132-03")]
    public async Task UT132_03_ReviewCompletionAsync_DailyThresholdExceeded_StillAwardsApprovedPoints()
    {
        // Arrange: Chuẩn bị đã chạm ngưỡng rà soát hằng ngày.
        // Act: Gọi ReviewCompletionAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh vẫn ghi kết quả duyệt và cấp năm điểm.
        var dispatcherId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var rescue = CreatePendingReviewRescue(rescueId);
        rescues.Setup(repository => repository.GetRewardPolicyDataAsync(
                rescueId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateRewardPolicyData(rescue, pointsAwardedToday: 50));
        rescues.Setup(repository => repository.ReviewCompletionAsync(
                rescueId,
                dispatcherId,
                true,
                "Verified",
                5,
                50,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                false,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueReviewPersistenceResult(
                new RescueRequest
                {
                    RescueRequestId = rescueId,
                    Status = "completed",
                    RewardReviewStatus = "approved"
                },
                5,
                false,
                false));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var result = await service.ReviewCompletionAsync(
            dispatcherId,
            rescueId,
            new ReviewRescueCompletionRequest(true, "Verified"));

        Assert.AreEqual(5, result.AwardedPoints);
        Assert.AreEqual("approved", result.RewardReviewStatus);
    }

    [TestMethod]
    [TestCategory("UT132-04")]
    public async Task UT132_04_ReviewCompletionAsync_RejectWithoutReason_FailsBeforeQuery()
    {
        // Arrange: Chuẩn bị từ chối thưởng nhưng thiếu lý do.
        // Act: Gọi ReviewCompletionAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả lỗi trước khi truy vấn.
        var rescues = new Mock<IRescueRepository>();
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.ReviewCompletionAsync(
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                new ReviewRescueCompletionRequest(false, " ")));

        VerifyNoReviewPersistence(rescues);
    }

    [TestMethod]
    [TestCategory("UT132-06")]
    public async Task UT132_06_ReviewCompletionAsync_RejectedCompletion_PreservesRescueWithoutReward()
    {
        // Chức năng và mục đích: Dispatcher từ chối thưởng mà vẫn giữ lịch sử cứu hộ.
        // Arrange: nhiệm vụ đã hoàn thành chờ duyệt. Act: từ chối. Assert: nhiệm vụ vẫn completed và không cấp điểm.
        var dispatcherId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var rescue = CreatePendingReviewRescue(rescueId);
        rescues.Setup(repository => repository.GetRewardPolicyDataAsync(
                rescueId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateRewardPolicyData(rescue));
        rescues.Setup(repository => repository.ReviewCompletionAsync(
                rescueId,
                dispatcherId,
                false,
                "Evidence is unclear",
                5,
                50,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                false,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueReviewPersistenceResult(
                new RescueRequest
                {
                    RescueRequestId = rescueId,
                    Status = "completed",
                    RewardReviewStatus = "rejected"
                },
                0,
                false,
                false));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var result = await service.ReviewCompletionAsync(
            dispatcherId,
            rescueId,
            new ReviewRescueCompletionRequest(false, "Evidence is unclear"));

        Assert.AreEqual("completed", result.Status);
        Assert.AreEqual("rejected", result.RewardReviewStatus);
        Assert.AreEqual(0, result.AwardedPoints);
    }

    private static void VerifyNoReviewPersistence(Mock<IRescueRepository> rescues) =>
        rescues.Verify(repository => repository.ReviewCompletionAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<string?>(),
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(),
            It.IsAny<DateTime>(), It.IsAny<bool>(), It.IsAny<DateTime>(),
            It.IsAny<CancellationToken>()), Times.Never);

    private static RescueRequest CreatePendingReviewRescue(Guid rescueId)
    {
        var requester = new AppUser { AppUserId = Guid.CreateVersion7(), FullName = "Requester" };
        return new RescueRequest
        {
            RescueRequestId = rescueId,
            SosRequestId = Guid.CreateVersion7(),
            SupporterUserId = Guid.CreateVersion7(),
            Status = "completed",
            RewardReviewStatus = "pending",
            CompletionImageUrl = "https://example.test/proof.jpg",
            CompletionSubmittedAt = DateTime.UtcNow,
            SosRequest = new SosRequest
            {
                RequesterUserId = requester.AppUserId,
                RequesterUser = requester
            }
        };
    }

    private static RescueRewardPolicyData CreateRewardPolicyData(
        RescueRequest rescue,
        int pointsAwardedToday = 0,
        int samePairRewardsLast24Hours = 0) => new(
        rescue,
        pointsAwardedToday,
        samePairRewardsLast24Hours,
        samePairRewardsLast24Hours > 0 ? DateTime.UtcNow.AddHours(-1) : null,
        samePairRewardsLast24Hours,
        0,
        0,
        0,
        []);

    private sealed class CompletionImageStorageStub : IRescueCompletionImageStorage
    {
        public string Url { get; } = "https://example.test/rescue-completion.jpg";
        public int UploadCount { get; private set; }

        public Task<string> UploadAsync(
            string publicId,
            Stream content,
            string fileName,
            CancellationToken cancellationToken)
        {
            UploadCount++;
            return Task.FromResult(Url);
        }

        public Task DeleteAsync(string publicId, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
    private sealed class Work : IAuthUnitOfWork
    {
        public Task<T> ExecuteAsync<T>(string key, Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
        {
            Assert.IsTrue(key.StartsWith("coordination:supporter:"));
            return operation(cancellationToken);
        }
    }

}

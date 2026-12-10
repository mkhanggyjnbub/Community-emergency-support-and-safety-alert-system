using Moq;
using SOS.BLL.DTOs.Map;
using SOS.BLL.DTOs.Notifications;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class DangerousRouteServiceTests
{
    private static readonly Guid UserId = Guid.Parse("0199a101-0000-7000-8000-000000000001");
    private static readonly Guid ModeratorId = Guid.Parse("0199a102-0000-7000-8000-000000000001");

    // Mục đích: xóa tuyến nguy hiểm có ảnh phải xóa dữ liệu và ảnh gốc.
    [TestMethod]
    [TestCategory("UT249-01")]
    public async Task UT249_01_DeleteDangerousRouteAsync_ExistingRoute_RemovesRecordAndImage()
    {
        // Arrange: tuyến approved có ảnh lưu trong kho và repository giả.
        var route = CreateRoute("approved") with { ImageOwnerId = UserId, ImageFileName = "route.jpg" };
        var repository = new DangerousRouteRepositoryStub(route);
        var storage = new FileStorageStub();
        var service = CreateService(repository, storage: storage);

        // Act: xóa tuyến nguy hiểm.
        var deleted = await service.DeleteDangerousRouteAsync(route.RouteId);

        // Assert: tuyến không còn trong repository và ảnh bị xóa đúng một lần.
        Assert.IsTrue(deleted);
        Assert.IsEmpty(repository.Items);
        CollectionAssert.AreEqual(new[] { (UserId, "route.jpg") }, storage.DeletedFiles);
    }

    [TestMethod]
    [TestCategory("UT245-06")]
    public async Task UT245_06_CreateDangerousRouteAsync_ValidGeometry_CreatesPendingRoute()
    {
        // Mục đích: xác minh CreateDangerousRoute_ValidGeometry_CreatesPendingRoute khi hình học tuyến và ảnh hợp lệ.
        // Arrange: hình học tuyến và ảnh hợp lệ. Act: tạo tuyến. Assert: pending, đường đi và thông báo duyệt được lưu.
        var repository = new DangerousRouteRepositoryStub();
        var realtime = new DangerousRouteRealtimePublisherStub();
        var notifier = new MapModerationNotifierStub();
        var service = CreateService(repository, realtime, moderationNotifier: notifier);

        var expiresAt = DateTime.UtcNow.AddHours(24);
        var result = await service.CreateDangerousRouteAsync(
            UserId,
            new CreateDangerousRouteRequest(
                "Flooded road",
                "Avoid after heavy rain",
                10.0,
                106.0,
                21.0,
                105.0,
                "high",
                [new(10.0, 106.0), new(15.0, 105.5), new(21.0, 105.0)],
                expiresAt),
            new MemoryStream([1, 2, 3]),
            "route.jpg",
            "image/jpeg",
            3);

        Assert.AreEqual("pending", result.Status);
        Assert.AreEqual(UserId, repository.Items.Single().CreatedByAppUserId);
        Assert.AreEqual(21.0, result.EndLatitude);
        Assert.AreEqual(3, result.PathCoordinates.Count);
        Assert.AreEqual($"/map/dangerous-routes/{result.RouteId}/image", result.ImageUrl);
        Assert.AreEqual(result.RouteId, realtime.LastChanged?.RouteId);
        Assert.AreEqual(UserId, realtime.LastOwnerUserId);
        Assert.AreEqual(expiresAt, result.ExpiresAt);
        Assert.AreEqual("create", notifier.PendingRequestType);
        Assert.AreEqual("dangerous_route", notifier.PendingTargetType);
        Assert.AreEqual(result.RouteId, notifier.PendingTargetId);
    }

    [TestMethod]
    [TestCategory("UT245-01")]
    public async Task UT245_01_CreateDangerousRouteAsync_PrivateSubmission_PreservesVisibility()
    {
        // Arrange: Chuẩn bị chủ sở hữu tạo tuyến đường riêng tư.
        // Act: Gọi CreateDangerousRouteAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh lưu trạng thái riêng tư, đã duyệt và không có hạn.
        var repository = new DangerousRouteRepositoryStub();
        var result = await CreateService(repository).CreateDangerousRouteAsync(
            UserId,
            new CreateDangerousRouteRequest(
                "Private route", null, 10, 106, 10.1, 106.1, "high",
                Visibility: "PRIVATE"),
            new MemoryStream([1]),
            "private-route.jpg",
            "image/jpeg",
            1);

        Assert.AreEqual("private", result.Visibility);
        Assert.AreEqual("approved", result.Status);
        Assert.AreEqual("private", repository.Items.Single().Visibility);
        Assert.AreEqual("approved", repository.Items.Single().Status);
        Assert.IsNull(result.ExpiresAt);
    }

    [TestMethod]
    [TestCategory("UT245-02")]
    public async Task UT245_02_CreateDangerousRouteAsync_ThreePendingRoutes_DeniesBeforeUpload()
    {
        // Arrange: Chuẩn bị đã có ba cảnh báo chờ duyệt.
        // Act: Gọi CreateDangerousRouteAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối tạo thêm trước khi tải ảnh.
        var pending = Enumerable.Range(0, 3)
            .Select(index => CreateRoute("pending") with
            {
                CreatedByAppUserId = UserId,
                Visibility = "public",
                CreatedAt = DateTime.UtcNow.AddHours(-index - 1)
            })
            .ToArray();
        var repository = new DangerousRouteRepositoryStub(pending);
        var storage = new FileStorageStub();

        var exception = await Assert.ThrowsExactlyAsync<MapSubmissionLimitException>(() =>
            CreateService(repository, storage: storage).CreateDangerousRouteAsync(
                UserId,
                new CreateDangerousRouteRequest(
                    "Flooded road", null, 10, 106, 10.1, 106.1, "high"),
                new MemoryStream([1]),
                "route.jpg",
                "image/jpeg",
                1));

        StringAssert.Contains(exception.Message, "waiting for review");
        Assert.AreEqual(0, storage.UploadCount);
    }

    [TestMethod]
    [TestCategory("UT245-03")]
    public async Task UT245_03_CreateDangerousRouteAsync_ExistingCheckpoints_KeepsSeparateQuota()
    {
        // Arrange: Chuẩn bị đã dùng hạn mức checkpoint.
        // Act: Gọi CreateDangerousRouteAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh vẫn cho phép tạo tuyến vì dùng hạn mức riêng.
        var now = DateTime.UtcNow;
        var routes = Enumerable.Range(1, 9)
            .Select(index => CreateRoute("approved") with
            {
                CreatedByAppUserId = UserId,
                Visibility = index % 2 == 0 ? "private" : "public",
                CreatedAt = now.AddHours(-index)
            })
            .ToArray();
        var checkpointItems = Enumerable.Range(1, 10)
            .Select(index => new CheckpointData(
                Guid.NewGuid(), Guid.NewGuid(), $"Checkpoint {index}", null,
                10, 106, "high", "approved", null, null, UserId, null, null,
                "User", null, null, now.AddHours(-index - 10),
                now.AddHours(-index - 10), index % 2 == 0 ? "private" : "public"))
            .ToArray();
        var checkpoints = new Mock<ICheckpointRepository>(MockBehavior.Strict);
        checkpoints
            .Setup(repository => repository.GetOwnedByUserAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(checkpointItems);
        var storage = new FileStorageStub();
        var repository = new DangerousRouteRepositoryStub(routes);

        var result = await CreateService(
            repository,
            storage: storage,
            checkpointRepository: checkpoints.Object)
            .CreateDangerousRouteAsync(
                UserId,
                new CreateDangerousRouteRequest(
                    "Blocked road", null, 10, 106, 10.1, 106.1, "high"),
                new MemoryStream([1]),
                "route.jpg",
                "image/jpeg",
                1);

        Assert.AreEqual("pending", result.Status);
        Assert.AreEqual(1, storage.UploadCount);
        Assert.HasCount(10, repository.Items);
    }

    [TestMethod]
    [TestCategory("UT253-01")]
    public async Task UT253_01_GetDangerousRoutesAsync_ModeratorView_HidesPrivateRoute()
    {
        // Mục đích: xác minh ViewDangerousRoutes_ModeratorView_HidesPrivateRoute khi private route đã approved.
        // Arrange: private route đã approved. Act: xem danh sách moderation. Assert: không lộ route private.
        var privateRoute = CreateRoute("approved") with
        {
            CreatedByAppUserId = UserId,
            Visibility = "private"
        };

        var result = await CreateService(new DangerousRouteRepositoryStub(privateRoute))
            .GetDangerousRoutesAsync(true);

        Assert.IsEmpty(result);
    }

    // UT154-C01: an approved route detail retains its geometry and risk level.
    [TestMethod]
    // Thiết kế nghiệm thu: UTD-10.03-02.
    [TestCategory("UT154-01")]
    public async Task UT154_01_GetDangerousRouteAsync_ApprovedRoute_ReturnsGeometryAndRisk()
    {
        // Mục đích: xác minh ViewDangerousRouteDetails_ApprovedRoute_ReturnsGeometryAndRisk khi route approved.
        // Arrange: route approved. Act: xem chi tiết. Assert: trả hình học và mức nguy hiểm.
        var route = CreateRoute("approved");
        var service = CreateService(new DangerousRouteRepositoryStub(route));

        var detail = await service.GetDangerousRouteAsync(route.RouteId);

        Assert.IsNotNull(detail);
        Assert.AreEqual(route.RouteId, detail.RouteId);
        Assert.AreEqual(route.RouteName, detail.RouteName);
        Assert.AreEqual(route.RiskLevel, detail.RiskLevel);
        Assert.AreEqual(route.PathCoordinates.Count, detail.PathCoordinates.Count);
        Assert.AreEqual(route.EndLatitude, detail.EndLatitude);
    }

    // UT154-C02: public detail excludes pending data while an explicit moderation read can include it.
    [TestMethod]
    // Thiết kế nghiệm thu: UTD-10.03-03.
    [TestCategory("UT154-02")]
    public async Task UT154_02_GetDangerousRouteAsync_PendingRoute_RequiresModerator()
    {
        // Mục đích: xác minh ViewDangerousRouteDetails_PendingRoute_RequiresModerator khi route pending.
        // Arrange: route pending. Act: xem public rồi moderation. Assert: public không thấy, moderation được xem.
        var pending = CreateRoute("pending");
        var service = CreateService(new DangerousRouteRepositoryStub(pending));

        Assert.IsNull(await service.GetDangerousRouteAsync(pending.RouteId));
        var moderationDetail = await service.GetDangerousRouteAsync(pending.RouteId, includeUnapproved: true);
        Assert.IsNotNull(moderationDetail);
        Assert.AreEqual("pending", moderationDetail.Status);
    }

    [TestMethod]
    [TestCategory("UT264-01")]
    public async Task UT264_01_UpdateOwnedPrivateDangerousRouteAsync_OwnPrivateRoute_UpdatesDirectly()
    {
        // Mục đích: xác minh UpdateDangerousRoute_OwnPrivateRoute_UpdatesDirectly khi chủ có route private.
        // Arrange: chủ có route private. Act: sửa tên tuyến. Assert: cập nhật trực tiếp không tạo change request.
        var route = CreateRoute("approved") with
        {
            CreatedByAppUserId = UserId,
            Visibility = "private"
        };
        var repository = new DangerousRouteRepositoryStub(route);

        var result = await CreateService(repository).UpdateOwnedPrivateDangerousRouteAsync(
            route.RouteId,
            UserId,
            new UpdateDangerousRouteRequest(
                "My updated route", "Private notes", 10, 106, 10.2, 106.2,
                "high", "approved", null, null, "private"));

        Assert.AreEqual("My updated route", result.RouteName);
        Assert.AreEqual("private", result.Visibility);
        Assert.IsEmpty(repository.Changes);
    }

    [TestMethod]
    [TestCategory("UT245-04")]
    public async Task UT245_04_CreateDangerousRouteAsync_InvalidVisibility_RejectsBeforeUpload()
    {
        // Arrange: Chuẩn bị phạm vi hiển thị không hợp lệ.
        // Act: Gọi CreateDangerousRouteAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối trước khi tải ảnh.
        var storage = new FileStorageStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(new DangerousRouteRepositoryStub(), storage: storage)
                .CreateDangerousRouteAsync(
                    UserId,
                    new CreateDangerousRouteRequest(
                        "Invalid route", null, 10, 106, 10.1, 106.1, "high",
                        Visibility: "friends"),
                    new MemoryStream([1]),
                    "invalid.jpg",
                    "image/jpeg",
                    1));

        Assert.AreEqual(0, storage.UploadCount);
    }

    [TestMethod]
    [TestCategory("UT245-05")]
    public async Task UT245_05_CreateDangerousRouteAsync_IdenticalPoints_RejectsGeometry()
    {
        // Arrange: Chuẩn bị hai điểm tọa độ trùng nhau.
        // Act: Gọi CreateDangerousRouteAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối hình học của tuyến.
        var service = CreateService(new DangerousRouteRepositoryStub());

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.CreateDangerousRouteAsync(
                UserId,
                new CreateDangerousRouteRequest("Invalid route", null, 10.0, 106.0, 10.0, 106.0, "low"),
                new MemoryStream([1]),
                "route.jpg",
                "image/jpeg",
                1));
    }

    [TestMethod]
    [TestCategory("UT247-01")]
    public async Task UT247_01_CreateManagedDangerousRouteAsync_ModeratorWithoutExpiry_StoresRoute()
    {
        // Arrange: Chuẩn bị điều hành viên tạo tuyến không ngày hết hạn.
        // Act: Gọi CreateManagedDangerousRouteAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh lưu ảnh thuộc người tạo và không đặt hạn.
        var repository = new DangerousRouteRepositoryStub();
        var service = CreateService(repository);

        var route = await service.CreateManagedDangerousRouteAsync(
            ModeratorId,
            new CreateManagedDangerousRouteRequest(
                "Managed route", null, 10, 106, 10.1, 106.1, "high", "approved"),
            new MemoryStream([1, 2]),
            "managed.jpg",
            "image/jpeg",
            2);

        Assert.IsNotNull(route.ImageUrl);
        Assert.AreEqual(ModeratorId, repository.Items.Single().ImageOwnerId);
        Assert.IsNull(route.ExpiresAt);
    }

    [TestMethod]
    [TestCategory("UT247-02")]
    public async Task UT247_02_CreateManagedDangerousRouteAsync_ModeratorWithoutImage_RejectsBeforeSave()
    {
        // Arrange: Chuẩn bị điều hành viên gửi tuyến thiếu ảnh.
        // Act: Gọi CreateManagedDangerousRouteAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh báo yêu cầu ảnh và không lưu.
        var repository = new DangerousRouteRepositoryStub();
        var storage = new FileStorageStub();

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository, storage: storage).CreateManagedDangerousRouteAsync(
                ModeratorId,
                new CreateManagedDangerousRouteRequest(
                    "Managed route", null, 10, 106, 10.1, 106.1, "high", "approved"),
                null, null, null, 0));

        StringAssert.Contains(exception.Message, "dangerous route photo");
        Assert.AreEqual(0, storage.UploadCount);
        Assert.IsEmpty(repository.Items);
    }

    [TestMethod]
    [TestCategory("UT262-01")]
    public async Task UT262_01_UpdateDangerousRouteAsync_NewImage_ReplacesOldImage()
    {
        // Arrange: Chuẩn bị tuyến có ảnh cũ và ảnh thay thế.
        // Act: Gọi UpdateDangerousRouteAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh lưu ảnh mới và xóa ảnh cũ.
        var oldOwnerId = Guid.NewGuid();
        var route = CreateRoute("approved") with
        {
            ImageFileName = "old.jpg",
            ImageOwnerId = oldOwnerId
        };
        var repository = new DangerousRouteRepositoryStub(route);
        var storage = new FileStorageStub();
        var service = CreateService(repository, storage: storage);

        var updated = await service.UpdateDangerousRouteAsync(
            route.RouteId,
            ModeratorId,
            new UpdateDangerousRouteRequest(
                route.RouteName, route.Description, route.StartLatitude, route.StartLongitude,
                route.EndLatitude, route.EndLongitude, route.RiskLevel, route.Status,
                route.PathCoordinates.Select(point => new DangerousRoutePoint(point.Latitude, point.Longitude)).ToArray()),
            new MemoryStream([3, 4]),
            "new.jpg",
            "image/jpeg",
            2);

        Assert.IsNotNull(updated.ImageUrl);
        Assert.AreEqual(ModeratorId, repository.Items.Single().ImageOwnerId);
        CollectionAssert.Contains(storage.DeletedFiles, (oldOwnerId, "old.jpg"));
    }

    [TestMethod]
    [TestCategory("UT262-02")]
    public async Task UT262_02_UpdateDangerousRouteAsync_PastExpiry_RejectsRequest()
    {
        // Arrange: Chuẩn bị ngày hết hạn đã qua.
        // Act: Gọi UpdateDangerousRouteAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối ngày hết hạn không hợp lệ.
        var route = CreateRoute("approved");
        var service = CreateService(new DangerousRouteRepositoryStub(route));

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.UpdateDangerousRouteAsync(
                route.RouteId,
                ModeratorId,
                new UpdateDangerousRouteRequest(
                    route.RouteName, route.Description, route.StartLatitude, route.StartLongitude,
                    route.EndLatitude, route.EndLongitude, route.RiskLevel, route.Status,
                    route.PathCoordinates.Select(point =>
                        new DangerousRoutePoint(point.Latitude, point.Longitude)).ToArray(),
                    DateTime.UtcNow.AddMinutes(-1)),
                null, null, null, 0));
    }

    [TestMethod]
    [TestCategory("UT262-03")]
    public async Task UT262_03_UpdateDangerousRouteAsync_PendingApproval_NotifiesCreator()
    {
        // Arrange: Chuẩn bị duyệt tuyến do người dùng gửi.
        // Act: Gọi UpdateDangerousRouteAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh thông báo chấp thuận đến đúng chủ tuyến.
        var route = CreateRoute("pending") with { CreatedByAppUserId = UserId };
        var repository = new DangerousRouteRepositoryStub(route);
        var notifier = new MapModerationNotifierStub();
        var service = CreateService(repository, moderationNotifier: notifier);

        await service.UpdateDangerousRouteAsync(
            route.RouteId,
            ModeratorId,
            new UpdateDangerousRouteRequest(
                route.RouteName,
                route.Description,
                route.StartLatitude,
                route.StartLongitude,
                route.EndLatitude,
                route.EndLongitude,
                route.RiskLevel,
                "approved",
                route.PathCoordinates.Select(point =>
                    new DangerousRoutePoint(point.Latitude, point.Longitude)).ToArray()),
            null,
            null,
            null,
            0);

        Assert.AreEqual(UserId, notifier.RecipientUserId);
        Assert.AreEqual(route.RouteId, notifier.TargetId);
        Assert.AreEqual("dangerous_route", notifier.TargetType);
        Assert.IsTrue(notifier.Approved);
    }

    [TestMethod]
    [TestCategory("UT260-02")]
    public async Task UT260_02_ReviewDangerousRouteChangeRequestAsync_ApproveDelete_ArchivesAndNotifies()
    {
        // Mục đích: xác minh ReviewDangerousRoute_ApproveDelete_ArchivesAndNotifies khi yêu cầu xóa route pending.
        // Arrange: yêu cầu xóa route pending. Act: duyệt xóa. Assert: route archived và chủ được thông báo.
        var route = CreateRoute("approved") with { CreatedByAppUserId = UserId };
        var repository = new DangerousRouteRepositoryStub(route);
        var notifier = new MapModerationNotifierStub();
        var service = CreateService(repository, moderationNotifier: notifier);
        var request = await service.CreateDangerousRouteChangeRequestAsync(
            route.RouteId,
            UserId,
            new CreateDangerousRouteChangeRequest("delete", null, null, null, null, null, null, null));

        await service.ReviewDangerousRouteChangeRequestAsync(
            request.ChangeRequestId,
            ModeratorId,
            new ReviewDangerousRouteChangeRequest(true, "Confirmed"));

        Assert.AreEqual("archived", repository.Items.Single().Status);
        Assert.AreEqual(UserId, notifier.RecipientUserId);
        Assert.AreEqual("delete", notifier.ChangeRequestType);
        Assert.IsTrue(notifier.Approved);
    }

    [TestMethod]
    [TestCategory("UT260-01")]
    public async Task UT260_01_ReviewDangerousRouteChangeRequestAsync_PublicChange_PublishesOnlyAfterApproval()
    {
        // Arrange: Chuẩn bị yêu cầu đổi tuyến riêng tư sang công khai.
        // Act: Gọi ReviewDangerousRouteChangeRequestAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ công khai sau khi được duyệt.
        var expiresAt = DateTime.UtcNow.AddDays(3);
        var route = CreateRoute("approved") with
        {
            CreatedByAppUserId = UserId,
            Visibility = "private"
        };
        var repository = new DangerousRouteRepositoryStub(route);
        var realtime = new DangerousRouteRealtimePublisherStub();
        var service = CreateService(repository, realtime);

        var created = await service.CreateDangerousRouteChangeRequestAsync(
            route.RouteId,
            UserId,
            new CreateDangerousRouteChangeRequest(
                "update", route.RouteName, route.Description,
                route.StartLatitude, route.StartLongitude,
                route.EndLatitude, route.EndLongitude, route.RiskLevel,
                ExpiresAt: expiresAt, Visibility: "public"));

        Assert.AreEqual("private", repository.Items.Single().Visibility);
        Assert.AreEqual("public", repository.Changes.Single().ProposedVisibility);
        Assert.IsFalse(realtime.LastWasPublic);

        await service.ReviewDangerousRouteChangeRequestAsync(
            created.ChangeRequestId,
            ModeratorId,
            new ReviewDangerousRouteChangeRequest(true, "Approved for public map"));

        Assert.AreEqual("public", repository.Items.Single().Visibility);
        Assert.AreEqual(expiresAt, repository.Items.Single().ExpiresAt);
    }

    [TestMethod]
    [TestCategory("UT255-01")]
    public async Task UT255_01_GetPendingDangerousRouteModerationRequestsAsync_PendingQueue_ReturnsAllRequestTypes()
    {
        // Arrange: Chuẩn bị hàng đợi có yêu cầu tạo, sửa và xóa.
        // Act: Gọi GetPendingDangerousRouteModerationRequestsAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả đúng các loại yêu cầu chờ duyệt.
        var creation = CreateRoute("pending") with { CreatedByAppUserId = UserId };
        var updateRoute = CreateRoute("approved") with { CreatedByAppUserId = UserId };
        var deleteRoute = CreateRoute("approved") with { CreatedByAppUserId = UserId };
        var repository = new DangerousRouteRepositoryStub(creation, updateRoute, deleteRoute);
        var service = CreateService(repository);
        await service.CreateDangerousRouteChangeRequestAsync(
            updateRoute.RouteId,
            UserId,
            new CreateDangerousRouteChangeRequest(
                "update", "Updated route", null, 10, 106, 10.1, 106.1, "medium"));
        await service.CreateDangerousRouteChangeRequestAsync(
            deleteRoute.RouteId,
            UserId,
            new CreateDangerousRouteChangeRequest("delete", null, null, null, null, null, null, null));

        var requests = await service.GetPendingDangerousRouteModerationRequestsAsync();

        CollectionAssert.AreEquivalent(
            new[] { "create", "update", "delete" },
            requests.Select(item => item.RequestType).ToArray());
        Assert.IsTrue(requests.All(item => item.Status == "pending"));
    }

    [TestMethod]
    [TestCategory("UT133-02")]
    public async Task UT133_02_SubmitSafetyVerificationAsync_FirstTwoSafeResponses_ArchiveRoute()
    {
        var route = CreateVerificationEligibleRoute();
        var routes = new DangerousRouteRepositoryStub(route);
        var verifications = new SafetyVerificationRepositoryStub(routes);
        var realtime = new DangerousRouteRealtimePublisherStub();
        var service = CreateService(routes, realtime, verifications);

        SafetyVerificationResponse? response = null;
        for (var index = 0; index < 2; index++)
        {
            response = await service.SubmitSafetyVerificationAsync(
                Guid.NewGuid(),
                new SubmitSafetyVerificationRequest(
                    Guid.NewGuid(), "dangerous_route", route.RouteId, "safe", 10.05, 106.05));
        }

        Assert.IsNotNull(response);
        Assert.IsTrue(response.TargetArchived);
        Assert.AreEqual("safe", response.Assessment);
        Assert.AreEqual("archived", routes.Items.Single().Status);
        Assert.AreEqual("archived", realtime.LastChanged?.Status);
    }

    [TestMethod]
    [TestCategory("UT133-07")]
    public async Task UT133_07_SubmitSafetyVerificationAsync_UnknownThenTwoSafeResponses_DoesNotArchiveEarly()
    {
        var route = CreateVerificationEligibleRoute();
        var routes = new DangerousRouteRepositoryStub(route);
        var verifications = new SafetyVerificationRepositoryStub(routes);
        var service = CreateService(routes, safetyVerifications: verifications);

        foreach (var response in new[] { "unknown", "safe", "safe" })
        {
            await service.SubmitSafetyVerificationAsync(
                Guid.NewGuid(),
                new SubmitSafetyVerificationRequest(
                    Guid.NewGuid(), "dangerous_route", route.RouteId, response, 10.05, 106.05));
        }

        Assert.AreEqual("approved", routes.Items.Single().Status);
    }

    [TestMethod]
    [TestCategory("UT133-01")]
    public async Task UT133_01_SubmitSafetyVerificationAsync_ExistingResponse_IsRejectedPermanently()
    {
        var route = CreateVerificationEligibleRoute();
        var routes = new DangerousRouteRepositoryStub(route);
        var verifications = new SafetyVerificationRepositoryStub(routes);
        var service = CreateService(routes, safetyVerifications: verifications);
        var userId = Guid.NewGuid();
        await service.SubmitSafetyVerificationAsync(
            userId,
            new SubmitSafetyVerificationRequest(
                Guid.NewGuid(), "dangerous_route", route.RouteId, "dangerous", 10.05, 106.05));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.SubmitSafetyVerificationAsync(
                userId,
                new SubmitSafetyVerificationRequest(
                    Guid.NewGuid(), "dangerous_route", route.RouteId, "safe", 10.05, 106.05)));
    }

    [TestMethod]
    [TestCategory("UT133-05")]
    public async Task UT133_05_SubmitSafetyVerificationAsync_TooFarFromRoute_IsRejected()
    {
        var route = CreateVerificationEligibleRoute();
        var routes = new DangerousRouteRepositoryStub(route);
        var service = CreateService(
            routes,
            safetyVerifications: new SafetyVerificationRepositoryStub(routes));

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.SubmitSafetyVerificationAsync(
                UserId,
                new SubmitSafetyVerificationRequest(
                    Guid.NewGuid(), "dangerous_route", route.RouteId, "safe", 11, 107)));
    }

    [TestMethod]
    [TestCategory("UT133-04")]
    public async Task UT133_04_SubmitSafetyVerificationAsync_PendingRoute_IsNotEligible()
    {
        var route = CreateRoute("pending");
        var routes = new DangerousRouteRepositoryStub(route);
        var service = CreateService(
            routes,
            safetyVerifications: new SafetyVerificationRepositoryStub(routes));

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.SubmitSafetyVerificationAsync(
                UserId,
                new SubmitSafetyVerificationRequest(
                    Guid.NewGuid(), "dangerous_route", route.RouteId, "safe", 10.05, 106.05)));
    }

    [TestMethod]
    [TestCategory("UT133-03")]
    public async Task UT133_03_SubmitSafetyVerificationAsync_NotNearExpiration_IsRejected()
    {
        var now = DateTime.UtcNow;
        var route = CreateRoute("approved") with
        {
            CreatedAt = now,
            UpdatedAt = now,
            ExpiresAt = now.AddHours(12),
            Visibility = "public"
        };
        var routes = new DangerousRouteRepositoryStub(route);
        var service = CreateService(
            routes,
            safetyVerifications: new SafetyVerificationRepositoryStub(routes));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.SubmitSafetyVerificationAsync(
                UserId,
                new SubmitSafetyVerificationRequest(
                    Guid.NewGuid(), "dangerous_route", route.RouteId, "safe", 10.05, 106.05)));
    }

    [TestMethod]
    [TestCategory("UT133-06")]
    public async Task UT133_06_SubmitSafetyVerificationAsync_TwoDangerousResponses_ExtendsRoute()
    {
        var route = CreateVerificationEligibleRoute();
        var originalExpiry = route.ExpiresAt;
        var routes = new DangerousRouteRepositoryStub(route);
        var verifications = new SafetyVerificationRepositoryStub(routes);
        var realtime = new DangerousRouteRealtimePublisherStub();
        var service = CreateService(routes, realtime, verifications);

        await service.SubmitSafetyVerificationAsync(
            Guid.NewGuid(),
            new SubmitSafetyVerificationRequest(
                Guid.NewGuid(), "dangerous_route", route.RouteId, "dangerous", 10.05, 106.05));
        var response = await service.SubmitSafetyVerificationAsync(
            Guid.NewGuid(),
            new SubmitSafetyVerificationRequest(
                Guid.NewGuid(), "dangerous_route", route.RouteId, "dangerous", 10.05, 106.05));

        Assert.IsTrue(response.TargetExtended);
        Assert.IsNotNull(response.ExtendedUntil);
        Assert.IsTrue(routes.Items.Single().ExpiresAt > originalExpiry);
        Assert.AreEqual(routes.Items.Single().ExpiresAt, realtime.LastChanged?.ExpiresAt);
    }

    private static MapService CreateService(
        IDangerousRouteRepository repository,
        IDangerousRouteRealtimePublisher? realtime = null,
        IMapSafetyVerificationRepository? safetyVerifications = null,
        IEvidenceFileStorage? storage = null,
        IMapModerationNotifier? moderationNotifier = null,
        ICheckpointRepository? checkpointRepository = null) => new(
        new MapProviderConfigurationStub(),
        new MapPlacesClientStub(),
        checkpointRepository: checkpointRepository,
        fileStorage: storage ?? new FileStorageStub(),
        dangerousRouteRepository: repository,
        dangerousRouteRealtimePublisher: realtime,
        safetyVerificationRepository: safetyVerifications,
        mapModerationNotifier: moderationNotifier);

    private static DangerousRouteData CreateRoute(string status) => new(
        Guid.NewGuid(), "Existing route", null, 10, 106, 10.1, 106.1,
        [new(10, 106), new(10.1, 106.1)], "high", status,
        null, null, null, null, null, "User", null, null, DateTime.UtcNow, DateTime.UtcNow);

    private static DangerousRouteData CreateVerificationEligibleRoute()
    {
        var now = DateTime.UtcNow;
        return CreateRoute("approved") with
        {
            CreatedAt = now.AddHours(-12),
            UpdatedAt = now.AddHours(-12),
            ExpiresAt = now.AddMinutes(30),
            Visibility = "public"
        };
    }

    private sealed class DangerousRouteRepositoryStub(params DangerousRouteData[] routes)
        : IDangerousRouteRepository
    {
        public List<DangerousRouteData> Items { get; } = [.. routes];
        public List<DangerousRouteChangeRequestData> Changes { get; } = [];

        public Task<IReadOnlyList<DangerousRouteData>> GetVisibleAsync(bool includeUnapproved, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DangerousRouteData>>(Items.Where(item => includeUnapproved || item.Status == "approved").ToArray());

        public Task<DangerousRouteData?> GetDetailAsync(Guid routeId, bool includeUnapproved, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item => item.RouteId == routeId && (includeUnapproved || item.Status == "approved")));

        public Task<IReadOnlyList<DangerousRouteData>> GetOwnedByUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DangerousRouteData>>(Items.Where(item => item.CreatedByAppUserId == userId).ToArray());

        public Task<DangerousRouteData> CreateAsync(CreateDangerousRouteData route, CancellationToken cancellationToken = default)
        {
            var created = new DangerousRouteData(
                route.RouteId, route.RouteName, route.Description, route.StartLatitude, route.StartLongitude,
                route.EndLatitude, route.EndLongitude, route.PathCoordinates, route.RiskLevel, route.Status,
                route.CreatedByAppUserId,
                route.CreatedByStaffId, route.ReviewedByStaffId, route.ImageFileName, route.ImageOwnerId,
                "Creator", null, null, route.CreatedAt, route.UpdatedAt, route.ExpiresAt, route.Visibility);
            Items.Add(created);
            return Task.FromResult(created);
        }

        public Task<DangerousRouteUpdateResult?> UpdateAsync(UpdateDangerousRouteData route, CancellationToken cancellationToken = default)
        {
            var index = Items.FindIndex(item => item.RouteId == route.RouteId);
            if (index < 0) return Task.FromResult<DangerousRouteUpdateResult?>(null);
            var current = Items[index];
            var updated = current with
            {
                RouteName = route.RouteName,
                Description = route.Description,
                StartLatitude = route.StartLatitude,
                StartLongitude = route.StartLongitude,
                EndLatitude = route.EndLatitude,
                EndLongitude = route.EndLongitude,
                PathCoordinates = route.PathCoordinates,
                RiskLevel = route.RiskLevel,
                Status = route.Status,
                Visibility = route.Visibility,
                ExpiresAt = route.ExpiresAt,
                ReviewedByStaffId = route.ReviewedByStaffId,
                ImageFileName = route.ReplacementImageFileName ?? current.ImageFileName,
                ImageOwnerId = route.ReplacementImageOwnerId ?? current.ImageOwnerId,
                UpdatedAt = route.UpdatedAt
            };
            Items[index] = updated;
            return Task.FromResult<DangerousRouteUpdateResult?>(new(
                updated,
                current.Status == "approved",
                current.ImageFileName,
                current.ImageOwnerId));
        }

        public Task<DangerousRouteDeleteResult?> DeleteAsync(Guid routeId, CancellationToken cancellationToken = default)
        {
            var route = Items.FirstOrDefault(item => item.RouteId == routeId);
            if (route is null) return Task.FromResult<DangerousRouteDeleteResult?>(null);
            Items.Remove(route);
            return Task.FromResult<DangerousRouteDeleteResult?>(new(
                route.Status == "approved", route.ImageFileName, route.ImageOwnerId));
        }

        public Task<DangerousRouteChangeRequestData?> GetPendingChangeRequestAsync(Guid routeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Changes.FirstOrDefault(item => item.RouteId == routeId && item.Status == "pending"));

        public Task<IReadOnlyList<DangerousRouteChangeRequestData>> GetPendingChangeRequestsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DangerousRouteChangeRequestData>>(Changes.Where(item => item.Status == "pending").ToArray());

        public Task<DangerousRouteChangeRequestData> CreateChangeRequestAsync(CreateDangerousRouteChangeRequestData request, CancellationToken cancellationToken = default)
        {
            var route = Items.Single(item => item.RouteId == request.RouteId);
            var created = new DangerousRouteChangeRequestData(
                request.ChangeRequestId, request.RouteId, request.RequestedByAppUserId, "User", request.RequestType,
                "pending", request.ProposedRouteName, request.ProposedDescription, request.ProposedStartLatitude,
                request.ProposedStartLongitude, request.ProposedEndLatitude, request.ProposedEndLongitude,
                request.ProposedPathCoordinates,
                request.ProposedRiskLevel, null, request.CreatedAt, null, route,
                request.ProposedExpiresAt, request.ProposedVisibility);
            Changes.Add(created);
            return Task.FromResult(created);
        }

        public Task<DangerousRouteChangeReviewResult?> ReviewChangeRequestAsync(
            Guid changeRequestId, Guid reviewerStaffId, bool approved, string? reviewNote, DateTime reviewedAt,
            CancellationToken cancellationToken = default)
        {
            var index = Changes.FindIndex(item => item.ChangeRequestId == changeRequestId);
            if (index < 0) return Task.FromResult<DangerousRouteChangeReviewResult?>(null);
            var request = Changes[index];
            var routeIndex = Items.FindIndex(item => item.RouteId == request.RouteId);
            var current = Items[routeIndex];
            var updated = approved && request.RequestType == "delete"
                ? current with { Status = "archived", ReviewedByStaffId = reviewerStaffId, UpdatedAt = reviewedAt }
                : approved && request.RequestType == "update"
                    ? current with
                    {
                        RouteName = request.ProposedRouteName!,
                        Description = request.ProposedDescription,
                        StartLatitude = request.ProposedStartLatitude!.Value,
                        StartLongitude = request.ProposedStartLongitude!.Value,
                        EndLatitude = request.ProposedEndLatitude!.Value,
                        EndLongitude = request.ProposedEndLongitude!.Value,
                        PathCoordinates = request.ProposedPathCoordinates!,
                        RiskLevel = request.ProposedRiskLevel!,
                        ExpiresAt = request.ProposedExpiresAt,
                        Visibility = request.ProposedVisibility ?? current.Visibility,
                        ReviewedByStaffId = reviewerStaffId,
                        UpdatedAt = reviewedAt
                    }
                    : current;
            Items[routeIndex] = updated;
            var reviewed = request with { Status = approved ? "valid" : "invalid", ReviewNote = reviewNote, ReviewedAt = reviewedAt, Route = updated };
            Changes[index] = reviewed;
            return Task.FromResult<DangerousRouteChangeReviewResult?>(new(reviewed, updated, current.Status == "approved"));
        }
    }

    private sealed class FileStorageStub : IEvidenceFileStorage
    {
        public List<(Guid OwnerId, string FileName)> DeletedFiles { get; } = [];
        public int UploadCount { get; private set; }

        public Task<EvidenceStoredFile> UploadAsync(
            Guid userId, Stream content, string fileName, string? contentType, long fileSizeBytes,
            CancellationToken cancellationToken = default)
        {
            UploadCount++;
            return Task.FromResult(new EvidenceStoredFile("stored-route.jpg", fileSizeBytes, "image"));
        }

        public Task<EvidenceFileContent?> DownloadAsync(
            Guid userId, string fileName, CancellationToken cancellationToken = default) =>
            Task.FromResult<EvidenceFileContent?>(new([1], "image/jpeg"));

        public Task DeleteAsync(
            Guid userId, string fileName, CancellationToken cancellationToken = default)
        {
            DeletedFiles.Add((userId, fileName));
            return Task.CompletedTask;
        }
    }

    private sealed class SafetyVerificationRepositoryStub(
        DangerousRouteRepositoryStub routes) : IMapSafetyVerificationRepository
    {
        private readonly List<SafetyVerificationData> _items = [];

        public Task<SafetyVerificationData?> GetByIdAsync(
            Guid verificationId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(item => item.VerificationId == verificationId));

        public Task<bool> HasResponseAsync(
            Guid userId,
            string targetType,
            Guid targetId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Any(item => item.UserId == userId
                && item.TargetType == targetType && item.TargetId == targetId));

        public Task<IReadOnlyList<SafetyVerificationData>> GetByUserAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SafetyVerificationData>>(
                _items.Where(item => item.UserId == userId).ToArray());

        public Task<SafetyVerificationData> CreateAsync(
            CreateSafetyVerificationData verification,
            CancellationToken cancellationToken = default)
        {
            var created = new SafetyVerificationData(
                verification.VerificationId,
                verification.UserId,
                verification.TargetType,
                verification.TargetId,
                verification.Response,
                verification.Latitude,
                verification.Longitude,
                verification.CreatedAt);
            _items.Add(created);
            return Task.FromResult(created);
        }

        public Task<SafetyVerificationSummaryData> GetSummaryAsync(
            string targetType,
            Guid targetId,
            CancellationToken cancellationToken = default)
        {
            var responses = _items.Where(item => item.TargetType == targetType
                && item.TargetId == targetId).ToArray();
            return Task.FromResult(new SafetyVerificationSummaryData(
                responses.Count(item => item.Response == "dangerous"),
                responses.Count(item => item.Response == "safe"),
                responses.Count(item => item.Response == "unknown")));
        }

        public Task<bool> ArchiveTargetAsync(
            string targetType,
            Guid targetId,
            DateTime updatedAt,
            CancellationToken cancellationToken = default)
        {
            var index = routes.Items.FindIndex(item => item.RouteId == targetId);
            if (targetType != "dangerous_route" || index < 0)
                return Task.FromResult(false);
            routes.Items[index] = routes.Items[index] with
            {
                Status = "archived",
                UpdatedAt = updatedAt
            };
            return Task.FromResult(true);
        }

        public Task<bool> ExtendTargetExpirationAsync(
            string targetType,
            Guid targetId,
            DateTime expiresAt,
            DateTime updatedAt,
            CancellationToken cancellationToken = default)
        {
            var index = routes.Items.FindIndex(item => item.RouteId == targetId);
            if (targetType != "dangerous_route" || index < 0)
                return Task.FromResult(false);
            routes.Items[index] = routes.Items[index] with
            {
                ExpiresAt = expiresAt,
                UpdatedAt = updatedAt
            };
            return Task.FromResult(true);
        }
    }

    private sealed class DangerousRouteRealtimePublisherStub : IDangerousRouteRealtimePublisher
    {
        public DangerousRouteResponse? LastChanged { get; private set; }
        public Guid? LastOwnerUserId { get; private set; }
        public bool LastWasPublic { get; private set; }

        public Task PublishChangedAsync(
            DangerousRouteResponse route,
            bool wasPublic,
            Guid? ownerUserId,
            CancellationToken cancellationToken = default)
        {
            LastChanged = route;
            LastOwnerUserId = ownerUserId;
            LastWasPublic = wasPublic;
            return Task.CompletedTask;
        }

        public Task PublishDeletedAsync(
            Guid routeId,
            bool wasPublic,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class MapModerationNotifierStub : IMapModerationNotifier
    {
        public Guid? RecipientUserId { get; private set; }
        public string? TargetType { get; private set; }
        public Guid? TargetId { get; private set; }
        public bool Approved { get; private set; }
        public string? ChangeRequestType { get; private set; }
        public string? PendingRequestType { get; private set; }
        public string? PendingTargetType { get; private set; }
        public Guid? PendingTargetId { get; private set; }

        public Task NotifyMapModerationRequestAsync(
            Guid requesterUserId,
            string targetType,
            Guid targetId,
            string targetName,
            string requestType,
            CancellationToken cancellationToken = default)
        {
            PendingRequestType = requestType;
            PendingTargetType = targetType;
            PendingTargetId = targetId;
            return Task.CompletedTask;
        }

        public Task<NotificationResponse> NotifyMapModerationResultAsync(
            Guid reviewerStaffId,
            Guid recipientUserId,
            string targetType,
            Guid targetId,
            string targetName,
            bool approved,
            string? reviewNote = null,
            string? changeRequestType = null,
            CancellationToken cancellationToken = default)
        {
            RecipientUserId = recipientUserId;
            TargetType = targetType;
            TargetId = targetId;
            Approved = approved;
            ChangeRequestType = changeRequestType;
            return Task.FromResult(new NotificationResponse
            {
                NotificationId = Guid.NewGuid(),
                NotificationType = "map_moderation_result",
                Title = "Map warning approved",
                Summary = targetName,
                CreatedAt = DateTime.UtcNow,
                IsRead = false
            });
        }
    }

    private sealed class MapProviderConfigurationStub : IMapProviderConfiguration
    {
        public MapProviderConfigurationData GetConfiguration() => new()
        {
            Provider = "Mapbox", ApiKey = "test", SdkVersion = "3.30.0", StyleUrl = "mapbox://styles/mapbox/streets-v12"
        };
    }

    private sealed class MapPlacesClientStub : IMapPlacesClient
    {
        public Task<IReadOnlyList<MapPlaceSuggestionData>> SearchAsync(string query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MapPlaceSuggestionData>>([]);
        public Task<MapPlaceDetailData?> GetDetailAsync(string placeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<MapPlaceDetailData?>(null);
        public Task<MapPlaceDetailData?> ReverseGeocodeAsync(
            double latitude,
            double longitude,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<MapPlaceDetailData?>(null);
    }
}

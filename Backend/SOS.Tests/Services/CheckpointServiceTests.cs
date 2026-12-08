using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Extensions.Options;
using SOS.BLL.Exceptions;
using SOS.BLL.Options;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.BLL.DTOs.Map;
using SOS.BLL.DTOs.Notifications;
using SOS.Shared.Constants;

namespace SOS.Tests.Services;

[TestClass]
public sealed class CheckpointServiceTests
{
    private static readonly Guid UserId = Guid.Parse("0199a001-0000-7000-8000-000000000001");
    private static readonly Guid ModeratorId = Guid.Parse("0199a002-0000-7000-8000-000000000001");

    [TestMethod]
    [TestCategory("UT040-01")]
    public async Task UT040_01_CreateCheckpointAsync_PublicWithoutExpiry_CreatesPending()
    {
        // Mục đích: xác minh CreateCheckpoint_PublicWithoutExpiry_CreatesPending khi người dùng tạo điểm công khai không hạn.
        // Arrange: người dùng tạo điểm công khai không hạn. Act: gửi checkpoint. Assert: pending, upload ảnh và thông báo duyệt.
        var repository = new CheckpointRepositoryStub();
        var storage = new FileStorageStub();
        var realtime = new CheckpointRealtimePublisherStub();
        var notifier = new MapModerationNotifierStub();
        var service = CreateService(repository, storage, realtime, notifier);
        var request = CreateUserRequest(Guid.NewGuid());

        var result = await service.CreateCheckpointAsync(
            UserId,
            request,
            CreateImage(),
            "safe-point.jpg",
            "image/jpeg",
            32);

        Assert.AreEqual("pending", result.Status);
        Assert.AreEqual("Community safe point", result.CheckpointName);
        Assert.AreEqual(UserId, repository.Items.Single().CreatedByAppUserId);
        Assert.AreEqual(request.ClientRequestId, repository.Items.Single().ClientRequestId);
        Assert.AreEqual(1, storage.UploadCount);
        Assert.AreEqual(1, repository.SaveCount);
        Assert.IsNotNull(result.ImageUrl);
        Assert.AreEqual(result.CheckpointId, realtime.LastChanged?.CheckpointId);
        Assert.IsFalse(realtime.LastWasPublic);
        Assert.AreEqual(UserId, realtime.LastOwnerUserId);
        Assert.AreEqual("create", notifier.PendingRequestType);
        Assert.AreEqual(NotificationConstants.CheckpointTarget, notifier.PendingTargetType);
        Assert.AreEqual(result.CheckpointId, notifier.PendingTargetId);
        Assert.IsNull(result.ExpiresAt);
    }

    [TestMethod]
    [TestCategory("UT040-09")]
    public async Task UT040_09_CreateCheckpointAsync_PrivateSubmission_CreatesApprovedPrivateItem()
    {
        // Mục đích: xác minh CreateCheckpoint_PrivateSubmission_CreatesApprovedPrivateItem khi người dùng chọn private.
        // Arrange: người dùng chọn private. Act: gửi checkpoint. Assert: approved private và không tạo yêu cầu duyệt công khai.
        var repository = new CheckpointRepositoryStub();
        var request = CreateUserRequest(Guid.NewGuid()) with { Visibility = "PRIVATE" };
        var notifier = new MapModerationNotifierStub();

        var result = await CreateService(
            repository, new FileStorageStub(), moderationNotifier: notifier).CreateCheckpointAsync(
            UserId, request, CreateImage(), "private.jpg", "image/jpeg", 32);

        Assert.AreEqual("private", result.Visibility);
        Assert.AreEqual("approved", result.Status);
        Assert.AreEqual("private", repository.Items.Single().Visibility);
        Assert.AreEqual("approved", repository.Items.Single().Status);
        Assert.IsNull(result.ExpiresAt);
        Assert.IsNull(notifier.PendingRequestType);
    }

    [TestMethod]
    [TestCategory("UT251-02")]
    public async Task UT251_02_GetCheckpointsAsync_ModeratorView_HidesPrivateItem()
    {
        // Mục đích: xác minh ViewCheckpoints_ModeratorView_HidesPrivateItem khi checkpoint private đã approved.
        // Arrange: checkpoint private đã approved. Act: xem danh sách moderation. Assert: không lộ checkpoint private.
        var privateCheckpoint = CreateEntity("approved") with
        {
            CreatedByAppUserId = UserId,
            Visibility = "private"
        };

        var result = await CreateService(
            new CheckpointRepositoryStub(privateCheckpoint),
            new FileStorageStub()).GetCheckpointsAsync(true);

        Assert.IsEmpty(result);
    }

    [TestMethod]
    [TestCategory("UT263-01")]
    public async Task UT263_01_UpdateOwnedPrivateCheckpointAsync_OwnPrivateItem_UpdatesDirectly()
    {
        // Mục đích: xác minh UpdateCheckpoint_OwnPrivateItem_UpdatesDirectly khi chủ sở hữu có checkpoint private.
        // Arrange: chủ sở hữu có checkpoint private. Act: sửa thông tin. Assert: cập nhật trực tiếp không tạo change request.
        var checkpoint = CreateEntity("approved") with
        {
            CreatedByAppUserId = UserId,
            Visibility = "private"
        };
        var repository = new CheckpointRepositoryStub(checkpoint);

        var result = await CreateService(repository, new FileStorageStub())
            .UpdateOwnedPrivateCheckpointAsync(
                checkpoint.CheckpointId,
                UserId,
                new UpdateCheckpointRequest(
                    "My updated checkpoint", "Private notes", checkpoint.Latitude,
                    checkpoint.Longitude, checkpoint.RiskLevel, "approved", "private"));

        Assert.AreEqual("My updated checkpoint", result.CheckpointName);
        Assert.AreEqual("private", result.Visibility);
        Assert.IsEmpty(repository.Changes);
        Assert.AreEqual(1, repository.UpdateCallCount);
    }

    [TestMethod]
    [TestCategory("UT040-10")]
    public async Task UT040_10_CreateCheckpointAsync_PastExpiry_IsRejectedBeforeUpload()
    {
        var repository = new CheckpointRepositoryStub();
        var storage = new FileStorageStub();
        var request = CreateUserRequest(Guid.NewGuid()) with
        {
            ExpiresAt = DateTime.UtcNow.AddMinutes(-1)
        };

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository, storage).CreateCheckpointAsync(
                UserId, request, CreateImage(), "checkpoint.jpg", "image/jpeg", 32));

        Assert.AreEqual(0, storage.UploadCount);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT040-11")]
    public async Task UT040_11_CreateCheckpointAsync_InvalidVisibility_IsRejectedBeforeUpload()
    {
        var storage = new FileStorageStub();
        var request = CreateUserRequest(Guid.NewGuid()) with { Visibility = "friends" };

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(new CheckpointRepositoryStub(), storage).CreateCheckpointAsync(
                UserId, request, CreateImage(), "invalid.jpg", "image/jpeg", 32));

        Assert.AreEqual(0, storage.UploadCount);
    }

    [TestMethod]
    [TestCategory("UT040-02")]
    public async Task UT040_02_CreateCheckpointAsync_RepeatedClientRequest_ReturnsExistingWithoutUploadingAgain()
    {
        var requestId = Guid.NewGuid();
        var existing = CreateEntity(status: "pending", clientRequestId: requestId) with
        {
            CreatedByAppUserId = UserId
        };
        var otherPending = Enumerable.Range(0, 2)
            .Select(index => CreateEntity("pending") with
            {
                CreatedByAppUserId = UserId,
                CreatedAt = DateTime.UtcNow.AddHours(-index - 1)
            })
            .ToArray();
        var repository = new CheckpointRepositoryStub([existing, .. otherPending]);
        var storage = new FileStorageStub();
        var notifier = new MapModerationNotifierStub();
        var service = CreateService(repository, storage, moderationNotifier: notifier);

        var result = await service.CreateCheckpointAsync(
            UserId,
            CreateUserRequest(requestId),
            CreateImage(),
            "safe-point.jpg",
            "image/jpeg",
            32);

        Assert.AreEqual(existing.CheckpointId, result.CheckpointId);
        Assert.AreEqual(0, storage.UploadCount);
        Assert.AreEqual(0, repository.SaveCount);
        Assert.HasCount(3, repository.Items);
        Assert.IsNull(notifier.PendingRequestType);
    }

    [TestMethod]
    [TestCategory("UT040-12")]
    public async Task UT040_12_CreateCheckpointAsync_ThreePendingPublicWarnings_ReturnsRateLimit()
    {
        var pending = Enumerable.Range(0, 3)
            .Select(index => CreateEntity("pending") with
            {
                CreatedByAppUserId = UserId,
                Visibility = "public",
                CreatedAt = DateTime.UtcNow.AddHours(-index - 1)
            })
            .ToArray();
        var repository = new CheckpointRepositoryStub(pending);
        var storage = new FileStorageStub();

        var exception = await Assert.ThrowsExactlyAsync<MapSubmissionLimitException>(() =>
            CreateService(repository, storage).CreateCheckpointAsync(
                UserId,
                CreateUserRequest(Guid.NewGuid()),
                CreateImage(),
                "checkpoint.jpg",
                "image/jpeg",
                32));

        StringAssert.Contains(exception.Message, "waiting for review");
        Assert.IsNull(exception.RetryAfterSeconds);
        Assert.AreEqual(0, storage.UploadCount);
    }

    [TestMethod]
    [TestCategory("UT040-13")]
    public async Task UT040_13_CreateCheckpointAsync_PrivateSubmissionWithinCooldown_ReturnsRetryAfter()
    {
        var recent = CreateEntity("approved") with
        {
            CreatedByAppUserId = UserId,
            Visibility = "private",
            CreatedAt = DateTime.UtcNow.AddMinutes(-1)
        };
        var repository = new CheckpointRepositoryStub(recent);
        var storage = new FileStorageStub();

        var exception = await Assert.ThrowsExactlyAsync<MapSubmissionLimitException>(() =>
            CreateService(repository, storage).CreateCheckpointAsync(
                UserId,
                CreateUserRequest(Guid.NewGuid()) with { Visibility = "private" },
                CreateImage(),
                "checkpoint.jpg",
                "image/jpeg",
                32));

        StringAssert.Contains(exception.Message, "2 minutes");
        Assert.IsTrue(exception.RetryAfterSeconds > 0);
        Assert.AreEqual(0, storage.UploadCount);
    }

    [TestMethod]
    [TestCategory("UT040-14")]
    public async Task UT040_14_CreateCheckpointAsync_TenPublicAndPrivateWarningsInWindow_ReturnsDailyLimit()
    {
        var submissions = Enumerable.Range(1, 10)
            .Select(index => CreateEntity("approved") with
            {
                CreatedByAppUserId = UserId,
                Visibility = index % 2 == 0 ? "public" : "private",
                CreatedAt = DateTime.UtcNow.AddHours(-index)
            })
            .ToArray();
        var repository = new CheckpointRepositoryStub(submissions);
        var storage = new FileStorageStub();

        var exception = await Assert.ThrowsExactlyAsync<MapSubmissionLimitException>(() =>
            CreateService(repository, storage).CreateCheckpointAsync(
                UserId,
                CreateUserRequest(Guid.NewGuid()) with { Visibility = "private" },
                CreateImage(),
                "checkpoint.jpg",
                "image/jpeg",
                32));

        StringAssert.Contains(exception.Message, "10 checkpoint items every 24 hours");
        Assert.IsTrue(exception.RetryAfterSeconds > 0);
        Assert.AreEqual(0, storage.UploadCount);
    }

    [TestMethod]
    [TestCategory("UT040-04")]
    public async Task UT040_04_CreateCheckpointAsync_WithImageAtMaximumSize_CreatesCheckpoint()
    {
        var repository = new CheckpointRepositoryStub();
        var storage = new FileStorageStub();

        var result = await CreateService(repository, storage).CreateCheckpointAsync(
            UserId, CreateUserRequest(Guid.NewGuid()), CreateImage(),
            "maximum.jpg", "image/jpeg", 10 * 1024 * 1024);

        Assert.AreEqual("pending", result.Status);
        Assert.AreEqual(1, storage.UploadCount);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT040-05")]
    public async Task UT040_05_CreateCheckpointAsync_ClientRequestOwnedByAnotherUser_RejectsBeforeUpload()
    {
        var requestId = Guid.NewGuid();
        var existing = CreateEntity("pending", requestId) with
        {
            CreatedByAppUserId = Guid.NewGuid()
        };
        var repository = new CheckpointRepositoryStub(existing);
        var storage = new FileStorageStub();

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            CreateService(repository, storage).CreateCheckpointAsync(
                UserId, CreateUserRequest(requestId), CreateImage(),
                "safe-point.jpg", "image/jpeg", 32));

        Assert.AreEqual("The client request id is already in use.", exception.Message);
        Assert.AreEqual(0, storage.UploadCount);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT040-06")]
    public async Task UT040_06_CreateCheckpointAsync_WhenRepositoryCreateFails_DeletesUploadedImageAndDoesNotPublish()
    {
        var failure = new InvalidOperationException("Checkpoint persistence failed.");
        var repository = new CheckpointRepositoryStub { CreateFailure = failure };
        var storage = new FileStorageStub();
        var realtime = new CheckpointRealtimePublisherStub();

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            CreateService(repository, storage, realtime).CreateCheckpointAsync(
                UserId, CreateUserRequest(Guid.NewGuid()), CreateImage(),
                "safe-point.jpg", "image/jpeg", 32));

        Assert.AreSame(failure, exception);
        Assert.AreEqual(1, storage.UploadCount);
        Assert.AreEqual(1, storage.DeleteCount);
        Assert.AreEqual("stored-image.jpg", storage.LastDeletedFileName);
        Assert.IsFalse(storage.LastDeleteCancellationToken.CanBeCanceled);
        Assert.IsNull(realtime.LastChanged);
    }

    [TestMethod]
    [TestCategory("UT040-07")]
    public async Task UT040_07_CreateCheckpointAsync_WhenUploadIsNotImage_DeletesUploadAndRejectsBeforeCreate()
    {
        var repository = new CheckpointRepositoryStub();
        var storage = new FileStorageStub { UploadedMediaType = "video" };

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository, storage).CreateCheckpointAsync(
                UserId, CreateUserRequest(Guid.NewGuid()), CreateImage(),
                "checkpoint.mp4", "video/mp4", 32));

        StringAssert.Contains(exception.Message, "must be an image");
        Assert.AreEqual(1, storage.UploadCount);
        Assert.AreEqual(1, storage.DeleteCount);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT040-08")]
    public async Task UT040_08_CreateCheckpointAsync_WithImageAboveMaximumSize_RejectsBeforeLookupOrUpload()
    {
        var repository = new CheckpointRepositoryStub();
        var storage = new FileStorageStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository, storage).CreateCheckpointAsync(
                UserId, CreateUserRequest(Guid.NewGuid()), CreateImage(),
                "too-large.jpg", "image/jpeg", 10 * 1024 * 1024 + 1));

        Assert.AreEqual(0, repository.ClientRequestLookupCount);
        Assert.AreEqual(0, storage.UploadCount);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT251-01")]
    public async Task UT251_01_GetCheckpointsAsync_PublicView_ReturnsOnlyApproved()
    {
        // Mục đích: xác minh ViewCheckpoints_PublicView_ReturnsOnlyApproved khi approved, pending và rejected cùng tồn tại.
        // Arrange: approved, pending và rejected cùng tồn tại. Act: xem bản đồ công khai. Assert: chỉ checkpoint approved xuất hiện.
        var repository = new CheckpointRepositoryStub(
            CreateEntity(status: "approved"),
            CreateEntity(status: "pending"),
            CreateEntity(status: "rejected"));
        var service = CreateService(repository, new FileStorageStub());

        var result = await service.GetCheckpointsAsync();

        Assert.HasCount(1, result);
        Assert.AreEqual("approved", result.Single().Status);
    }

    [TestMethod]
    [TestCategory("UT250-01")]
    public async Task UT250_01_GetCheckpointAsync_PendingItem_HiddenFromPublic()
    {
        // Mục đích: xác minh ViewCheckpointDetails_PendingItem_HiddenFromPublic khi checkpoint pending.
        // Arrange: checkpoint pending. Act: xem chi tiết ở public và moderator. Assert: public không thấy, moderator thấy.
        var pending = CreateEntity(status: "pending");
        var repository = new CheckpointRepositoryStub(pending);
        var service = CreateService(repository, new FileStorageStub());

        var publicResult = await service.GetCheckpointAsync(pending.CheckpointId);
        var moderatorResult = await service.GetCheckpointAsync(
            pending.CheckpointId,
            includeUnapproved: true);

        Assert.IsNull(publicResult);
        Assert.IsNotNull(moderatorResult);
    }

    [TestMethod]
    [TestCategory("UT246-01")]
    public async Task UT246_01_CreateManagedCheckpointAsync_ModeratorValidRequest_CreatesApprovedItem()
    {
        // Mục đích: xác minh CreateCheckpoint_ModeratorValidRequest_CreatesApprovedItem khi Map Moderator gửi thông tin và ảnh hợp lệ.
        // Arrange: Map Moderator gửi thông tin và ảnh hợp lệ. Act: tạo checkpoint quản lý. Assert: approved và ghi đúng staff tạo/duyệt.
        var repository = new CheckpointRepositoryStub();
        var storage = new FileStorageStub();
        var service = CreateService(repository, storage);
        var request = new CreateManagedCheckpointRequest(
            "Police assistance point",
            "Open all day",
            10.7772,
            106.7015,
            "low",
            "approved");

        var result = await service.CreateManagedCheckpointAsync(
            ModeratorId,
            request,
            CreateImage(),
            "moderator-checkpoint.jpg",
            "image/jpeg",
            32);

        var entity = repository.Items.Single();
        Assert.AreEqual("approved", result.Status);
        Assert.AreEqual(ModeratorId, entity.CreatedByStaffId);
        Assert.AreEqual(ModeratorId, entity.ReviewedByStaffId);
        Assert.AreEqual(ModeratorId, entity.ImageOwnerId);
        Assert.IsNotNull(result.ImageUrl);
        Assert.AreEqual(1, storage.UploadCount);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT246-02")]
    public async Task UT246_02_CreateManagedCheckpointAsync_WithoutImage_IsRejectedBeforePersistence()
    {
        var repository = new CheckpointRepositoryStub();
        var storage = new FileStorageStub();
        var request = new CreateManagedCheckpointRequest(
            "Police assistance point", null, 10.7772, 106.7015, "low", "approved");

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository, storage).CreateManagedCheckpointAsync(
                ModeratorId, request, null, null, null, 0));

        StringAssert.Contains(exception.Message, "checkpoint photo");
        Assert.AreEqual(0, storage.UploadCount);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT041-01")]
    public async Task UT041_01_UpdateCheckpointAsync_ValidRequest_UpdatesAllManagedFields()
    {
        var checkpoint = CreateEntity(status: "pending");
        checkpoint = checkpoint with
        {
            ImageOwnerId = UserId,
            ImageFileName = "old-image.jpg"
        };
        var repository = new CheckpointRepositoryStub(checkpoint);
        var storage = new FileStorageStub();
        var service = CreateService(repository, storage);
        var request = new UpdateCheckpointRequest(
            "Updated checkpoint",
            "Reviewed by moderator",
            10.78,
            106.71,
            "high",
            "approved");

        var result = await service.UpdateCheckpointAsync(
            checkpoint.CheckpointId,
            ModeratorId,
            request,
            CreateImage(),
            "replacement.jpg",
            "image/jpeg",
            32);

        Assert.AreEqual("Updated checkpoint", result.CheckpointName);
        Assert.AreEqual("approved", result.Status);
        Assert.AreEqual("high", result.RiskLevel);
        Assert.AreEqual(10.78, result.Latitude, 0.000001);
        Assert.AreEqual(106.71, result.Longitude, 0.000001);
        var updated = repository.Items.Single();
        Assert.AreEqual(ModeratorId, updated.ReviewedByStaffId);
        Assert.AreEqual(ModeratorId, updated.ImageOwnerId);
        Assert.AreEqual("stored-image.jpg", updated.ImageFileName);
        Assert.AreEqual(1, storage.UploadCount);
        Assert.AreEqual(1, storage.DeleteCount);
        Assert.AreEqual("old-image.jpg", storage.LastDeletedFileName);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT041-02")]
    public async Task UT041_02_UpdateCheckpointAsync_ApprovedCheckpoint_PublishesPreviousVisibility()
    {
        var checkpoint = CreateEntity(status: "approved");
        var realtime = new CheckpointRealtimePublisherStub();
        var service = CreateService(
            new CheckpointRepositoryStub(checkpoint),
            new FileStorageStub(),
            realtime);

        await service.UpdateCheckpointAsync(
            checkpoint.CheckpointId,
            ModeratorId,
            new UpdateCheckpointRequest(
                "Archived checkpoint",
                null,
                10.77,
                106.70,
                "low",
                "archived"),
            null,
            null,
            null,
            0);

        Assert.AreEqual(checkpoint.CheckpointId, realtime.LastChanged?.CheckpointId);
        Assert.IsTrue(realtime.LastWasPublic);
    }

    [TestMethod]
    [TestCategory("UT041-03")]
    public async Task UT041_03_UpdateCheckpointAsync_MissingCheckpoint_ThrowsKeyNotFoundException()
    {
        var service = CreateService(
            new CheckpointRepositoryStub(),
            new FileStorageStub());

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.UpdateCheckpointAsync(
                Guid.NewGuid(),
                ModeratorId,
                new UpdateCheckpointRequest(
                    "Missing checkpoint",
                    null,
                    10.77,
                    106.70,
                    "unknown",
                    "pending"),
                null,
                null,
                null,
                0));
    }

    [TestMethod]
    [TestCategory("UT041-04")]
    public async Task UT041_04_UpdateCheckpointAsync_WithoutNewImage_KeepsExistingImage()
    {
        var checkpoint = CreateEntity(status: "approved");
        checkpoint = checkpoint with
        {
            ImageOwnerId = UserId,
            ImageFileName = "existing-image.jpg"
        };
        var repository = new CheckpointRepositoryStub(checkpoint);
        var storage = new FileStorageStub();
        var service = CreateService(repository, storage);

        await service.UpdateCheckpointAsync(
            checkpoint.CheckpointId,
            ModeratorId,
            new UpdateCheckpointRequest(
                "Updated without photo",
                null,
                10.77,
                106.70,
                "low",
                "approved"),
            null,
            null,
            null,
            0);

        var updated = repository.Items.Single();
        Assert.AreEqual(UserId, updated.ImageOwnerId);
        Assert.AreEqual("existing-image.jpg", updated.ImageFileName);
        Assert.AreEqual(0, storage.UploadCount);
        Assert.AreEqual(0, storage.DeleteCount);
    }

    [TestMethod]
    [TestCategory("UT041-05")]
    public async Task UT041_05_UpdateCheckpointAsync_WithNameAtMaximumLength_UpdatesCheckpoint()
    {
        var checkpoint = CreateEntity(status: "pending");
        var repository = new CheckpointRepositoryStub(checkpoint);
        var name = new string('C', 150);

        var result = await CreateService(repository, new FileStorageStub()).UpdateCheckpointAsync(
            checkpoint.CheckpointId, ModeratorId,
            new UpdateCheckpointRequest(name, null, 10.77, 106.70, "low", "approved"),
            null, null, null, 0);

        Assert.AreEqual(name, result.CheckpointName);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT041-06")]
    public async Task UT041_06_UpdateCheckpointAsync_MissingCheckpoint_RejectsBeforeUploadAndDoesNotPublish()
    {
        var repository = new CheckpointRepositoryStub();
        var storage = new FileStorageStub();
        var realtime = new CheckpointRealtimePublisherStub();

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            CreateService(repository, storage, realtime).UpdateCheckpointAsync(
                Guid.NewGuid(), ModeratorId,
                new UpdateCheckpointRequest(
                    "Missing checkpoint", null, 10.77, 106.70, "low", "approved"),
                CreateImage(), "replacement.jpg", "image/jpeg", 32));

        Assert.AreEqual(0, storage.UploadCount);
        Assert.AreEqual(0, storage.DeleteCount);
        Assert.IsNull(storage.LastDeletedFileName);
        Assert.IsNull(realtime.LastChanged);
    }

    [TestMethod]
    [TestCategory("UT041-07")]
    public async Task UT041_07_UpdateCheckpointAsync_WithInvalidStatus_RejectsBeforeUploadOrUpdate()
    {
        var checkpoint = CreateEntity("pending");
        var repository = new CheckpointRepositoryStub(checkpoint);
        var storage = new FileStorageStub();

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository, storage).UpdateCheckpointAsync(
                checkpoint.CheckpointId, ModeratorId,
                new UpdateCheckpointRequest(
                    "Valid name", null, 10.77, 106.70, "low", "invalid"),
                CreateImage(), "replacement.jpg", "image/jpeg", 32));

        Assert.AreEqual("Checkpoint status is invalid. (Parameter 'value')", exception.Message);
        Assert.AreEqual(0, storage.UploadCount);
        Assert.AreEqual(0, repository.UpdateCallCount);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT042-01")]
    public async Task UT042_01_DeleteCheckpointAsync_ExistingItem_RemovesRecordAndImage()
    {
        // Mục đích: xác minh DeleteCheckpoint_ExistingItem_RemovesRecordAndImage khi checkpoint approved có ảnh.
        // Arrange: checkpoint approved có ảnh. Act: xóa checkpoint. Assert: bản ghi và ảnh đều bị xóa.
        var checkpoint = CreateEntity(status: "approved");
        checkpoint = checkpoint with
        {
            ImageOwnerId = UserId,
            ImageFileName = "stored-image.jpg"
        };
        var repository = new CheckpointRepositoryStub(checkpoint);
        var storage = new FileStorageStub();
        var service = CreateService(repository, storage);

        var deleted = await service.DeleteCheckpointAsync(checkpoint.CheckpointId);

        Assert.IsTrue(deleted);
        Assert.HasCount(0, repository.Items);
        Assert.AreEqual(1, repository.SaveCount);
        Assert.AreEqual(1, storage.DeleteCount);
        Assert.AreEqual("stored-image.jpg", storage.LastDeletedFileName);
    }

    [TestMethod]
    [TestCategory("UT042-02")]
    public async Task UT042_02_DeleteCheckpointAsync_MissingCheckpoint_ReturnsFalse()
    {
        var repository = new CheckpointRepositoryStub();
        var storage = new FileStorageStub();
        var service = CreateService(repository, storage);

        var deleted = await service.DeleteCheckpointAsync(Guid.NewGuid());

        Assert.IsFalse(deleted);
        Assert.AreEqual(0, repository.SaveCount);
        Assert.AreEqual(0, storage.DeleteCount);
    }

    [TestMethod]
    [TestCategory("UT042-03")]
    public async Task UT042_03_DeleteCheckpointAsync_CheckpointWithoutImage_DeletesWithoutStorageCall()
    {
        var checkpoint = CreateEntity(status: "pending") with
        {
            CreatedByAppUserId = UserId
        };
        var repository = new CheckpointRepositoryStub(checkpoint);
        var storage = new FileStorageStub();
        var realtime = new CheckpointRealtimePublisherStub();

        var deleted = await CreateService(repository, storage, realtime)
            .DeleteCheckpointAsync(checkpoint.CheckpointId);

        Assert.IsTrue(deleted);
        Assert.AreEqual(1, repository.SaveCount);
        Assert.AreEqual(0, storage.DeleteCount);
        Assert.AreEqual(checkpoint.CheckpointId, realtime.LastDeletedId);
        Assert.IsFalse(realtime.LastWasPublic);
        Assert.AreEqual(UserId, realtime.LastOwnerUserId);
    }

    [TestMethod]
    [TestCategory("UT042-04")]
    public async Task UT042_04_DeleteCheckpointAsync_WhenStorageDeleteFails_PropagatesAfterRepositoryDeleteWithoutPublishing()
    {
        var checkpoint = CreateEntity("approved") with
        {
            ImageOwnerId = UserId,
            ImageFileName = "stored-image.jpg"
        };
        var repository = new CheckpointRepositoryStub(checkpoint);
        var failure = new InvalidOperationException("Storage delete failed.");
        var storage = new FileStorageStub { DeleteFailure = failure };
        var realtime = new CheckpointRealtimePublisherStub();

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            CreateService(repository, storage, realtime).DeleteCheckpointAsync(checkpoint.CheckpointId));

        Assert.AreSame(failure, exception);
        Assert.HasCount(0, repository.Items);
        Assert.AreEqual(1, repository.SaveCount);
        Assert.AreEqual(1, storage.DeleteCount);
        Assert.IsNull(realtime.LastDeletedId);
    }

    [TestMethod]
    [TestCategory("UT243-01")]
    public async Task UT243_01_CreateCheckpointChangeRequestAsync_OwnPublicItem_CreatesPendingChange()
    {
        // Mục đích: xác minh UpdateCheckpoint_OwnPublicItem_CreatesPendingChange khi chủ sở hữu có checkpoint public.
        // Arrange: chủ sở hữu có checkpoint public. Act: yêu cầu sửa. Assert: change request pending, dữ liệu công khai giữ nguyên.
        var checkpoint = CreateEntity(status: "approved") with
        {
            CreatedByAppUserId = UserId,
            ExpiresAt = DateTime.UtcNow.AddHours(1)
        };
        var repository = new CheckpointRepositoryStub(checkpoint);
        var realtime = new CheckpointRealtimePublisherStub();
        var service = CreateService(repository, new FileStorageStub(), realtime);

        var result = await service.CreateCheckpointChangeRequestAsync(
            checkpoint.CheckpointId,
            UserId,
            new CreateCheckpointChangeRequest("update", "Safer checkpoint", "New details", 10.79, 106.72, "medium"),
            null,
            null,
            null,
            0);

        Assert.AreEqual("pending", result.Status);
        Assert.AreEqual("update", result.RequestType);
        Assert.AreEqual("Existing checkpoint", repository.Items.Single().CheckpointName);
        Assert.HasCount(1, repository.Changes);
        Assert.AreEqual(checkpoint.Latitude, repository.Changes.Single().ProposedLatitude);
        Assert.AreEqual(checkpoint.Longitude, repository.Changes.Single().ProposedLongitude);
        Assert.AreEqual(checkpoint.RiskLevel, repository.Changes.Single().ProposedRiskLevel);
        Assert.IsNull(repository.Changes.Single().ProposedImageFileName);
        Assert.AreEqual(checkpoint.CheckpointId, realtime.LastChanged?.CheckpointId);
        Assert.IsTrue(realtime.LastWasPublic);
    }

    [TestMethod]
    [TestCategory("UT259-02")]
    public async Task UT259_02_ReviewCheckpointChangeRequestAsync_RequestedPublicVisibility_RemainsPrivateUntilApproval()
    {
        var expiresAt = DateTime.UtcNow.AddDays(2);
        var checkpoint = CreateEntity(status: "approved") with
        {
            CreatedByAppUserId = UserId,
            Visibility = "private"
        };
        var repository = new CheckpointRepositoryStub(checkpoint);
        var realtime = new CheckpointRealtimePublisherStub();
        var service = CreateService(repository, new FileStorageStub(), realtime);

        var created = await service.CreateCheckpointChangeRequestAsync(
            checkpoint.CheckpointId,
            UserId,
            new CreateCheckpointChangeRequest(
                "update", checkpoint.CheckpointName, checkpoint.Description,
                checkpoint.Latitude, checkpoint.Longitude, checkpoint.RiskLevel,
                "public", expiresAt),
            null, null, null, 0);

        Assert.AreEqual("private", repository.Items.Single().Visibility);
        Assert.AreEqual("public", repository.Changes.Single().ProposedVisibility);
        Assert.IsFalse(realtime.LastWasPublic);

        await service.ReviewCheckpointChangeRequestAsync(
            created.ChangeRequestId,
            ModeratorId,
            new ReviewCheckpointChangeRequest(true, "Approved for public map"));

        Assert.AreEqual("public", repository.Items.Single().Visibility);
        Assert.AreEqual(expiresAt, repository.Items.Single().ExpiresAt);
    }

    [TestMethod]
    [TestCategory("UT243-02")]
    public async Task UT243_02_CreateCheckpointChangeRequestAsync_OwnerUpdateWithImage_IsRejected()
    {
        var checkpoint = CreateEntity(status: "approved") with { CreatedByAppUserId = UserId };
        var service = CreateService(new CheckpointRepositoryStub(checkpoint), new FileStorageStub());

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.CreateCheckpointChangeRequestAsync(
                checkpoint.CheckpointId,
                UserId,
                new CreateCheckpointChangeRequest("update", "Safer checkpoint", "New details", null, null, null),
                new MemoryStream([1]),
                "replacement.jpg",
                "image/jpeg",
                1));
    }

    [TestMethod]
    [TestCategory("UT259-01")]
    public async Task UT259_01_ReviewCheckpointChangeRequestAsync_ApproveDelete_ArchivesAndNotifies()
    {
        // Mục đích: xác minh ReviewCheckpoint_ApproveDelete_ArchivesAndNotifies khi yêu cầu xóa đang pending.
        // Arrange: yêu cầu xóa đang pending. Act: Map Moderator duyệt. Assert: checkpoint archived và chủ nhận thông báo.
        var checkpoint = CreateEntity(status: "approved") with { CreatedByAppUserId = UserId };
        var repository = new CheckpointRepositoryStub(checkpoint);
        var notifier = new MapModerationNotifierStub();
        var service = CreateService(repository, new FileStorageStub(), moderationNotifier: notifier);
        var created = await service.CreateCheckpointChangeRequestAsync(
            checkpoint.CheckpointId,
            UserId,
            new CreateCheckpointChangeRequest("delete", null, null, null, null, null),
            null,
            null,
            null,
            0);

        var reviewed = await service.ReviewCheckpointChangeRequestAsync(
            created.ChangeRequestId,
            ModeratorId,
            new ReviewCheckpointChangeRequest(true, "Confirmed obsolete"));

        Assert.AreEqual("approved", reviewed.Status);
        Assert.AreEqual("archived", repository.Items.Single().Status);
        Assert.AreEqual(UserId, notifier.RecipientUserId);
        Assert.AreEqual("delete", notifier.ChangeRequestType);
        Assert.IsTrue(notifier.Approved);
    }

    private static MapService CreateService(
        ICheckpointRepository repository,
        IEvidenceFileStorage storage,
        ICheckpointRealtimePublisher? realtime = null,
        IMapModerationNotifier? moderationNotifier = null,
        MapSubmissionLimitOptions? submissionLimits = null) =>
        new(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            repository,
            storage,
            realtimePublisher: realtime,
            mapModerationNotifier: moderationNotifier,
            submissionLimits: Options.Create(
                submissionLimits ?? new MapSubmissionLimitOptions()));

    private static CreateCheckpointRequest CreateUserRequest(Guid clientRequestId) =>
        new(
            clientRequestId,
            "Community safe point",
            "Near the main entrance",
            10.7772,
            106.7015,
            10.7773,
            106.7016,
            "low");

    private static MemoryStream CreateImage() => new(new byte[32]);

    private static CheckpointData CreateEntity(
        string status,
        Guid? clientRequestId = null) =>
        new(
            Guid.NewGuid(),
            clientRequestId,
            "Existing checkpoint",
            "Existing description",
            10.7772,
            106.7015,
            "low",
            status,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            DateTime.UtcNow.AddDays(-1),
            DateTime.UtcNow.AddDays(-1));

    private sealed class CheckpointRepositoryStub(params CheckpointData[] checkpoints)
        : ICheckpointRepository
    {
        public List<CheckpointData> Items { get; } = [.. checkpoints];
        public List<CheckpointChangeRequestData> Changes { get; } = [];
        public int SaveCount { get; private set; }
        public int ClientRequestLookupCount { get; private set; }
        public int UpdateCallCount { get; private set; }
        public Exception? CreateFailure { get; init; }

        public Task<IReadOnlyList<CheckpointData>> GetVisibleAsync(
            bool includeUnapproved,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CheckpointData>>(
                Items
                    .Where(item => includeUnapproved || item.Status == "approved")
                    .OrderByDescending(item => item.CreatedAt)
                    .ToArray());

        public Task<CheckpointData?> GetDetailAsync(
            Guid checkpointId,
            bool includeUnapproved,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item =>
                item.CheckpointId == checkpointId
                && (includeUnapproved || item.Status == "approved")));

        public Task<CheckpointData?> GetByClientRequestIdAsync(
            Guid clientRequestId,
            CancellationToken cancellationToken = default)
        {
            ClientRequestLookupCount++;
            return Task.FromResult(Items.FirstOrDefault(item => item.ClientRequestId == clientRequestId));
        }

        public Task<IReadOnlyList<CheckpointData>> GetOwnedByUserAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CheckpointData>>(
                Items.Where(item => item.CreatedByAppUserId == userId).ToArray());

        public Task<CheckpointData> CreateAsync(
            CreateCheckpointData checkpoint,
            CancellationToken cancellationToken = default)
        {
            if (CreateFailure is not null) throw CreateFailure;
            var data = new CheckpointData(
                checkpoint.CheckpointId,
                checkpoint.ClientRequestId,
                checkpoint.CheckpointName,
                checkpoint.Description,
                checkpoint.Latitude,
                checkpoint.Longitude,
                checkpoint.RiskLevel,
                checkpoint.Status,
                checkpoint.ImageFileName,
                checkpoint.ImageOwnerId,
                checkpoint.CreatedByAppUserId,
                checkpoint.CreatedByStaffId,
                checkpoint.ReviewedByStaffId,
                null,
                null,
                null,
                checkpoint.CreatedAt,
                checkpoint.UpdatedAt,
                checkpoint.Visibility,
                checkpoint.ExpiresAt);
            Items.Add(data);
            SaveCount++;
            return Task.FromResult(data);
        }

        public Task<CheckpointUpdateResult?> UpdateAsync(
            UpdateCheckpointData checkpoint,
            CancellationToken cancellationToken = default)
        {
            UpdateCallCount++;
            var index = Items.FindIndex(item => item.CheckpointId == checkpoint.CheckpointId);
            if (index < 0) return Task.FromResult<CheckpointUpdateResult?>(null);
            var current = Items[index];
            var updated = current with
            {
                CheckpointName = checkpoint.CheckpointName,
                Description = checkpoint.Description,
                Latitude = checkpoint.Latitude,
                Longitude = checkpoint.Longitude,
                RiskLevel = checkpoint.RiskLevel,
                Status = checkpoint.Status,
                ReviewedByStaffId = checkpoint.ReviewedByStaffId,
                ImageFileName = checkpoint.ReplacementImageFileName ?? current.ImageFileName,
                ImageOwnerId = checkpoint.ReplacementImageOwnerId ?? current.ImageOwnerId,
                Visibility = checkpoint.Visibility,
                ExpiresAt = checkpoint.ExpiresAt,
                UpdatedAt = checkpoint.UpdatedAt
            };
            Items[index] = updated;
            SaveCount++;
            return Task.FromResult<CheckpointUpdateResult?>(new CheckpointUpdateResult(
                updated,
                current.Status == "approved",
                current.ImageFileName,
                current.ImageOwnerId));
        }

        public Task<CheckpointDeleteResult?> DeleteAsync(
            Guid checkpointId,
            CancellationToken cancellationToken = default)
        {
            var checkpoint = Items.FirstOrDefault(item => item.CheckpointId == checkpointId);
            if (checkpoint is null) return Task.FromResult<CheckpointDeleteResult?>(null);
            Items.Remove(checkpoint);
            SaveCount++;
            return Task.FromResult<CheckpointDeleteResult?>(new CheckpointDeleteResult(
                checkpoint.Status == "approved",
                checkpoint.CreatedByAppUserId,
                checkpoint.ImageFileName,
                checkpoint.ImageOwnerId));
        }

        public Task<CheckpointChangeRequestData?> GetPendingChangeRequestAsync(
            Guid checkpointId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Changes.FirstOrDefault(item =>
                item.CheckpointId == checkpointId && item.Status == "pending"));

        public Task<CheckpointChangeRequestData?> GetChangeRequestAsync(
            Guid changeRequestId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Changes.FirstOrDefault(item => item.ChangeRequestId == changeRequestId));

        public Task<IReadOnlyList<CheckpointChangeRequestData>> GetPendingChangeRequestsAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CheckpointChangeRequestData>>(
                Changes.Where(item => item.Status == "pending").ToArray());

        public Task<CheckpointChangeRequestData> CreateChangeRequestAsync(
            CreateCheckpointChangeRequestData request,
            CancellationToken cancellationToken = default)
        {
            var checkpoint = Items.Single(item => item.CheckpointId == request.CheckpointId);
            var change = new CheckpointChangeRequestData(
                request.ChangeRequestId,
                request.CheckpointId,
                request.RequestedByAppUserId,
                "Test user",
                request.RequestType,
                "pending",
                request.ProposedCheckpointName,
                request.ProposedDescription,
                request.ProposedLatitude,
                request.ProposedLongitude,
                request.ProposedRiskLevel,
                request.ProposedImageFileName,
                request.ProposedImageOwnerId,
                null,
                request.CreatedAt,
                request.CreatedAt,
                null,
                checkpoint,
                request.ProposedVisibility,
                request.ProposedExpiresAt);
            Changes.Add(change);
            SaveCount++;
            return Task.FromResult(change);
        }

        public Task<CheckpointChangeReviewResult?> ReviewChangeRequestAsync(
            Guid changeRequestId,
            Guid reviewerStaffId,
            bool approved,
            string? reviewNote,
            DateTime reviewedAt,
            CancellationToken cancellationToken = default)
        {
            var changeIndex = Changes.FindIndex(item => item.ChangeRequestId == changeRequestId);
            if (changeIndex < 0) return Task.FromResult<CheckpointChangeReviewResult?>(null);
            var current = Changes[changeIndex];
            var checkpointIndex = Items.FindIndex(item => item.CheckpointId == current.CheckpointId);
            var checkpoint = Items[checkpointIndex];
            var wasPublic = checkpoint.Status == "approved";
            if (approved && current.RequestType == "update")
            {
                checkpoint = checkpoint with
                {
                    CheckpointName = current.ProposedCheckpointName!,
                    Description = current.ProposedDescription,
                    Latitude = current.ProposedLatitude!.Value,
                    Longitude = current.ProposedLongitude!.Value,
                    RiskLevel = current.ProposedRiskLevel!,
                    Visibility = current.ProposedVisibility ?? checkpoint.Visibility,
                    ExpiresAt = current.ProposedExpiresAt,
                    ReviewedByStaffId = reviewerStaffId,
                    UpdatedAt = reviewedAt
                };
            }
            else if (approved && current.RequestType == "delete")
            {
                checkpoint = checkpoint with
                {
                    Status = "archived",
                    ReviewedByStaffId = reviewerStaffId,
                    UpdatedAt = reviewedAt
                };
            }
            Items[checkpointIndex] = checkpoint;
            var reviewed = current with
            {
                Status = approved ? "approved" : "rejected",
                ReviewNote = reviewNote,
                UpdatedAt = reviewedAt,
                ReviewedAt = reviewedAt,
                Checkpoint = checkpoint
            };
            Changes[changeIndex] = reviewed;
            SaveCount++;
            return Task.FromResult<CheckpointChangeReviewResult?>(new CheckpointChangeReviewResult(
                reviewed,
                checkpoint,
                wasPublic,
                null,
                null,
                approved ? null : current.ProposedImageFileName,
                approved ? null : current.ProposedImageOwnerId));
        }
    }

    private sealed class MapModerationNotifierStub : IMapModerationNotifier
    {
        public Guid? RecipientUserId { get; private set; }
        public string? ChangeRequestType { get; private set; }
        public bool Approved { get; private set; }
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
            ChangeRequestType = changeRequestType;
            Approved = approved;
            return Task.FromResult(new NotificationResponse
            {
                NotificationId = Guid.NewGuid(),
                NotificationType = NotificationConstants.MapModerationResultType,
                Title = "Map request reviewed",
                Summary = targetName,
                CreatedAt = DateTime.UtcNow,
                IsRead = false
            });
        }
    }

    private sealed class FileStorageStub : IEvidenceFileStorage
    {
        public int UploadCount { get; private set; }
        public int DeleteCount { get; private set; }
        public string? LastDeletedFileName { get; private set; }
        public CancellationToken LastDeleteCancellationToken { get; private set; }
        public string UploadedMediaType { get; init; } = "image";
        public Exception? DeleteFailure { get; init; }

        public Task<EvidenceStoredFile> UploadAsync(
            Guid userId,
            Stream content,
            string fileName,
            string? contentType,
            long fileSizeBytes,
            CancellationToken cancellationToken = default)
        {
            UploadCount++;
            return Task.FromResult(new EvidenceStoredFile(
                "stored-image.jpg",
                fileSizeBytes,
                UploadedMediaType));
        }

        public Task<EvidenceFileContent?> DownloadAsync(
            Guid userId,
            string fileName,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<EvidenceFileContent?>(new EvidenceFileContent(
                new byte[] { 1, 2, 3 },
                "image/jpeg"));

        public Task DeleteAsync(
            Guid userId,
            string fileName,
            CancellationToken cancellationToken = default)
        {
            DeleteCount++;
            LastDeletedFileName = fileName;
            LastDeleteCancellationToken = cancellationToken;
            if (DeleteFailure is not null) throw DeleteFailure;
            return Task.CompletedTask;
        }
    }

    private sealed class CheckpointRealtimePublisherStub : ICheckpointRealtimePublisher
    {
        public CheckpointResponse? LastChanged { get; private set; }
        public Guid? LastDeletedId { get; private set; }
        public bool LastWasPublic { get; private set; }
        public Guid? LastOwnerUserId { get; private set; }

        public Task PublishChangedAsync(
            CheckpointResponse checkpoint,
            bool wasPublic,
            Guid? ownerUserId,
            CancellationToken cancellationToken = default)
        {
            LastChanged = checkpoint;
            LastWasPublic = wasPublic;
            LastOwnerUserId = ownerUserId;
            return Task.CompletedTask;
        }

        public Task PublishDeletedAsync(
            Guid checkpointId,
            bool wasPublic,
            Guid? ownerUserId,
            CancellationToken cancellationToken = default)
        {
            LastDeletedId = checkpointId;
            LastWasPublic = wasPublic;
            LastOwnerUserId = ownerUserId;
            return Task.CompletedTask;
        }
    }

    private sealed class MapProviderConfigurationStub : IMapProviderConfiguration
    {
        public MapProviderConfigurationData GetConfiguration() =>
            new()
            {
                Provider = "Mapbox",
                ApiKey = "test-key",
                SdkVersion = "3.30.0",
                StyleUrl = "mapbox://styles/mapbox/streets-v12"
            };
    }

    private sealed class MapPlacesClientStub : IMapPlacesClient
    {
        public Task<IReadOnlyList<MapPlaceSuggestionData>> SearchAsync(
            string query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MapPlaceSuggestionData>>([]);

        public Task<MapPlaceDetailData?> GetDetailAsync(
            string placeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<MapPlaceDetailData?>(null);

        public Task<MapPlaceDetailData?> ReverseGeocodeAsync(
            double latitude,
            double longitude,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<MapPlaceDetailData?>(null);
    }
}

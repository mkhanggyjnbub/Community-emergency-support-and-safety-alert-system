using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Security;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.DTOs.Evidence;
using SOS.BLL.Exceptions;

namespace SOS.Tests.Services;

[TestClass]
public sealed class EvidenceServiceTests
{
    [TestMethod]
    [TestCategory("UT034-02")]
    public async Task UT034_02_CreatePinAsync_CreatePinAsyncRejectsPinThatIsNotExactlySixDigits_CreatePinAsyncRejectsPinThatIsNotExactlySixDigits()
    {
        var service = new EvidenceService(
            new EvidenceRepositoryStub(),
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        var request = new CreateEvidencePinRequest(Guid.NewGuid(), "12345", "12345");

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.CreatePinAsync(request));

        StringAssert.Contains(exception.Message, "six digits");
    }

    [TestMethod]
    // Thiết kế nghiệm thu: UTD-08.03-01, gồm cả năm dòng dữ liệu kiểm thử.
    [TestCategory("BR123-01")]
    [DataRow("000000", true, DisplayName = "UT034_06_CreatePinAsync_CreatePinAsyncAcceptsExactlySixAsciiDigits000000True_CreatePinAsyncAcceptsExactlySixAsciiDigits")]
    [DataRow("12345", false, DisplayName = "UT034_07_CreatePinAsync_CreatePinAsyncAcceptsExactlySixAsciiDigits12345False_CreatePinAsyncAcceptsExactlySixAsciiDigits")]
    [DataRow("1234567", false, DisplayName = "UT034_08_CreatePinAsync_CreatePinAsyncAcceptsExactlySixAsciiDigits1234567False_CreatePinAsyncAcceptsExactlySixAsciiDigits")]
    [DataRow("12345a", false, DisplayName = "UT034_09_CreatePinAsync_CreatePinAsyncAcceptsExactlySixAsciiDigits12345aFalse_CreatePinAsyncAcceptsExactlySixAsciiDigits")]
    [DataRow("١٢٣٤٥٦", false, DisplayName = "UT034_10_CreatePinAsync_CreatePinAsyncAcceptsExactlySixAsciiDigitsFalse_CreatePinAsyncAcceptsExactlySixAsciiDigits")]
    public async Task CreatePinAsync_AcceptsExactlySixAsciiDigits(
        string pin, bool accepted)
    {
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        var request = new CreateEvidencePinRequest(Guid.NewGuid(), pin, pin);

        if (accepted)
        {
            var response = await service.CreatePinAsync(request);
            Assert.IsTrue(response.HasPin);
            Assert.IsNotNull(repository.Password);
            Assert.IsTrue(BCrypt.Net.BCrypt.Verify(pin, repository.Password.PasswordHash));
            Assert.AreEqual(1, repository.SaveChangesCallCount);
        }
        else
        {
            var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                service.CreatePinAsync(request));
            Assert.AreEqual("PIN must contain exactly six digits.", error.Message);
            Assert.AreEqual(0, repository.UserExistsCallCount);
            Assert.IsNull(repository.Password);
            Assert.AreEqual(0, repository.SaveChangesCallCount);
        }
    }

    [TestMethod]
    [TestCategory("UT034-01")]
    public async Task UT034_01_CreatePinAsync_CreatePinAsyncStoresBcryptHashInsteadOfPlainPin_CreatePinAsyncStoresBcryptHashInsteadOfPlainPin()
    {
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(
            repository,
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        var request = new CreateEvidencePinRequest(Guid.NewGuid(), "123456", "123456");

        var response = await service.CreatePinAsync(request);

        Assert.IsTrue(response.IsEnabled);
        Assert.IsTrue(response.HasPin);
        Assert.IsNotNull(repository.Password);
        Assert.AreNotEqual(request.Pin, repository.Password.PasswordHash);
        Assert.IsTrue(BCrypt.Net.BCrypt.Verify(request.Pin, repository.Password.PasswordHash));
        Assert.AreEqual(1, repository.SaveChangesCallCount);
    }

    [TestMethod]
    [TestCategory("UT034-03")]
    public async Task UT034_03_CreatePinAsync_WhenPinAlreadyExists_RejectsWithoutReplacingHash()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());
        await service.CreatePinAsync(new CreateEvidencePinRequest(userId, "123456", "123456"));
        var originalHash = repository.Password!.PasswordHash;

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.CreatePinAsync(new CreateEvidencePinRequest(userId, "654321", "654321")));

        Assert.AreEqual("An evidence PIN already exists.", exception.Message);
        Assert.AreEqual(originalHash, repository.Password.PasswordHash);
        Assert.AreEqual(1, repository.SaveChangesCallCount);
    }

    [TestMethod]
    [TestCategory("UT034-04")]
    public async Task UT034_04_CreatePinAsync_WithMismatchedConfirmation_RejectsBeforeRepositoryLookup()
    {
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.CreatePinAsync(new CreateEvidencePinRequest(Guid.NewGuid(), "123456", "654321")));

        Assert.AreEqual("PIN confirmation does not match.", exception.Message);
        Assert.AreEqual(0, repository.UserExistsCallCount);
        Assert.AreEqual(0, repository.GetPasswordCallCount);
        Assert.AreEqual(0, repository.SaveChangesCallCount);
    }

    [TestMethod]
    [TestCategory("UT034-05")]
    public async Task UT034_05_CreatePinAsync_WhenUserDoesNotExist_ThrowsWithoutSaving()
    {
        var repository = new EvidenceRepositoryStub { UserExists = false };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.CreatePinAsync(new CreateEvidencePinRequest(Guid.NewGuid(), "123456", "123456")));

        Assert.AreEqual(1, repository.UserExistsCallCount);
        Assert.AreEqual(0, repository.GetPasswordCallCount);
        Assert.IsNull(repository.Password);
        Assert.AreEqual(0, repository.SaveChangesCallCount);
    }

    [TestMethod]
    [TestCategory("UT237-01")]
    public async Task UT237_01_SetAccessAsync_SetAccessAsyncCannotTurnOffInitializedEvidence_SetAccessAsyncCannotTurnOffInitializedEvidence()
    {
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(
            repository,
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        var userId = Guid.NewGuid();
        await service.CreatePinAsync(
            new CreateEvidencePinRequest(userId, "123456", "123456"));

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.SetAccessAsync(new SetEvidenceAccessRequest(userId, false, null)));

        Assert.AreEqual(
            "Evidence cannot be turned off after it has been initialized.",
            exception.Message);
        Assert.IsTrue(repository.Password!.IsEnabled);
        Assert.AreEqual(1, repository.SaveChangesCallCount);
    }

    [TestMethod]
    [TestCategory("UT035-01")]
    public async Task UT035_01_ChangePinAsync_WithValidCurrentPin_ReplacesTheHash()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(
            repository,
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        await service.CreatePinAsync(
            new CreateEvidencePinRequest(userId, "123456", "123456"));
        var previousHash = repository.Password!.PasswordHash;

        var response = await service.ChangePinAsync(
            new ChangeEvidencePinRequest(userId, "123456", "654321", "654321"));

        Assert.IsTrue(response.IsValid);
        Assert.AreNotEqual(previousHash, repository.Password.PasswordHash);
        Assert.IsTrue(BCrypt.Net.BCrypt.Verify("654321", repository.Password.PasswordHash));
        Assert.IsFalse(BCrypt.Net.BCrypt.Verify("123456", repository.Password.PasswordHash));
        Assert.AreEqual(0, repository.Password.FailedAttemptCount);
        Assert.IsNull(repository.Password.LockedUntil);
    }

    [TestMethod]
    [TestCategory("UT035-02")]
    public async Task UT035_02_ChangePinAsync_WithInvalidCurrentPin_DoesNotReplaceTheHash()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(
            repository,
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        await service.CreatePinAsync(
            new CreateEvidencePinRequest(userId, "123456", "123456"));
        var previousHash = repository.Password!.PasswordHash;

        var response = await service.ChangePinAsync(
            new ChangeEvidencePinRequest(userId, "000000", "654321", "654321"));

        Assert.IsFalse(response.IsValid);
        Assert.AreEqual(previousHash, repository.Password.PasswordHash);
        Assert.AreEqual(1, repository.Password.FailedAttemptCount);
    }

    [TestMethod]
    [TestCategory("UT035-03")]
    public async Task UT035_03_ChangePinAsync_ChangePinAsyncRejectsMismatchedNewPinConfirmation_ChangePinAsyncRejectsMismatchedNewPinConfirmation()
    {
        var service = new EvidenceService(
            new EvidenceRepositoryStub(),
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        var request = new ChangeEvidencePinRequest(
            Guid.NewGuid(),
            "123456",
            "654321",
            "654320");

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.ChangePinAsync(request));

        StringAssert.Contains(exception.Message, "confirmation");
    }

    [TestMethod]
    [TestCategory("UT035-04")]
    public async Task UT035_04_ChangePinAsync_ChangePinAsyncRejectsNewPinThatMatchesCurrentPin_ChangePinAsyncRejectsNewPinThatMatchesCurrentPin()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(
            repository,
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        await service.CreatePinAsync(
            new CreateEvidencePinRequest(userId, "123456", "123456"));
        var previousHash = repository.Password!.PasswordHash;

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.ChangePinAsync(
                new ChangeEvidencePinRequest(userId, "123456", "123456", "123456")));

        StringAssert.Contains(exception.Message, "different");
        Assert.AreEqual(previousHash, repository.Password.PasswordHash);
    }

    [TestMethod]
    [TestCategory("UT035-05")]
    public async Task UT035_05_ChangePinAsync_OnFifthWrongAttempt_LocksForFifteenMinutes()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());
        await service.CreatePinAsync(new CreateEvidencePinRequest(userId, "123456", "123456"));
        var originalHash = repository.Password!.PasswordHash;

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var response = await service.ChangePinAsync(
                new ChangeEvidencePinRequest(userId, "000000", "654321", "654321"));
            Assert.IsFalse(response.IsValid);
            Assert.IsNull(response.LockedUntil);
        }

        var before = DateTime.UtcNow.AddMinutes(15);
        var fifth = await service.ChangePinAsync(
            new ChangeEvidencePinRequest(userId, "000000", "654321", "654321"));
        var after = DateTime.UtcNow.AddMinutes(15);

        Assert.IsFalse(fifth.IsValid);
        Assert.AreEqual(5, repository.Password.FailedAttemptCount);
        Assert.IsNotNull(fifth.LockedUntil);
        Assert.IsTrue(fifth.LockedUntil >= before && fifth.LockedUntil <= after);
        Assert.AreEqual(originalHash, repository.Password.PasswordHash);
    }

    [TestMethod]
    [TestCategory("UT035-06")]
    public async Task UT035_06_ChangePinAsync_WhileLocked_ReturnsExistingLockWithoutSavingAgain()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());
        await service.CreatePinAsync(new CreateEvidencePinRequest(userId, "123456", "123456"));
        for (var attempt = 0; attempt < 5; attempt++)
            await service.ChangePinAsync(new ChangeEvidencePinRequest(userId, "000000", "654321", "654321"));
        var lockedUntil = repository.Password!.LockedUntil;
        var saveCount = repository.SaveChangesCallCount;
        var hash = repository.Password.PasswordHash;

        var response = await service.ChangePinAsync(
            new ChangeEvidencePinRequest(userId, "123456", "654321", "654321"));

        Assert.IsFalse(response.IsValid);
        Assert.AreEqual(lockedUntil, response.LockedUntil);
        Assert.AreEqual(5, repository.Password.FailedAttemptCount);
        Assert.AreEqual(hash, repository.Password.PasswordHash);
        Assert.AreEqual(saveCount, repository.SaveChangesCallCount);
    }

    [TestMethod]
    [TestCategory("UT035-07")]
    public async Task UT035_07_ChangePinAsync_WhenPinDoesNotExist_ThrowsWithoutSaving()
    {
        var repository = new EvidenceRepositoryStub();
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.ChangePinAsync(new ChangeEvidencePinRequest(
                Guid.NewGuid(), "123456", "654321", "654321")));

        Assert.AreEqual("Create an evidence PIN first.", exception.Message);
        Assert.AreEqual(0, repository.SaveChangesCallCount);
    }

    [TestMethod]
    [TestCategory("UT036-01")]
    public async Task UT036_01_CreateAsync_CreateAsyncReturnsExistingEvidenceForRepeatedClientRequestId_CreateAsyncReturnsExistingEvidenceForRepeatedClientRequestId()
    {
        var userId = Guid.NewGuid();
        var clientRequestId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(
            repository,
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        await service.CreatePinAsync(
            new CreateEvidencePinRequest(userId, "123456", "123456"));
        var request = new CreateEvidenceRequest(
            clientRequestId,
            userId,
            "123456",
            null,
            "Idempotent evidence",
            null,
            [new EvidenceAttachmentRequest(
                "image",
                "https://example.test/evidence.jpg",
                42,
                DateTime.UtcNow,
                1)]);

        var first = await service.CreateAsync(request);
        var repeated = await service.CreateAsync(request);

        Assert.AreEqual(clientRequestId, first.EvidenceId);
        Assert.AreEqual(first.EvidenceId, repeated.EvidenceId);
        Assert.AreEqual(1, repository.AddEvidenceCallCount);
    }

    [TestMethod]
    [TestCategory("UT036-02")]
    public async Task UT036_02_CreateAsync_WhenQuotaExceeded_ReturnsRetryDelayWithoutSaving()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true, CreateRetryAfterSeconds = 120 };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());
        await service.CreatePinAsync(new CreateEvidencePinRequest(userId, "123456", "123456"));
        var request = new CreateEvidenceRequest(Guid.NewGuid(), userId, "123456", null,
            "New evidence", null,
            [new EvidenceAttachmentRequest("image", "https://example.test/evidence.jpg", 42, null, 1)]);

        var error = await Assert.ThrowsExactlyAsync<EvidenceRateLimitException>(
            () => service.CreateAsync(request));

        Assert.AreEqual(120, error.RetryAfterSeconds);
        Assert.AreEqual(0, repository.AddEvidenceCallCount);
    }

    [TestMethod]
    [TestCategory("UT036-03")]
    public async Task UT036_03_CreateAsync_WithMaximumAttachmentCount_CreatesEvidence()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());
        await service.CreatePinAsync(new CreateEvidencePinRequest(userId, "123456", "123456"));
        var attachments = Enumerable.Range(1, 5).Select(index =>
            new EvidenceAttachmentRequest("image", $"file-{index}.jpg", 42, null, index)).ToList();

        var result = await service.CreateAsync(new CreateEvidenceRequest(
            Guid.NewGuid(), userId, "123456", null, "Five attachments", null, attachments));

        Assert.HasCount(5, result.Attachments);
        Assert.AreEqual(1, repository.AddEvidenceCallCount);
    }

    [TestMethod]
    [TestCategory("UT036-04")]
    public async Task UT036_04_CreateAsync_WithWrongPin_ThrowsBeforeEvidenceLookupOrInsert()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());
        await service.CreatePinAsync(new CreateEvidencePinRequest(userId, "123456", "123456"));

        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.CreateAsync(ValidCreateRequest(userId, "000000")));

        Assert.AreEqual(0, repository.GetEvidenceByIdCallCount);
        Assert.AreEqual(0, repository.TryAddEvidenceCallCount);
        Assert.AreEqual(0, repository.AddEvidenceCallCount);
    }

    [TestMethod]
    [TestCategory("UT036-05")]
    public async Task UT036_05_CreateAsync_WithForeignSosRequest_RejectsWithoutInsert()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true, SosRequestOwnedByUser = false };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());
        await service.CreatePinAsync(new CreateEvidencePinRequest(userId, "123456", "123456"));
        var request = ValidCreateRequest(userId);
        request = request with { SosRequestId = Guid.NewGuid() };

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.CreateAsync(request));

        Assert.AreEqual("The SOS request does not belong to this user.", exception.Message);
        Assert.AreEqual(1, repository.SosOwnershipCallCount);
        Assert.AreEqual(0, repository.TryAddEvidenceCallCount);
    }

    [TestMethod]
    [TestCategory("UT036-06")]
    public async Task UT036_06_CreateAsync_WithMoreThanFiveAttachments_RejectsWithoutInsert()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());
        await service.CreatePinAsync(new CreateEvidencePinRequest(userId, "123456", "123456"));
        var attachments = Enumerable.Range(1, 6)
            .Select(index => new EvidenceAttachmentRequest("image", $"file-{index}.jpg", 42, null, index))
            .ToList();
        var request = new CreateEvidenceRequest(
            Guid.NewGuid(), userId, "123456", null, "Evidence", null, attachments);

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.CreateAsync(request));

        Assert.AreEqual("Evidence must contain between one and five attachments.", exception.Message);
        Assert.AreEqual(0, repository.TryAddEvidenceCallCount);
    }

    [TestMethod]
    [TestCategory("UT036-07")]
    public async Task UT036_07_CreateAsync_WithTwoAudioAttachments_RejectsWithoutInsert()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());
        await service.CreatePinAsync(new CreateEvidencePinRequest(userId, "123456", "123456"));
        var request = new CreateEvidenceRequest(
            Guid.NewGuid(), userId, "123456", null, "Evidence", null,
            [
                new EvidenceAttachmentRequest("audio", "audio-1.mp3", 42, null, 1),
                new EvidenceAttachmentRequest("audio", "audio-2.mp3", 42, null, 2)
            ]);

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.CreateAsync(request));

        Assert.AreEqual("Evidence can contain at most one audio attachment.", exception.Message);
        Assert.AreEqual(0, repository.TryAddEvidenceCallCount);
    }

    [TestMethod]
    [TestCategory("UT036-08")]
    public async Task UT036_08_CreateAsync_WhenConcurrentInsertReturnsExisting_ReturnsExistingEvidence()
    {
        var userId = Guid.NewGuid();
        var request = ValidCreateRequest(userId);
        var existing = new Evidence
        {
            EvidenceId = request.ClientRequestId,
            EvidenceGroupId = request.ClientRequestId,
            OwnerUserId = userId,
            EvidenceTitle = "Concurrent evidence",
            VersionNumber = 1,
            VersionStatus = "ACTIVE",
            CreatedAt = DateTime.UtcNow
        };
        var repository = new EvidenceRepositoryStub
        {
            UserExists = true,
            ConcurrentExisting = existing
        };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());
        await service.CreatePinAsync(new CreateEvidencePinRequest(userId, "123456", "123456"));

        var result = await service.CreateAsync(request);

        Assert.AreEqual(existing.EvidenceId, result.EvidenceId);
        Assert.AreEqual("Concurrent evidence", result.EvidenceTitle);
        Assert.AreEqual(1, repository.TryAddEvidenceCallCount);
        Assert.AreEqual(0, repository.AddEvidenceCallCount);
    }

    [TestMethod]
    [TestCategory("UT238-01")]
    public async Task UT238_01_UpdateAsync_SosMetadataOnly_CreatesNewVersion()
    {
        // Arrange: bằng chứng SOS thuộc chủ, có PIN và tệp gốc không thay đổi.
        var userId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var sosRequestId = Guid.NewGuid();
        var capturedAt = DateTime.UtcNow;
        var current = SosEvidence(userId, groupId, sosRequestId, capturedAt);
        var repository = new EvidenceRepositoryStub
        {
            UserExists = true,
            SosRequestOwnedByUser = true,
            GroupEvidence = [current]
        };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());
        await service.CreatePinAsync(new CreateEvidencePinRequest(userId, "123456", "123456"));

        // Act: cập nhật tiêu đề và mô tả của bằng chứng.
        var result = await service.UpdateAsync(groupId, new UpdateEvidenceRequest(
            Guid.NewGuid(), userId, "123456", sosRequestId, "Updated title", "Updated content",
            [new EvidenceAttachmentRequest("audio", "https://example.test/sos.m4a", 42, capturedAt, 1)]));

        // Assert: metadata mới được lưu trong một phiên bản mới, liên kết SOS được giữ nguyên.
        Assert.AreEqual("Updated title", result.EvidenceTitle);
        Assert.AreEqual("Updated content", result.Description);
        Assert.AreEqual(sosRequestId, result.SosRequestId);
        Assert.AreEqual(1, repository.CreateVersionCallCount);
    }

    [TestMethod]
    [TestCategory("UT238-02")]
    public async Task UT238_02_UpdateAsync_ChangedSosAttachment_RejectsWithoutVersion()
    {
        // Arrange: bằng chứng SOS có tệp ghi âm đã được chụp tại thời điểm sự cố.
        var userId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var sosRequestId = Guid.NewGuid();
        var capturedAt = DateTime.UtcNow;
        var repository = new EvidenceRepositoryStub
        {
            UserExists = true,
            SosRequestOwnedByUser = true,
            GroupEvidence = [SosEvidence(userId, groupId, sosRequestId, capturedAt)]
        };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());
        await service.CreatePinAsync(new CreateEvidencePinRequest(userId, "123456", "123456"));

        // Act: thử thay URL tệp SOS đã lưu.
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.UpdateAsync(groupId, new UpdateEvidenceRequest(
                Guid.NewGuid(), userId, "123456", sosRequestId, "Updated title", null,
                [new EvidenceAttachmentRequest("audio", "https://example.test/replaced.m4a", 42, capturedAt, 1)])));

        // Assert: từ chối thay tệp và không tạo phiên bản bằng chứng mới.
        Assert.AreEqual("Files captured for SOS evidence cannot be changed or removed.", exception.Message);
        Assert.AreEqual(0, repository.CreateVersionCallCount);
    }

    [TestMethod]
    [TestCategory("UT037-01")]
    public async Task UT037_01_GetAllAsync_GetAllAsyncReturnsMetadataWithoutProtectedFileUrls_GetAllAsyncReturnsMetadataWithoutProtectedFileUrls()
    {
        var userId = Guid.NewGuid();
        var evidenceId = Guid.NewGuid();
        var evidence = new Evidence
        {
            EvidenceId = evidenceId,
            EvidenceGroupId = evidenceId,
            OwnerUserId = userId,
            EvidenceTitle = "Visible metadata",
            VersionNumber = 1,
            VersionStatus = "ACTIVE",
            CreatedAt = DateTime.UtcNow,
            Attachments =
            [
                new EvidenceAttachment
                {
                    EvidenceAttachmentId = Guid.NewGuid(),
                    EvidenceId = evidenceId,
                    MediaType = "image",
                    FileUrl = "https://protected.example.test/file.jpg",
                    FileSizeBytes = 42,
                    SortOrder = 1,
                    CreatedAt = DateTime.UtcNow
                }
            ]
        };
        var repository = new EvidenceRepositoryStub
        {
            ActiveEvidence = [evidence]
        };
        var service = new EvidenceService(
            repository,
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());

        var result = await service.GetAllAsync(userId);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("Visible metadata", result[0].EvidenceTitle);
        Assert.AreEqual(string.Empty, result[0].Attachments[0].FileUrl);
    }

    [TestMethod]
    [TestCategory("UT037-02")]
    public async Task UT037_02_GetAllAsync_WhenNoEvidenceExists_ReturnsEmptyList()
    {
        var repository = new EvidenceRepositoryStub();
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());

        var result = await service.GetAllAsync(Guid.NewGuid());

        Assert.HasCount(0, result);
        Assert.AreEqual(1, repository.GetActiveCallCount);
    }

    [TestMethod]
    [TestCategory("UT037-03")]
    public async Task UT037_03_GetAllAsync_WithEmptyUserId_RejectsBeforeRepositoryLookup()
    {
        var repository = new EvidenceRepositoryStub();
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.GetAllAsync(Guid.Empty));

        Assert.AreEqual(0, repository.GetActiveCallCount);
    }

    [TestMethod]
    [TestCategory("UT037-04")]
    public async Task UT037_04_GetAllAsync_WhenRepositoryFails_PropagatesFailure()
    {
        var repository = new EvidenceRepositoryStub
        {
            GetActiveFailure = new InvalidOperationException("database unavailable")
        };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => service.GetAllAsync(Guid.NewGuid()));

        Assert.AreEqual("database unavailable", exception.Message);
        Assert.AreEqual(1, repository.GetActiveCallCount);
    }

    private static CreateEvidenceRequest ValidCreateRequest(Guid userId, string pin = "123456") => new(
        Guid.NewGuid(), userId, pin, null, "Evidence", null,
        [new EvidenceAttachmentRequest("image", "evidence.jpg", 42, null, 1)]);

    private static Evidence SosEvidence(
        Guid userId,
        Guid groupId,
        Guid sosRequestId,
        DateTime capturedAt) => new()
        {
            EvidenceId = Guid.NewGuid(),
            EvidenceGroupId = groupId,
            OwnerUserId = userId,
            SosRequestId = sosRequestId,
            EvidenceTitle = "SOS audio",
            VersionNumber = 1,
            VersionStatus = "ACTIVE",
            CreatedAt = capturedAt,
            Attachments =
            [
                new EvidenceAttachment
                {
                    EvidenceAttachmentId = Guid.NewGuid(),
                    EvidenceId = Guid.NewGuid(),
                    MediaType = "audio",
                    FileUrl = "https://example.test/sos.m4a",
                    FileSizeBytes = 42,
                    CapturedAt = capturedAt,
                    SortOrder = 1,
                    CreatedAt = capturedAt
                }
            ]
        };

    private sealed class EvidenceRepositoryStub : IEvidenceRepository
    {
        public bool UserExists { get; init; }
        public EvidencePassword? Password { get; private set; }
        public int SaveChangesCallCount { get; private set; }
        public int AddEvidenceCallCount { get; private set; }
        public int? CreateRetryAfterSeconds { get; init; }
        public IReadOnlyList<Evidence> ActiveEvidence { get; init; } = [];
        public IReadOnlyList<Evidence> GroupEvidence { get; init; } = [];
        public int GetActiveCallCount { get; private set; }
        public int CreateVersionCallCount { get; private set; }
        public int UserExistsCallCount { get; private set; }
        public int GetPasswordCallCount { get; private set; }
        public int GetEvidenceByIdCallCount { get; private set; }
        public int TryAddEvidenceCallCount { get; private set; }
        public int SosOwnershipCallCount { get; private set; }
        public bool SosRequestOwnedByUser { get; init; }
        public Evidence? ConcurrentExisting { get; init; }
        public Exception? GetActiveFailure { get; init; }
        private readonly Dictionary<Guid, Evidence> _evidence = [];

        public Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            UserExistsCallCount++;
            return Task.FromResult(UserExists);
        }

        public Task<bool> SosRequestOwnedByUserAsync(Guid sosRequestId, Guid userId, CancellationToken cancellationToken = default)
        {
            SosOwnershipCallCount++;
            return Task.FromResult(SosRequestOwnedByUser);
        }

        public Task<bool> EvidenceFileReferencedAsync(Guid ownerUserId, string fileName, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<EvidencePassword?> GetPasswordAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            GetPasswordCallCount++;
            return Task.FromResult(Password);
        }

        public Task AddPasswordAsync(EvidencePassword password, CancellationToken cancellationToken = default)
        {
            Password = password;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Evidence>> GetActiveAsync(Guid ownerUserId, CancellationToken cancellationToken = default)
        {
            GetActiveCallCount++;
            if (GetActiveFailure is not null) throw GetActiveFailure;
            return Task.FromResult(ActiveEvidence);
        }

        public Task<IReadOnlyList<Evidence>> GetGroupAsync(Guid ownerUserId, Guid evidenceGroupId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Evidence>>(GroupEvidence
                .Where(evidence => evidence.OwnerUserId == ownerUserId && evidence.EvidenceGroupId == evidenceGroupId)
                .ToArray());

        public Task<Evidence?> GetByIdAsync(Guid ownerUserId, Guid evidenceId, CancellationToken cancellationToken = default)
        {
            GetEvidenceByIdCallCount++;
            return Task.FromResult(
                _evidence.GetValueOrDefault(evidenceId) is { } evidence
                    && evidence.OwnerUserId == ownerUserId
                    ? evidence
                    : null);
        }

        public Task<EvidenceCreateOutcome> TryAddEvidenceAsync(Evidence evidence, CancellationToken cancellationToken = default)
        {
            TryAddEvidenceCallCount++;
            if (ConcurrentExisting is not null)
                return Task.FromResult(new EvidenceCreateOutcome(ConcurrentExisting, null));
            if (CreateRetryAfterSeconds is { } retryAfterSeconds)
                return Task.FromResult(new EvidenceCreateOutcome(null, retryAfterSeconds));
            AddEvidenceCallCount++;
            _evidence[evidence.EvidenceId] = evidence;
            return Task.FromResult(new EvidenceCreateOutcome(null, null));
        }

        public Task<Evidence> CreateVersionAsync(Guid ownerUserId, Guid evidenceGroupId, Evidence newVersion, CancellationToken cancellationToken = default)
        {
            CreateVersionCallCount++;
            return Task.FromResult(newVersion);
        }

        public Task<bool> SoftDeleteGroupAsync(Guid ownerUserId, Guid evidenceGroupId, DateTime deletedAt, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task PurgeExpiredAsync(DateTime cutoff, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class EvidenceFileStorageStub : IEvidenceFileStorage
    {
        public Task<EvidenceStoredFile> UploadAsync(Guid userId, Stream content, string fileName, string? contentType, long fileSizeBytes, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EvidenceFileContent?> DownloadAsync(Guid userId, string fileName, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task DeleteAsync(Guid userId, string fileName, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}

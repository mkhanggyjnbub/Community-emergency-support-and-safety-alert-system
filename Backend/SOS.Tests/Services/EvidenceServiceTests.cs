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
    public async Task SetPinAsync_RejectsPinThatIsNotExactlySixDigits()
    {
        var service = new EvidenceService(
            new EvidenceRepositoryStub(),
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        var request = new SetEvidencePinRequest(Guid.NewGuid(), "12345", "12345");

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.SetPinAsync(request));

        StringAssert.Contains(exception.Message, "six digits");
    }

    [TestMethod]
    public async Task SetPinAsync_StoresBcryptHashInsteadOfPlainPin()
    {
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(
            repository,
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        var request = new SetEvidencePinRequest(Guid.NewGuid(), "123456", "123456");

        var response = await service.SetPinAsync(request);

        Assert.IsTrue(response.IsEnabled);
        Assert.IsTrue(response.HasPin);
        Assert.IsNotNull(repository.Password);
        Assert.AreNotEqual(request.Pin, repository.Password.PasswordHash);
        Assert.IsTrue(BCrypt.Net.BCrypt.Verify(request.Pin, repository.Password.PasswordHash));
        Assert.AreEqual(1, repository.SaveChangesCallCount);
    }

    [TestMethod]
    public async Task ChangePinAsync_WithValidCurrentPin_ReplacesTheHash()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(
            repository,
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        await service.SetPinAsync(
            new SetEvidencePinRequest(userId, "123456", "123456"));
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
    public async Task ChangePinAsync_WithInvalidCurrentPin_DoesNotReplaceTheHash()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(
            repository,
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        await service.SetPinAsync(
            new SetEvidencePinRequest(userId, "123456", "123456"));
        var previousHash = repository.Password!.PasswordHash;

        var response = await service.ChangePinAsync(
            new ChangeEvidencePinRequest(userId, "000000", "654321", "654321"));

        Assert.IsFalse(response.IsValid);
        Assert.AreEqual(previousHash, repository.Password.PasswordHash);
        Assert.AreEqual(1, repository.Password.FailedAttemptCount);
    }

    [TestMethod]
    public async Task ChangePinAsync_RejectsMismatchedNewPinConfirmation()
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
    public async Task ChangePinAsync_RejectsNewPinThatMatchesCurrentPin()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(
            repository,
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        await service.SetPinAsync(
            new SetEvidencePinRequest(userId, "123456", "123456"));
        var previousHash = repository.Password!.PasswordHash;

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.ChangePinAsync(
                new ChangeEvidencePinRequest(userId, "123456", "123456", "123456")));

        StringAssert.Contains(exception.Message, "different");
        Assert.AreEqual(previousHash, repository.Password.PasswordHash);
    }

    [TestMethod]
    public async Task CreateAsync_ReturnsExistingEvidenceForRepeatedClientRequestId()
    {
        var userId = Guid.NewGuid();
        var clientRequestId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true };
        var service = new EvidenceService(
            repository,
            new EvidenceFileStorageStub(),
            new BcryptPasswordHasher());
        await service.SetPinAsync(
            new SetEvidencePinRequest(userId, "123456", "123456"));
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
    public async Task CreateAsync_WhenQuotaExceeded_ReturnsRetryDelayWithoutSaving()
    {
        var userId = Guid.NewGuid();
        var repository = new EvidenceRepositoryStub { UserExists = true, CreateRetryAfterSeconds = 120 };
        var service = new EvidenceService(repository, new EvidenceFileStorageStub(), new BcryptPasswordHasher());
        await service.SetPinAsync(new SetEvidencePinRequest(userId, "123456", "123456"));
        var request = new CreateEvidenceRequest(Guid.NewGuid(), userId, "123456", null,
            "New evidence", null,
            [new EvidenceAttachmentRequest("image", "https://example.test/evidence.jpg", 42, null, 1)]);

        var error = await Assert.ThrowsExactlyAsync<EvidenceRateLimitException>(
            () => service.CreateAsync(request));

        Assert.AreEqual(120, error.RetryAfterSeconds);
        Assert.AreEqual(0, repository.AddEvidenceCallCount);
    }

    [TestMethod]
    public async Task GetAllAsync_ReturnsMetadataWithoutProtectedFileUrls()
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

    private sealed class EvidenceRepositoryStub : IEvidenceRepository
    {
        public bool UserExists { get; init; }
        public EvidencePassword? Password { get; private set; }
        public int SaveChangesCallCount { get; private set; }
        public int AddEvidenceCallCount { get; private set; }
        public int? CreateRetryAfterSeconds { get; init; }
        public IReadOnlyList<Evidence> ActiveEvidence { get; init; } = [];
        private readonly Dictionary<Guid, Evidence> _evidence = [];

        public Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(UserExists);

        public Task<bool> SosRequestOwnedByUserAsync(Guid sosRequestId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> EvidenceFileReferencedAsync(Guid ownerUserId, string fileName, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<EvidencePassword?> GetPasswordAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Password);

        public Task AddPasswordAsync(EvidencePassword password, CancellationToken cancellationToken = default)
        {
            Password = password;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Evidence>> GetActiveAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(ActiveEvidence);

        public Task<IReadOnlyList<Evidence>> GetGroupAsync(Guid ownerUserId, Guid evidenceGroupId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Evidence>>([]);

        public Task<Evidence?> GetByIdAsync(Guid ownerUserId, Guid evidenceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(
                _evidence.GetValueOrDefault(evidenceId) is { } evidence
                    && evidence.OwnerUserId == ownerUserId
                    ? evidence
                    : null);

        public Task<EvidenceCreateOutcome> TryAddEvidenceAsync(Evidence evidence, CancellationToken cancellationToken = default)
        {
            if (CreateRetryAfterSeconds is { } retryAfterSeconds)
                return Task.FromResult(new EvidenceCreateOutcome(null, retryAfterSeconds));
            AddEvidenceCallCount++;
            _evidence[evidence.EvidenceId] = evidence;
            return Task.FromResult(new EvidenceCreateOutcome(null, null));
        }

        public Task<Evidence> CreateVersionAsync(Guid ownerUserId, Guid evidenceGroupId, Evidence newVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(newVersion);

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

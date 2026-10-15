using System.Linq.Expressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.DTOs.Map;

namespace SOS.Tests.Services;

[TestClass]
public sealed class CheckpointServiceTests
{
    private static readonly Guid UserId = Guid.Parse("0199a001-0000-7000-8000-000000000001");
    private static readonly Guid ModeratorId = Guid.Parse("0199a002-0000-7000-8000-000000000001");

    [TestMethod]
    public async Task CreateCheckpointAsync_ValidNearbySubmission_CreatesPendingCheckpoint()
    {
        var repository = new CheckpointRepositoryStub();
        var storage = new FileStorageStub();
        var service = CreateService(repository, storage);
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
    }

    [TestMethod]
    public async Task CreateCheckpointAsync_RepeatedClientRequest_ReturnsExistingWithoutUploadingAgain()
    {
        var requestId = Guid.NewGuid();
        var existing = CreateEntity(status: "pending", clientRequestId: requestId);
        existing.CreatedByAppUserId = UserId;
        var repository = new CheckpointRepositoryStub(existing);
        var storage = new FileStorageStub();
        var service = CreateService(repository, storage);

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
        Assert.HasCount(1, repository.Items);
    }

    [TestMethod]
    public async Task GetCheckpointsAsync_PublicView_ReturnsOnlyApprovedCheckpoints()
    {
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
    public async Task GetCheckpointAsync_UnapprovedCheckpoint_IsHiddenFromPublicView()
    {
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
    public async Task CreateManagedCheckpointAsync_ValidRequest_CreatesApprovedCheckpoint()
    {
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
    public async Task UpdateCheckpointAsync_ValidRequest_UpdatesAllManagedFields()
    {
        var checkpoint = CreateEntity(status: "pending");
        checkpoint.ImageOwnerId = UserId;
        checkpoint.ImageFileName = "old-image.jpg";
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
        Assert.AreEqual(ModeratorId, checkpoint.ReviewedByStaffId);
        Assert.AreEqual(ModeratorId, checkpoint.ImageOwnerId);
        Assert.AreEqual("stored-image.jpg", checkpoint.ImageFileName);
        Assert.AreEqual(1, storage.UploadCount);
        Assert.AreEqual(1, storage.DeleteCount);
        Assert.AreEqual("old-image.jpg", storage.LastDeletedFileName);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    public async Task UpdateCheckpointAsync_MissingCheckpoint_ThrowsKeyNotFoundException()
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
    public async Task UpdateCheckpointAsync_WithoutNewImage_KeepsExistingImage()
    {
        var checkpoint = CreateEntity(status: "approved");
        checkpoint.ImageOwnerId = UserId;
        checkpoint.ImageFileName = "existing-image.jpg";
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

        Assert.AreEqual(UserId, checkpoint.ImageOwnerId);
        Assert.AreEqual("existing-image.jpg", checkpoint.ImageFileName);
        Assert.AreEqual(0, storage.UploadCount);
        Assert.AreEqual(0, storage.DeleteCount);
    }

    [TestMethod]
    public async Task DeleteCheckpointAsync_ExistingCheckpoint_DeletesRecordAndImage()
    {
        var checkpoint = CreateEntity(status: "approved");
        checkpoint.ImageOwnerId = UserId;
        checkpoint.ImageFileName = "stored-image.jpg";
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
    public async Task DeleteCheckpointAsync_MissingCheckpoint_ReturnsFalse()
    {
        var repository = new CheckpointRepositoryStub();
        var storage = new FileStorageStub();
        var service = CreateService(repository, storage);

        var deleted = await service.DeleteCheckpointAsync(Guid.NewGuid());

        Assert.IsFalse(deleted);
        Assert.AreEqual(0, repository.SaveCount);
        Assert.AreEqual(0, storage.DeleteCount);
    }

    private static MapService CreateService(
        ICheckpointRepository repository,
        IEvidenceFileStorage storage) =>
        new(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            repository,
            storage);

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

    private static Checkpoint CreateEntity(
        string status,
        Guid? clientRequestId = null) =>
        new()
        {
            CheckpointId = Guid.NewGuid(),
            ClientRequestId = clientRequestId,
            CheckpointName = "Existing checkpoint",
            Description = "Existing description",
            Location = new NetTopologySuite.Geometries.Point(106.7015, 10.7772)
            {
                SRID = 4326
            },
            RiskLevel = "low",
            Status = status,
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            UpdatedAt = DateTime.UtcNow.AddDays(-1)
        };

    private sealed class CheckpointRepositoryStub(params Checkpoint[] checkpoints)
        : ICheckpointRepository
    {
        public Task<(IReadOnlyList<Checkpoint> Items, int TotalCount)> GetPageAsync(
            Expression<Func<Checkpoint, bool>> predicate, Expression<Func<Checkpoint, object>> orderBy,
            int page, int pageSize, CancellationToken cancellationToken = default,
            params Expression<Func<Checkpoint, object>>[] includes) => throw new NotSupportedException();

        public List<Checkpoint> Items { get; } = [.. checkpoints];
        public int SaveCount { get; private set; }

        public Task<IReadOnlyList<Checkpoint>> GetVisibleAsync(
            bool includeUnapproved,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Checkpoint>>(
                Items
                    .Where(item => includeUnapproved || item.Status == "approved")
                    .OrderByDescending(item => item.CreatedAt)
                    .ToArray());

        public Task<Checkpoint?> GetDetailAsync(
            Guid checkpointId,
            bool includeUnapproved,
            bool trackChanges,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item =>
                item.CheckpointId == checkpointId
                && (includeUnapproved || item.Status == "approved")));

        public Task<Checkpoint?> GetByIdAsync(
            object[] keyValues,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item =>
                keyValues.Length > 0 && item.CheckpointId.Equals(keyValues[0])));

        public Task<IReadOnlyList<Checkpoint>> GetAllAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Checkpoint>>(Items.ToArray());

        public Task<Checkpoint?> FirstOrDefaultAsync(
            Expression<Func<Checkpoint, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.AsQueryable().FirstOrDefault(predicate));

        public Task<bool> ExistsAsync(
            Expression<Func<Checkpoint, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.AsQueryable().Any(predicate));

        public Task<int> CountAsync(
            Expression<Func<Checkpoint, bool>>? predicate = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(predicate is null
                ? Items.Count
                : Items.AsQueryable().Count(predicate));

        public Task AddAsync(
            Checkpoint entity,
            CancellationToken cancellationToken = default)
        {
            Items.Add(entity);
            return Task.CompletedTask;
        }

        public Task AddRangeAsync(
            IEnumerable<Checkpoint> entities,
            CancellationToken cancellationToken = default)
        {
            Items.AddRange(entities);
            return Task.CompletedTask;
        }

        public void Update(Checkpoint entity)
        {
        }

        public void Delete(Checkpoint entity) => Items.Remove(entity);

        public void DeleteRange(IEnumerable<Checkpoint> entities)
        {
            foreach (var entity in entities.ToArray()) Items.Remove(entity);
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }

    private sealed class FileStorageStub : IEvidenceFileStorage
    {
        public int UploadCount { get; private set; }
        public int DeleteCount { get; private set; }
        public string? LastDeletedFileName { get; private set; }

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
                "image"));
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
    }
}

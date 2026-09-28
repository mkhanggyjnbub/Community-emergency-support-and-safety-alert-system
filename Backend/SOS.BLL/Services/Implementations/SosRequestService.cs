using NetTopologySuite.Geometries;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Contracts.SosRequests;

namespace SOS.BLL.Services.Implementations;

public sealed class SosRequestService : ISosRequestService
{
    private readonly ISosRequestRepository _sosRequestRepository;
    private readonly IUserRepository _userRepository;

    public SosRequestService(
        ISosRequestRepository sosRequestRepository,
        IUserRepository userRepository)
    {
        _sosRequestRepository = sosRequestRepository;
        _userRepository = userRepository;
    }

    public async Task<CreateSosResponse> CreateAsync(
        Guid requesterUserId,
        CreateSosRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Validate(requesterUserId, request);

        var requester = await _userRepository.GetByIdAsync(
            [requesterUserId],
            cancellationToken);
        if (requester is null)
        {
            throw new KeyNotFoundException();
        }

        return await CreateOrGetAsync(
            requesterUserId,
            request,
            cancellationToken);
    }

    public async Task<CloseSosResponse> CloseAsync(
        Guid requesterUserId,
        Guid sosRequestId,
        CloseSosRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (requesterUserId == Guid.Empty || sosRequestId == Guid.Empty)
        {
            throw new ArgumentException("A requester and SOS request are required.");
        }

        var entity = await _sosRequestRepository.GetForUpdateAsync(
            sosRequestId,
            cancellationToken) ?? throw new KeyNotFoundException();
        EnsureSameRequester(entity, requesterUserId);

        if (!string.Equals(entity.Status, "resolved", StringComparison.OrdinalIgnoreCase))
        {
            entity.Status = "resolved";
            entity.ClosedAt = (request.ClosedAt ?? DateTimeOffset.UtcNow).UtcDateTime;
            await _sosRequestRepository.SaveChangesAsync(cancellationToken);
        }

        return new CloseSosResponse
        {
            SosRequestId = entity.SosRequestId,
            Status = entity.Status,
            ClosedAt = new DateTimeOffset(entity.ClosedAt ?? DateTime.UtcNow)
        };
    }

    private static void Validate(
        Guid requesterUserId,
        CreateSosRequest request)
    {
        if (requesterUserId == Guid.Empty)
        {
            throw new ArgumentException(null, nameof(requesterUserId));
        }

        if (request.ClientRequestId == Guid.Empty)
        {
            throw new ArgumentException(null, nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.MessageSnapshot))
        {
            throw new ArgumentException(null, nameof(request));
        }
    }

    private async Task<CreateSosResponse> CreateOrGetAsync(
        Guid requesterUserId,
        CreateSosRequest request,
        CancellationToken cancellationToken)
    {
        var existing = await _sosRequestRepository.GetByRequestIdAsync(
            request.ClientRequestId,
            cancellationToken);
        if (existing is not null)
        {
            EnsureSameRequester(existing, requesterUserId);
            return ToResponse(existing, created: false);
        }

        return await CreateNewAsync(
            requesterUserId,
            request,
            cancellationToken);
    }

    private async Task<CreateSosResponse> CreateNewAsync(
        Guid requesterUserId,
        CreateSosRequest request,
        CancellationToken cancellationToken)
    {
        var triggeredAt = request.TriggeredAt?.UtcDateTime ?? DateTime.UtcNow;
        var locationCapturedAt =
            request.LocationCapturedAt?.UtcDateTime ?? triggeredAt;
        var settingsSnapshot = request.SettingsSnapshot is
        {
            ValueKind: System.Text.Json.JsonValueKind.Object
        }
            ? request.SettingsSnapshot.Value.GetRawText()
            : "{}";

        var entity = new SosRequest
        {
            SosRequestId = request.ClientRequestId,
            RequesterUserId = requesterUserId,
            MessageSnapshot = request.MessageSnapshot.Trim(),
            SettingsSnapshot = settingsSnapshot,
            Location = new Point(request.Longitude, request.Latitude)
            {
                SRID = 4326
            },
            LocationCapturedAt = locationCapturedAt,
            LocationAccuracyM = request.LocationAccuracyM,
            DangerLevel = request.DangerLevel.ToLowerInvariant(),
            Status = "pending",
            TriggeredAt = triggeredAt
        };

        var result = await _sosRequestRepository.AddIdempotentAsync(
            entity,
            cancellationToken);
        EnsureSameRequester(result.Entity, requesterUserId);
        return ToResponse(result.Entity, result.Created);
    }

    private static void EnsureSameRequester(
        SosRequest entity,
        Guid requesterUserId)
    {
        if (entity.RequesterUserId != requesterUserId)
        {
            throw new InvalidOperationException(
                "The SOS request ID is already owned by another user.");
        }
    }

    private static CreateSosResponse ToResponse(
        SosRequest entity,
        bool created)
    {
        return new CreateSosResponse
        {
            SosRequestId = entity.SosRequestId,
            ClientRequestId = entity.SosRequestId,
            Status = entity.Status,
            TriggeredAt = new DateTimeOffset(entity.TriggeredAt),
            Created = created
        };
    }
}

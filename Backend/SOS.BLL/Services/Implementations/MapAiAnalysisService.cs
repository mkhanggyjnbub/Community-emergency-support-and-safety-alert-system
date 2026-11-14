using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Map;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.BLL.Services.Implementations;

public sealed class MapAiAnalysisService : IMapAiAnalysisService
{
    private const string PromptVersion = "prompt-en-v1";
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> TargetLocks = new();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IMapHazardAiClient _aiClient;
    private readonly IMapAiAnalysisRepository _analysisRepository;
    private readonly ICheckpointRepository _checkpointRepository;
    private readonly IDangerousRouteRepository _routeRepository;
    private readonly IEvidenceFileStorage _fileStorage;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<MapAiAnalysisService> _logger;

    public MapAiAnalysisService(
        IMapHazardAiClient aiClient,
        IMapAiAnalysisRepository analysisRepository,
        ICheckpointRepository checkpointRepository,
        IDangerousRouteRepository routeRepository,
        IEvidenceFileStorage fileStorage,
        TimeProvider timeProvider,
        ILogger<MapAiAnalysisService> logger)
    {
        _aiClient = aiClient;
        _analysisRepository = analysisRepository;
        _checkpointRepository = checkpointRepository;
        _routeRepository = routeRepository;
        _fileStorage = fileStorage;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<MapAiAnalysisResponse> GetOrAnalyzeAsync(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken = default)
    {
        var normalizedType = NormalizeTargetType(targetType);
        if (targetId == Guid.Empty)
            throw new ArgumentException("An AI analysis target id is required.", nameof(targetId));

        var target = await BuildTargetAsync(normalizedType, targetId, cancellationToken);
        if (!target.IsCommunitySubmission)
            return Unavailable("AI analysis only applies to reports submitted by community users.", "not_applicable");

        var cached = await _analysisRepository.GetLatestAsync(
            normalizedType,
            targetId,
            cancellationToken);
        if (cached is not null && IsCurrentAnalysis(cached) && TryToResponse(cached, out var cachedResponse))
            return cachedResponse;
        if (!target.IsPending)
            return Unavailable("This community report is no longer pending moderation.", "not_applicable");
        if (!_aiClient.IsEnabled)
            return Unavailable("AI analysis is not configured for this environment.", "disabled");

        var lockKey = $"{normalizedType}:{targetId:N}";
        var gate = TargetLocks.GetOrAdd(lockKey, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            cached = await _analysisRepository.GetLatestAsync(
                normalizedType,
                targetId,
                cancellationToken);
            if (cached is not null && IsCurrentAnalysis(cached) && TryToResponse(cached, out cachedResponse))
                return cachedResponse;

            try
            {
                var input = await AttachEvidenceImageAsync(target, cancellationToken);
                if (input is null)
                    return Unavailable("The submitted image is unavailable or unsupported. Review this item manually.");
                var result = await _aiClient.AnalyzeAsync(input, cancellationToken);
                var stored = await _analysisRepository.CreateAsync(
                    normalizedType,
                    targetId,
                    JsonSerializer.Serialize(result, JsonOptions),
                    result.Confidence,
                    CurrentAnalysisVersion,
                    _timeProvider.GetUtcNow().UtcDateTime,
                    cancellationToken);
                if (!TryToResponse(stored, out var storedResponse))
                    throw new JsonException("The stored AI analysis is invalid.");
                return storedResponse;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (HttpRequestException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Gemini request failed for {TargetType} {TargetId} with status {StatusCode}.",
                    normalizedType,
                    targetId,
                    exception.StatusCode);
                return Unavailable(ProviderFailureSummary(exception.StatusCode));
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "AI analysis failed for {TargetType} {TargetId}.",
                    normalizedType,
                    targetId);
                return Unavailable("AI analysis is temporarily unavailable. Review this item manually.");
            }
        }
        finally
        {
            gate.Release();
            TargetLocks.TryRemove(lockKey, out _);
        }
    }

    private async Task<AnalysisTarget> BuildTargetAsync(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken)
    {
        switch (targetType)
        {
            case "checkpoint":
            {
                var item = await _checkpointRepository.GetDetailAsync(targetId, true, cancellationToken)
                    ?? throw new KeyNotFoundException("Checkpoint not found.");
                return new(
                    new MapHazardAiRequest(
                        targetType, targetId, item.CheckpointName, item.Description, item.RiskLevel,
                        [new(item.Latitude, item.Longitude)], item.CreatedAt, item.ExpiresAt),
                    item.CreatedByAppUserId.HasValue,
                    string.Equals(item.Status, "pending", StringComparison.OrdinalIgnoreCase),
                    item.ImageOwnerId,
                    item.ImageFileName);
            }
            case "dangerous_route":
            {
                var item = await _routeRepository.GetDetailAsync(targetId, true, cancellationToken)
                    ?? throw new KeyNotFoundException("Dangerous route not found.");
                var geometry = item.PathCoordinates.Count > 0
                    ? item.PathCoordinates.Select(point => new MapHazardPoint(point.Latitude, point.Longitude)).ToArray()
                    : [new(item.StartLatitude, item.StartLongitude), new(item.EndLatitude, item.EndLongitude)];
                return new(
                    new MapHazardAiRequest(
                        targetType, targetId, item.RouteName, item.Description, item.RiskLevel,
                        geometry, item.CreatedAt, item.ExpiresAt),
                    item.CreatedByAppUserId.HasValue,
                    string.Equals(item.Status, "pending", StringComparison.OrdinalIgnoreCase),
                    item.ImageOwnerId,
                    item.ImageFileName);
            }
            default:
                throw new ArgumentException("AI analysis target type is invalid.", nameof(targetType));
        }
    }

    private async Task<MapHazardAiRequest?> AttachEvidenceImageAsync(
        AnalysisTarget target,
        CancellationToken cancellationToken)
    {
        if (target.ImageOwnerId is not { } ownerId
            || string.IsNullOrWhiteSpace(target.ImageFileName))
            return null;
        var content = await _fileStorage.DownloadAsync(
            ownerId,
            target.ImageFileName,
            cancellationToken);
        if (content is null || content.Bytes.Length is 0 or > 10 * 1024 * 1024)
            return null;
        var contentType = content.ContentType.Split(';', 2)[0].Trim().ToLowerInvariant();
        if (contentType is not ("image/jpeg" or "image/jpg" or "image/png" or "image/webp"
            or "image/gif" or "image/heic" or "image/heif" or "image/avif"))
            return null;
        return target.Request with
        {
            EvidenceImage = new MapHazardEvidenceImage(content.Bytes, contentType)
        };
    }

    private static bool TryToResponse(
        MapAiAnalysisData data,
        out MapAiAnalysisResponse response)
    {
        try
        {
            var result = JsonSerializer.Deserialize<MapHazardAiResult>(data.ResultPayload, JsonOptions);
            if (result is null
                || result.Recommendation is not ("approve" or "review" or "reject")
                || result.SuggestedRiskLevel is not ("unknown" or "low" or "medium" or "high" or "critical")
                || !result.ImageMatchesDescription.HasValue
                || !result.VisibleHazard.HasValue
                || result.EvidenceQuality is not ("poor" or "medium" or "good")
                || string.IsNullOrWhiteSpace(result.Summary)
                || string.IsNullOrWhiteSpace(result.Rationale)
                || result.Flags is null
                || result.ObservedEvidence is null
                || !result.ObservedEvidence.Any(item => !string.IsNullOrWhiteSpace(item))
                || string.IsNullOrWhiteSpace(result.DescriptionMatchBasis)
                || string.IsNullOrWhiteSpace(result.RiskLevelBasis)
                || string.IsNullOrWhiteSpace(result.RecommendationBasis)
                || result.Limitations is null
                || !result.Limitations.Any(item => !string.IsNullOrWhiteSpace(item)))
            {
                response = null!;
                return false;
            }

            response = new(
                data.AnalysisId,
                "completed",
                result.Recommendation,
                result.SuggestedRiskLevel,
                data.ConfidenceScore ?? result.Confidence,
                result.NeedsHumanReview,
                result.Summary,
                result.Rationale,
                result.Flags,
                data.ModelVersion,
                data.CreatedAt,
                result.ImageMatchesDescription,
                result.VisibleHazard,
                result.EvidenceQuality,
                result.ObservedEvidence ?? [],
                result.DescriptionMatchBasis,
                result.RiskLevelBasis,
                result.RecommendationBasis,
                result.Limitations ?? []);
            return true;
        }
        catch (JsonException)
        {
            response = null!;
            return false;
        }
    }

    private string CurrentAnalysisVersion => $"{_aiClient.ModelVersion}|{PromptVersion}";

    private bool IsCurrentAnalysis(MapAiAnalysisData data) =>
        string.Equals(data.ModelVersion, CurrentAnalysisVersion, StringComparison.Ordinal);

    private static MapAiAnalysisResponse Unavailable(string summary, string status = "unavailable") =>
        new(null, status, null, null, null, true, summary, null, [], null, null);

    private static string ProviderFailureSummary(System.Net.HttpStatusCode? statusCode) => statusCode switch
    {
        System.Net.HttpStatusCode.BadRequest =>
            "Gemini rejected the analysis request. Check the configured model and structured-output schema.",
        System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden =>
            "Gemini rejected the API credentials or this key does not have access to the configured model.",
        System.Net.HttpStatusCode.NotFound =>
            "The configured Gemini model was not found or is not available to this API key.",
        System.Net.HttpStatusCode.TooManyRequests =>
            "Gemini quota or rate limit has been reached. Try again later or check the API quota.",
        >= System.Net.HttpStatusCode.InternalServerError =>
            "Gemini is temporarily unavailable. Try the analysis again later.",
        _ => "The Gemini request could not be completed. Check the backend log for the provider response."
    };

    private static string NormalizeTargetType(string value) => value?.Trim().ToLowerInvariant() switch
    {
        "checkpoint" => "checkpoint",
        "dangerous_route" => "dangerous_route",
        _ => throw new ArgumentException("AI analysis supports community checkpoints and dangerous routes.", nameof(value))
    };

    private sealed record AnalysisTarget(
        MapHazardAiRequest Request,
        bool IsCommunitySubmission,
        bool IsPending,
        Guid? ImageOwnerId,
        string? ImageFileName);
}

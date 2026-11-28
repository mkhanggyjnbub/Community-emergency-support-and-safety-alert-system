using SOS.BLL.DTOs.Map;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.BLL.Services.Implementations;

public sealed class RouteRiskAnalysisService : IRouteRiskAnalysisService
{
    internal const string ScoringVersion = "rule-v1";
    internal const double CheckpointDistanceMeters = 50;
    internal const double DangerousRouteBufferMeters = 20;

    private readonly IRouteRiskRepository _repository;
    private readonly TimeProvider _timeProvider;

    public RouteRiskAnalysisService(
        IRouteRiskRepository repository,
        TimeProvider? timeProvider = null)
    {
        _repository = repository;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<RouteRiskAssessmentResponse> AnalyzeAsync(
        MapDirectionData route,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(route);
        if (route.Coordinates.Count < 2)
            throw new ArgumentException("A route requires at least two coordinates.", nameof(route));

        var hazards = await _repository.GetHazardsAlongRouteAsync(
            route.Coordinates
                .Select(point => new RouteRiskCoordinateData(point.Latitude, point.Longitude))
                .ToArray(),
            CheckpointDistanceMeters,
            DangerousRouteBufferMeters,
            cancellationToken);

        var relevantHazards = hazards
            .Where(item => item.Type == "checkpoint" || item.OverlapMeters > 0)
            .ToArray();
        var warnings = relevantHazards
            .Select(CreateWarning)
            .OrderByDescending(warning => warning.ScoreContribution)
            .ThenBy(warning => warning.Type, StringComparer.Ordinal)
            .ToArray();
        var score = Math.Min(100, warnings.Sum(warning => warning.ScoreContribution));

        // Direct exposure to a verified severe area must not be diluted by additive scoring.
        if (relevantHazards.Any(item => item.Type == "danger_zone"
                && item.OverlapMeters > 0
                && string.Equals(item.RiskLevel, "critical", StringComparison.OrdinalIgnoreCase)))
        {
            score = Math.Max(score, 70);
        }
        else if (relevantHazards.Any(item => item.Type == "danger_zone"
                     && item.OverlapMeters > 0
                     && string.Equals(item.RiskLevel, "high", StringComparison.OrdinalIgnoreCase)))
        {
            score = Math.Max(score, 40);
        }

        score = Math.Round(score, 1, MidpointRounding.AwayFromZero);
        return new RouteRiskAssessmentResponse(
            score,
            ToRiskLevel(score),
            ScoringVersion,
            _timeProvider.GetUtcNow(),
            warnings);
    }

    private static RouteRiskWarningResponse CreateWarning(RouteRiskHazardData hazard)
    {
        var severity = NormalizeSeverity(hazard.RiskLevel);
        var contribution = hazard.Type switch
        {
            "checkpoint" => CheckpointScore(severity, hazard.DistanceMeters),
            "dangerous_route" => DangerousRouteScore(severity, hazard.OverlapMeters),
            "danger_zone" => DangerZoneScore(severity, hazard.OverlapMeters),
            _ => 0
        };

        return new RouteRiskWarningResponse(
            hazard.Type,
            hazard.TargetId,
            hazard.Name,
            severity,
            BuildMessage(hazard, severity),
            hazard.Type == "danger_zone" ? null : Math.Round(hazard.DistanceMeters, 1),
            hazard.Type == "checkpoint" ? null : Math.Round(hazard.OverlapMeters, 1),
            Math.Round(contribution, 1, MidpointRounding.AwayFromZero));
    }

    private static double CheckpointScore(string severity, double distanceMeters)
    {
        var proximity = 0.25 + 0.75 * (1 - Math.Clamp(distanceMeters / CheckpointDistanceMeters, 0, 1));
        return SeverityWeight(severity, 2, 4, 8, 16, 28) * proximity;
    }

    private static double DangerousRouteScore(string severity, double overlapMeters)
    {
        var exposure = 0.25 + 0.75 * Math.Clamp(overlapMeters / 250, 0, 1);
        return SeverityWeight(severity, 3, 6, 12, 22, 35) * exposure;
    }

    private static double DangerZoneScore(string severity, double overlapMeters)
    {
        var exposure = 0.30 + 0.70 * Math.Clamp(overlapMeters / 500, 0, 1);
        return SeverityWeight(severity, 5, 10, 20, 38, 65) * exposure;
    }

    private static double SeverityWeight(
        string severity,
        double unknown,
        double low,
        double medium,
        double high,
        double critical) => severity switch
        {
            "low" => low,
            "medium" => medium,
            "high" => high,
            "critical" => critical,
            _ => unknown
        };

    private static string NormalizeSeverity(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "low" => "low",
        "medium" => "medium",
        "high" => "high",
        "critical" => "critical",
        _ => "unknown"
    };

    private static string ToRiskLevel(double score) => score switch
    {
        >= 70 => "critical",
        >= 40 => "high",
        >= 20 => "medium",
        _ => "low"
    };

    private static string BuildMessage(RouteRiskHazardData hazard, string severity) => hazard.Type switch
    {
        "checkpoint" => $"The route passes within {Math.Round(hazard.DistanceMeters)} m of a {severity}-risk checkpoint.",
        "dangerous_route" => $"The route follows a {severity}-risk road segment for about {Math.Round(hazard.OverlapMeters)} m.",
        "danger_zone" => $"The route crosses a {severity}-risk danger zone for about {Math.Round(hazard.OverlapMeters)} m.",
        _ => "The route is exposed to a reported hazard."
    };
}

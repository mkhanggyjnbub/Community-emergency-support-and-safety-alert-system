using SOS.BLL.DTOs.Map;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Models;

namespace SOS.BLL.Services.Implementations;

public sealed class SafeRouteRecommendationService : ISafeRouteRecommendationService
{
    internal const double MaximumDetourRatio = 0.30;
    internal const double MinimumDetourAllowanceSeconds = 300;
    internal const double MeaningfulRiskReduction = 5;

    private readonly IRouteRiskAnalysisService _riskAnalysisService;

    public SafeRouteRecommendationService(IRouteRiskAnalysisService riskAnalysisService)
    {
        _riskAnalysisService = riskAnalysisService;
    }

    public async Task<SafeRouteRecommendation> RecommendAsync(
        IReadOnlyList<MapDirectionData> routes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(routes);
        if (routes.Count == 0)
            throw new ArgumentException("At least one route is required.", nameof(routes));

        var analyzed = new List<(string Id, MapDirectionData Route, RouteRiskAssessmentResponse Risk)>();
        for (var index = 0; index < routes.Count; index++)
        {
            var route = routes[index];
            var risk = await _riskAnalysisService.AnalyzeAsync(route, cancellationToken);
            analyzed.Add(($"route-{index + 1}", route, risk));
        }

        var shortest = analyzed
            .OrderBy(item => item.Route.DistanceMeters)
            .ThenBy(item => item.Route.DurationSeconds)
            .First();
        var detourAllowance = Math.Max(
            MinimumDetourAllowanceSeconds,
            shortest.Route.DurationSeconds * MaximumDetourRatio);
        var bestEligibleRisk = analyzed
            .Where(item => item.Route.DurationSeconds <= shortest.Route.DurationSeconds + detourAllowance)
            .OrderBy(item => item.Risk.RiskScore)
            .ThenBy(item => item.Route.DistanceMeters)
            .First();
        var shortestHasHazards = shortest.Risk.Warnings.Count > 0;
        var recommended = shortestHasHazards
            && (bestEligibleRisk.Risk.Warnings.Count == 0
                || shortest.Risk.RiskScore - bestEligibleRisk.Risk.RiskScore
                    >= MeaningfulRiskReduction)
                ? bestEligibleRisk
                : shortest;

        var candidates = analyzed
            .Where(item => item.Id == shortest.Id
                || (shortestHasHazards
                    && item.Route.DurationSeconds <= shortest.Route.DurationSeconds + detourAllowance
                    && (item.Risk.Warnings.Count == 0
                        || shortest.Risk.RiskScore - item.Risk.RiskScore >= MeaningfulRiskReduction)))
            .OrderBy(item => item.Id == shortest.Id ? 0 : 1)
            .ThenBy(item => item.Risk.RiskScore)
            .ThenBy(item => item.Route.DistanceMeters)
            .Select(item => new SafeRouteCandidate(
                item.Id,
                item.Route,
                item.Risk,
                item.Id == recommended.Id,
                Math.Max(0, item.Route.DurationSeconds - shortest.Route.DurationSeconds),
                Math.Max(0, item.Route.DistanceMeters - shortest.Route.DistanceMeters)))
            .ToArray();

        return new SafeRouteRecommendation(
            recommended.Id,
            BuildReason(analyzed.Count, candidates.Length, shortest, recommended),
            candidates);
    }

    private static string BuildReason(
        int routeCount,
        int visibleRouteCount,
        (string Id, MapDirectionData Route, RouteRiskAssessmentResponse Risk) shortest,
        (string Id, MapDirectionData Route, RouteRiskAssessmentResponse Risk) recommended)
    {
        if (routeCount == 1)
            return "Mapbox returned one available route. Its risks are shown below.";

        if (shortest.Risk.Warnings.Count == 0)
            return "No active public hazards were detected on the shortest route, so only that route is shown.";

        if (visibleRouteCount == 1)
            return "The shortest route has active risk warnings, but no reasonable alternative reduces the estimated risk enough.";

        if (recommended.Id == shortest.Id)
        {
            return "The shortest route remains recommended because no reasonable alternative reduces the estimated risk by at least 5 points.";
        }

        var reduction = Math.Round(
            shortest.Risk.RiskScore - recommended.Risk.RiskScore,
            1,
            MidpointRounding.AwayFromZero);
        var additionalSeconds = recommended.Route.DurationSeconds - shortest.Route.DurationSeconds;
        if (additionalSeconds <= 0)
            return $"This route lowers the estimated risk score by {reduction} points without adding estimated travel time.";

        var additionalMinutes = Math.Max(1, (int)Math.Ceiling(additionalSeconds / 60));
        return $"This route lowers the estimated risk score by {reduction} points and adds about {additionalMinutes} minute{(additionalMinutes == 1 ? string.Empty : "s")}.";
    }
}

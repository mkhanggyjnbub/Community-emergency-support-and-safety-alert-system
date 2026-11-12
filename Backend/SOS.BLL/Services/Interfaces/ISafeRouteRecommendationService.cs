using SOS.BLL.DTOs.Map;
using SOS.DAL.ExternalServices.Models;

namespace SOS.BLL.Services.Interfaces;

public sealed record SafeRouteCandidate(
    string RouteId,
    MapDirectionData Route,
    RouteRiskAssessmentResponse RiskAssessment,
    bool IsRecommended,
    double AdditionalDurationSeconds,
    double AdditionalDistanceMeters);

public sealed record SafeRouteRecommendation(
    string RecommendedRouteId,
    string Reason,
    IReadOnlyList<SafeRouteCandidate> Routes);

public interface ISafeRouteRecommendationService
{
    Task<SafeRouteRecommendation> RecommendAsync(
        IReadOnlyList<MapDirectionData> routes,
        CancellationToken cancellationToken = default);
}

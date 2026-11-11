using SOS.BLL.DTOs.Map;
using SOS.DAL.ExternalServices.Models;

namespace SOS.BLL.Services.Interfaces;

public interface IRouteRiskAnalysisService
{
    Task<RouteRiskAssessmentResponse> AnalyzeAsync(
        MapDirectionData route,
        CancellationToken cancellationToken = default);
}

using SOS.BLL.DTOs.Supporters;
namespace SOS.BLL.Services.Interfaces;
public interface ISupporterCoordinationService
{
    Task<SupporterList> ListAsync(string? search, string? status, bool? available, int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyList<CoordinationSos>> ActiveSosAsync(CancellationToken ct);
    Task<IReadOnlyList<NearbySupporter>> NearbyAsync(double latitude, double longitude, double radiusKm, Guid? sosRequestId, CancellationToken ct);
    Task<IReadOnlyList<SupportAssignment>> AssignmentsAsync(Guid? sos, Guid? owner, CancellationToken ct);
    Task<SupportAssignment> AssignAsync(Guid dispatcher, AssignSupporterRequest request, CancellationToken ct);
    Task<SupportAssignment> RespondAsync(Guid owner, Guid assignment, bool accept, CancellationToken ct);
}

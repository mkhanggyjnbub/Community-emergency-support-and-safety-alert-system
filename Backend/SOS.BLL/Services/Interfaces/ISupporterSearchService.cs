using SOS.BLL.DTOs.Supporters;
namespace SOS.BLL.Services.Interfaces;
public interface ISupporterSearchService
{
    Task<IReadOnlyList<NearbySupporter>> FindAsync(double latitude, double longitude, double radiusKm, Guid? excludeUserId, CancellationToken ct);
}

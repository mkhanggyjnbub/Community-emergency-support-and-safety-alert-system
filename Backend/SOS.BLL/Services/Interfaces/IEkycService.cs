using SOS.BLL.DTOs.Ekyc;
using SOS.DAL.ExternalServices.Ekyc;
namespace SOS.BLL.Services.Interfaces;
public interface IEkycService
{
    Task<EkycConfiguration> ConfigurationAsync(CancellationToken ct);
    Task<EkycSessionResponse?> GetAsync(Guid userId, Guid? id, CancellationToken ct);
    Task<EkycSessionResponse> CreateAsync(Guid userId, CreateEkycSession request, CancellationToken ct);
    Task<bool> SubmitAsync(Guid userId, Guid id, EkycImages images, CancellationToken ct);
    Task ProcessAsync(Guid userId, Guid id, EkycImages images, CancellationToken ct);
}

using SOS.BLL.DTOs.SupporterRegistration;
namespace SOS.BLL.Services.Interfaces;
public interface ISupporterRegistrationService
{
    Task<SupporterRegistrationList> ListAsync(string? status, string? search, int page, int size, CancellationToken ct);
    Task<SupporterRegistrationDetail> DetailAsync(Guid id, Guid? owner, CancellationToken ct);
    Task<SupporterRegistrationResponse> ReviewAsync(Guid id, Guid admin, bool approve, string? reason, CancellationToken ct);
    Task<SupporterRegistrationState> GetStateAsync(Guid userId, CancellationToken ct);
    Task<SupporterRegistrationResponse> CreateAsync(Guid userId, CreateSupporterRegistrationRequest request, CancellationToken ct);
}

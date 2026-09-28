using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class SystemHealthService : ISystemHealthService
{
    private readonly IDatabaseHealthRepository _repository;

    public SystemHealthService(IDatabaseHealthRepository repository) =>
        _repository = repository;

    public Task<bool> CanConnectToDatabaseAsync(CancellationToken cancellationToken = default) =>
        _repository.CanConnectAsync(cancellationToken);
}

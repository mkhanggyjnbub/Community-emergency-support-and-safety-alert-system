namespace SOS.BLL.Services.Interfaces;

public interface ISystemHealthService
{
    Task<bool> CanConnectToDatabaseAsync(CancellationToken cancellationToken = default);
}

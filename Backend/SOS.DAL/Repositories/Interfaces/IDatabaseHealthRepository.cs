namespace SOS.DAL.Repositories.Interfaces;

public interface IDatabaseHealthRepository
{
    Task<bool> CanConnectAsync(CancellationToken cancellationToken = default);
}

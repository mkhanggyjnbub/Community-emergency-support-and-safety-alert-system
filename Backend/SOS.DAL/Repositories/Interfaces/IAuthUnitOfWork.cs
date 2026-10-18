namespace SOS.DAL.Repositories.Interfaces;

public interface IAuthUnitOfWork
{
    Task<T> ExecuteAsync<T>(string lockKey, Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken = default);
}

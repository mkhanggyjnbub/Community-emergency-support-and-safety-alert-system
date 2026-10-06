namespace SOS.DAL.ExternalServices.Interfaces;

public interface IPlaceSearchCache
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        where T : class;

    Task SetAsync<T>(
        string key,
        T value,
        TimeSpan lifetime,
        CancellationToken cancellationToken = default)
        where T : class;
}

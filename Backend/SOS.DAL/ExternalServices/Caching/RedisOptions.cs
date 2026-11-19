namespace SOS.DAL.ExternalServices.Caching;

public sealed class RedisOptions
{
    public const string SectionName = "Redis";

    public string InstanceName { get; init; } = "sos";

    public int ConnectTimeoutMilliseconds { get; init; } = 5000;

    public int OperationTimeoutMilliseconds { get; init; } = 2500;

    public int TransientRetryCount { get; init; } = 1;

    public int TransientRetryDelayMilliseconds { get; init; } = 150;

    public int CompletionRetryWindowSeconds { get; init; } = 60;
}

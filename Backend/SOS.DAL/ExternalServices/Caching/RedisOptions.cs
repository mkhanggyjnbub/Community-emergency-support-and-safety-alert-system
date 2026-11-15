namespace SOS.DAL.ExternalServices.Caching;

public sealed class RedisOptions
{
    public const string SectionName = "Redis";

    public string InstanceName { get; init; } = "sos:comments:";

    public int ConnectTimeoutMilliseconds { get; init; } = 1000;

    public int OperationTimeoutMilliseconds { get; init; } = 1000;
}

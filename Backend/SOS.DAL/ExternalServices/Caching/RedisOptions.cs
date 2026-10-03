namespace SOS.DAL.ExternalServices.Caching;

public sealed class RedisOptions
{
    public const string SectionName = "Redis";

    public string InstanceName { get; init; } = "sos:viewmap:";
}

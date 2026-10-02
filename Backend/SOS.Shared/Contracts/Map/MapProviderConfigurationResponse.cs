namespace SOS.Shared.Contracts.Map;

public sealed class MapProviderConfigurationResponse
{
    public required string Provider { get; init; }

    public required string ApiKey { get; init; }

    public required string SdkVersion { get; init; }

    public required string StyleUrl { get; init; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}

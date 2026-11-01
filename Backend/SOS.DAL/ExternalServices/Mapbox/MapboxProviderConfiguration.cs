using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;

namespace SOS.DAL.ExternalServices.Mapbox;

public sealed class MapboxProviderConfiguration : IMapProviderConfiguration
{
    private readonly MapboxOptions _options;

    public MapboxProviderConfiguration(IOptions<MapboxOptions> options)
    {
        _options = options.Value;
    }

    public MapProviderConfigurationData GetConfiguration()
    {
        var token = _options.AccessToken.Trim();

        return new()
        {
            Provider = "Mapbox",
            // Never expose a secret Mapbox token to browser-side Mapbox GL JS.
            ApiKey = token.StartsWith("pk.", StringComparison.Ordinal) ? token : string.Empty,
            SdkVersion = string.IsNullOrWhiteSpace(_options.SdkVersion)
                ? "3.30.0"
                : _options.SdkVersion.Trim(),
            StyleUrl = string.IsNullOrWhiteSpace(_options.StyleUrl)
                ? "mapbox://styles/mapbox/streets-v12"
                : _options.StyleUrl.Trim()
        };
    }
}

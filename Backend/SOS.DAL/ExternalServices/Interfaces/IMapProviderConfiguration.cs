using SOS.Shared.Contracts.Map;

namespace SOS.DAL.ExternalServices.Interfaces;

public interface IMapProviderConfiguration
{
    MapProviderConfigurationResponse GetConfiguration();
}

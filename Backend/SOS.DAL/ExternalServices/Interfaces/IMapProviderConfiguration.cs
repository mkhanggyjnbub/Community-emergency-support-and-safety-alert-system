using SOS.DAL.ExternalServices.Models;

namespace SOS.DAL.ExternalServices.Interfaces;

public interface IMapProviderConfiguration
{
    MapProviderConfigurationData GetConfiguration();
}

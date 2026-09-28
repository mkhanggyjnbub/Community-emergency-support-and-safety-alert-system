using Microsoft.Extensions.Configuration;
using SOS.BLL.Extensions;

namespace SOS.API.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPresentation(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddControllers();
        services.AddSignalR();
        services.AddAuthentication();
        services.AddAuthorization();
        services.AddBusinessLogic(configuration);

        return services;
    }
}

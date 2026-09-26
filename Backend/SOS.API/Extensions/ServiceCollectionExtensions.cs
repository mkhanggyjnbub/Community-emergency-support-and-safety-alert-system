using SOS.BLL.Extensions;

namespace SOS.API.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPresentation(this IServiceCollection services)
    {
        services.AddControllers();
        services.AddSignalR();
        services.AddAuthentication();
        services.AddAuthorization();
        services.AddBusinessLogic();

        return services;
    }
}

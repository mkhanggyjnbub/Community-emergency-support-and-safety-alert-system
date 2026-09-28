using Microsoft.AspNetCore.Authentication;
using SOS.API.Authentication;
using SOS.BLL.Extensions;

namespace SOS.API.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPresentation(
        this IServiceCollection services,
        IWebHostEnvironment environment)
    {
        services.AddControllers();
        services.AddSignalR();

        var authentication = services.AddAuthentication(options =>
        {
            var scheme = environment.IsDevelopment()
                ? DevelopmentAuthHandler.SchemeName
                : UnauthenticatedHandler.SchemeName;
            options.DefaultAuthenticateScheme = scheme;
            options.DefaultChallengeScheme = scheme;
        });

        if (environment.IsDevelopment())
        {
            authentication.AddScheme<AuthenticationSchemeOptions, DevelopmentAuthHandler>(
                DevelopmentAuthHandler.SchemeName,
                _ => { });
        }
        else
        {
            authentication.AddScheme<AuthenticationSchemeOptions, UnauthenticatedHandler>(
                UnauthenticatedHandler.SchemeName,
                _ => { });
        }

        services.AddAuthorization();
        services.AddBusinessLogic();

        return services;
    }
}

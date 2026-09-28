using Microsoft.Extensions.DependencyInjection;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDataAccess(this IServiceCollection services)
    {
        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ISosRequestRepository, SosRequestRepository>();
        services.AddScoped<ISafetyCircleRepository, SafetyCircleRepository>();
        services.AddScoped<IRescueRepository, RescueRepository>();
        services.AddScoped<IMapRepository, MapRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<ICredibilityRepository, CredibilityRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IStaffRepository, StaffRepository>();
        services.AddScoped<IAuthTokenRepository, AuthTokenRepository>();

        return services;
    }
}

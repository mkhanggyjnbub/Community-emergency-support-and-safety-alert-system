using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Net.Http.Headers;
using SOS.DAL.Database;
using SOS.DAL.ExternalServices.Caching;
using SOS.DAL.ExternalServices.Cloudinary;
using SOS.DAL.ExternalServices.Implementations;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Mapbox;
using SOS.DAL.ExternalServices.Nominatim;
using SOS.DAL.ExternalServices.Places;
using SOS.DAL.ExternalServices.QrCode;
using SOS.DAL.ExternalServices.Security;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDataAccess(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<SosDbContext>(options =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions => npgsqlOptions.UseNetTopologySuite()));

        services
            .AddOptions<CloudinaryOptions>()
            .Bind(configuration.GetSection(CloudinaryOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.CloudName), "Cloudinary:CloudName is required.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.ApiKey), "Cloudinary:ApiKey is required.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.ApiSecret), "Cloudinary:ApiSecret is required.")
            .ValidateOnStart();
        services.AddSingleton<IEvidenceFileStorage, CloudinaryEvidenceStorage>();
        services.AddSingleton<IAvatarStorage, CloudinaryAvatarStorage>();
        services.AddHttpClient("CloudinaryEvidence");
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<IAccessTokenProvider, JwtAccessTokenProvider>();
        services.AddSingleton<IQrCodeGenerator, QrCodeSvgGenerator>();
        services
            .AddOptions<MapboxOptions>()
            .Bind(configuration.GetSection(MapboxOptions.SectionName));
        services.AddSingleton<IMapProviderConfiguration, MapboxProviderConfiguration>();
        services.AddHttpClient<MapboxPlacesClient>(client =>
        {
            client.BaseAddress = new Uri("https://api.mapbox.com/");
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddTransient<IMapPlacesProvider>(provider =>
            provider.GetRequiredService<MapboxPlacesClient>());
        services
            .AddOptions<NominatimOptions>()
            .Bind(configuration.GetSection(NominatimOptions.SectionName))
            .Validate(
                options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out _),
                "Nominatim:BaseUrl must be an absolute URL.")
            .Validate(
                options => ProductInfoHeaderValue.TryParse(options.UserAgent, out _),
                "Nominatim:UserAgent must be a valid HTTP User-Agent product value.")
            .Validate(
                options => options.CacheMinutes is >= 1 and <= 1440,
                "Nominatim:CacheMinutes must be between 1 and 1440.")
            .Validate(
                options => options.MaxCacheEntries is >= 10 and <= 10000,
                "Nominatim:MaxCacheEntries must be between 10 and 10000.")
            .ValidateOnStart();
        var maxNominatimCacheEntries = configuration.GetValue<int?>(
                $"{NominatimOptions.SectionName}:MaxCacheEntries")
            ?? 500;
        services.AddMemoryCache();
        services.AddSingleton(_ => new MemoryCache(new MemoryCacheOptions
        {
            SizeLimit = Math.Clamp(maxNominatimCacheEntries, 10, 10000)
        }));
        services.AddSingleton<MemoryPlaceSearchCache>(provider =>
            new MemoryPlaceSearchCache(provider.GetRequiredService<MemoryCache>()));

        services
            .AddOptions<RedisOptions>()
            .Bind(configuration.GetSection(RedisOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.InstanceName),
                "Redis:InstanceName is required.")
            .ValidateOnStart();

        var redisConnection = configuration.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(redisConnection))
        {
            services.AddSingleton<IPlaceSearchCache>(provider =>
                provider.GetRequiredService<MemoryPlaceSearchCache>());
        }
        else
        {
            var redisInstanceName = configuration.GetValue<string>(
                    $"{RedisOptions.SectionName}:InstanceName")
                ?? "sos:viewmap:";
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnection;
                options.InstanceName = redisInstanceName;
            });
            services.AddSingleton<IPlaceSearchCache, RedisPlaceSearchCache>();
        }

        services.AddHttpClient<NominatimPlacesClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<NominatimOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl, UriKind.Absolute);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddTransient<IMapPlacesProvider>(provider =>
            provider.GetRequiredService<NominatimPlacesClient>());
        services.AddTransient<IMapPlacesClient, HybridMapPlacesClient>();

        services.Configure<SOS.Shared.Options.SmtpOptions>(configuration.GetSection(SOS.Shared.Options.SmtpOptions.SectionName));
        services.AddSingleton<IEmailSender, SmtpEmailSender>();

        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ISosRequestRepository, SosRequestRepository>();
        services.AddScoped<ISafetyCircleRepository, SafetyCircleRepository>();
        services.AddScoped<IContactRepository, ContactRepository>();
        services.AddScoped<IRescueRepository, RescueRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<ICredibilityRepository, CredibilityRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IEvidenceRepository, EvidenceRepository>();
        services.AddScoped<IDatabaseHealthRepository, DatabaseHealthRepository>();
        services.AddScoped<IStaffRepository, StaffRepository>();
        services.AddScoped<IAuthTokenRepository, AuthTokenRepository>();
        services.AddScoped<ILoginDeviceRepository, LoginDeviceRepository>();
        services.AddScoped<IAuthUnitOfWork, AuthUnitOfWork>();
        services.AddSingleton<IVerificationTokenHasher, VerificationTokenHasher>();

        return services;
    }
}

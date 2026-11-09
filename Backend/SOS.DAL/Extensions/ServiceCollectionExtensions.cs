using Microsoft.Extensions.DependencyInjection.Extensions;
using SOS.DAL.ExternalServices.Ekyc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using System.Net.Http.Headers;
using SOS.DAL.Database;
using SOS.DAL.ExternalServices.Caching;
using SOS.DAL.ExternalServices.Cloudinary;
using SOS.DAL.ExternalServices.Implementations;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Mapbox;
using SOS.DAL.ExternalServices.Nominatim;
using SOS.DAL.ExternalServices.Options;
using SOS.DAL.ExternalServices.Places;
using SOS.DAL.ExternalServices.Security;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Interfaces;
using StackExchange.Redis;

namespace SOS.DAL.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDataAccess(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScoped<ISupporterCoordinationRepository, SupporterCoordinationRepository>();
        services.TryAddScoped<IActivityContextAccessor, BackgroundActivityContextAccessor>();
        services.AddScoped<ActivityLogInterceptor>();
        services.AddScoped<ISystemLogRepository, SystemLogRepository>();
        services.AddDbContext<SosDbContext>((provider, options) =>
            options.AddInterceptors(provider.GetRequiredService<ActivityLogInterceptor>()).UseNpgsql(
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
        services.AddSingleton<IDangerZoneImageStorage, CloudinaryDangerZoneImageStorage>();
        services.AddSingleton<IAvatarStorage, CloudinaryAvatarStorage>();
        services.AddSingleton<IReportImageStorage, CloudinaryReportImageStorage>();
        services.AddHttpClient("CloudinaryEvidence");
        services.AddHttpClient("CloudinaryDangerZone");
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.Configure<GoogleAuthOptions>(configuration.GetSection("GoogleAuth"));
        services.AddSingleton<IGoogleIdentityVerifier, GoogleIdentityVerifier>();
        services.AddSingleton<IAccessTokenProvider, JwtAccessTokenProvider>();
        services
            .AddOptions<MapboxOptions>()
            .Bind(configuration.GetSection(MapboxOptions.SectionName))
            .Validate(
                options => options.RequestTimeoutSeconds is >= 1 and <= 15,
                "Mapbox:RequestTimeoutSeconds must be between 1 and 15.")
            .ValidateOnStart();
        services.AddSingleton<IMapProviderConfiguration, MapboxProviderConfiguration>();
        services.AddHttpClient<MapboxPlacesClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<MapboxOptions>>().Value;
            client.BaseAddress = new Uri("https://api.mapbox.com/");
            client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
        });
        services.AddHttpClient<IMapDirectionsClient, MapboxDirectionsClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<MapboxOptions>>().Value;
            client.BaseAddress = new Uri("https://api.mapbox.com/");
            client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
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
                options => options.RequestTimeoutSeconds is >= 1 and <= 15,
                "Nominatim:RequestTimeoutSeconds must be between 1 and 15.")
            .ValidateOnStart();

        services
            .AddOptions<RedisOptions>()
            .Bind(configuration.GetSection(RedisOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.InstanceName),
                "Redis:InstanceName is required.")
            .Validate(
                options => options.ConnectTimeoutMilliseconds is >= 100 and <= 5000,
                "Redis:ConnectTimeoutMilliseconds must be between 100 and 5000.")
            .Validate(
                options => options.OperationTimeoutMilliseconds is >= 100 and <= 5000,
                "Redis:OperationTimeoutMilliseconds must be between 100 and 5000.")
            .ValidateOnStart();

        var redisConnection = configuration.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(redisConnection))
        {
            throw new InvalidOperationException("ConnectionStrings:Redis is required.");
        }

        var redisInstanceName = configuration.GetValue<string>(
                $"{RedisOptions.SectionName}:InstanceName")
            ?? "sos:viewmap:";
        var redisConnectTimeout = Math.Clamp(
            configuration.GetValue<int?>(
                $"{RedisOptions.SectionName}:ConnectTimeoutMilliseconds") ?? 1000,
            100,
            5000);
        var redisOperationTimeout = Math.Clamp(
            configuration.GetValue<int?>(
                $"{RedisOptions.SectionName}:OperationTimeoutMilliseconds") ?? 1000,
            100,
            5000);
        var redisConfiguration = ConfigurationOptions.Parse(redisConnection);
        redisConfiguration.AbortOnConnectFail = false;
        redisConfiguration.ConnectTimeout = redisConnectTimeout;
        redisConfiguration.SyncTimeout = redisOperationTimeout;
        redisConfiguration.AsyncTimeout = redisOperationTimeout;
        services.AddStackExchangeRedisCache(options =>
        {
            options.ConfigurationOptions = redisConfiguration;
            options.InstanceName = redisInstanceName;
        });
        services.AddSingleton<IConnectionMultiplexer>(_ =>
            ConnectionMultiplexer.Connect(redisConfiguration));
        services.AddSingleton<IPlaceSearchCache, RedisPlaceSearchCache>();
        services.AddSingleton<ICommentRateLimitStore, RedisCommentRateLimitStore>();

        services.AddHttpClient<NominatimPlacesClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<NominatimOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl, UriKind.Absolute);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
            client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
        });
        services.AddTransient<IMapPlacesProvider>(provider =>
            provider.GetRequiredService<NominatimPlacesClient>());
        services.AddTransient<IMapPlacesClient, HybridMapPlacesClient>();

        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.Configure<FirebaseMessagingOptions>(configuration.GetSection(FirebaseMessagingOptions.SectionName));
        services.AddHttpClient<INotificationPushSender, FirebaseNotificationPushSender>(client =>
            client.Timeout = TimeSpan.FromSeconds(15));

        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ISosRequestRepository, SosRequestRepository>();
        services.AddScoped<ISafetyCircleRepository, SafetyCircleRepository>();
        services.AddScoped<IContactRepository, ContactRepository>();
        services.AddScoped<IRescueRepository, RescueRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<ICredibilityRepository, CredibilityRepository>();
        services.AddScoped<ISupporterPerformanceRepository, SupporterPerformanceRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IEkycRepository, EkycRepository>();
        services.AddScoped<ISupporterRegistrationRepository, SupporterRegistrationRepository>();
        services.Configure<EkycOptions>(configuration.GetSection("Ekyc"));
        services.Configure<VnptEkycOptions>(configuration.GetSection("Vnpt"));
        services.AddHttpClient<VnptEkycProvider>(client => client.Timeout = TimeSpan.FromSeconds(20))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();
        services.AddScoped<MockEkycProvider>();
        services.AddScoped<IEkycProvider>(sp => {
            var mode = configuration["Ekyc:Provider"] ?? "Mock";
            return mode switch { "Mock" => sp.GetRequiredService<MockEkycProvider>(), "VNPT" => sp.GetRequiredService<VnptEkycProvider>(),
                _ => throw new InvalidOperationException("Ekyc:Provider must be Mock or VNPT.") };
        });
        services.AddScoped<IStatisticsRepository, StatisticsRepository>();
        services.AddScoped<ICommentRepository, CommentRepository>();
        services.AddScoped<IEvidenceRepository, EvidenceRepository>();
        services.AddScoped<ICheckpointRepository, CheckpointRepository>();
        services.AddScoped<IDangerousRouteRepository, DangerousRouteRepository>();
        services.AddScoped<IDangerZoneRepository, DangerZoneRepository>();
        services.AddScoped<IMapSafetyVerificationRepository, MapSafetyVerificationRepository>();
        services.AddScoped<IDatabaseHealthRepository, DatabaseHealthRepository>();
        services.AddScoped<IStaffRepository, StaffRepository>();
        services.AddScoped<IAuthTokenRepository, AuthTokenRepository>();
        services.AddScoped<IViolationBehaviorRepository, ViolationBehaviorRepository>();
        services.AddScoped<IPenaltyRepository, PenaltyRepository>();
        services.AddScoped<IViolationEnforcementRepository, ViolationEnforcementRepository>();
        services.AddScoped<IAutomatedViolationDetectionRepository, AutomatedViolationDetectionRepository>();
        services.AddScoped<ILoginDeviceRepository, LoginDeviceRepository>();
        services.AddScoped<IAuthUnitOfWork, AuthUnitOfWork>();
        services.AddSingleton<IVerificationTokenHasher, VerificationTokenHasher>();
        services.AddSingleton<ILiveLocationStore, InMemoryLiveLocationStore>();

        return services;
    }
}

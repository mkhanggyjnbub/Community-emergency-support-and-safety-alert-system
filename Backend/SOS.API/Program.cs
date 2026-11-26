using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.FileProviders;
using SOS.API.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(options =>
    SOS.API.Configurations.ReverseProxyConfiguration.Configure(options, builder.Configuration));
builder.Services.AddHttpsRedirection(options =>
    builder.Configuration.GetSection("HttpsRedirection").Bind(options));
// Local catalog file, copied alongside published API files. No Excel dependency.
builder.Services.AddSingleton(SOS.API.Configurations.ProfileAddressConfiguration.Load(builder.Environment.ContentRootPath));
const string developmentWebCorsPolicy = "DevelopmentWeb";

if (builder.Environment.IsDevelopment())
{
    // The Windows Event Log provider requires elevated permissions on some
    // machines. Local development only needs console/debug output.
    builder.Logging.ClearProviders();
    builder.Logging.AddConsole();
    builder.Logging.AddDebug();

    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    builder.Services.AddCors(options => options.AddPolicy(
        developmentWebCorsPolicy,
        policy => policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .WithExposedHeaders("Retry-After")
            .AllowAnyMethod()
            .AllowCredentials()));
}

builder.Services.AddPresentation(builder.Configuration);

if (builder.Environment.IsDevelopment())
{
    // Keep development keys with the application so runs with different Windows
    // privilege levels do not read an incompatible user-profile DPAPI key ring.
    var developmentKeyDirectory = new DirectoryInfo(
        Path.Combine(builder.Environment.ContentRootPath, ".data-protection"));
    builder.Services
        .AddDataProtection()
        .SetApplicationName("SOS.API.Development")
        .PersistKeysToFileSystem(developmentKeyDirectory);
}

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Resolve the original HTTPS scheme before redirects, authentication and audit.
app.UseForwardedHeaders();
app.UseMiddleware<SOS.API.Middleware.SystemActivityMiddleware>();
app.UseApiExceptionHandling();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseRouting();

if (app.Environment.IsDevelopment())
{
    app.UseCors(developmentWebCorsPolicy);

    var webClientPath = Path.GetFullPath(
        Path.Combine(app.Environment.ContentRootPath, "..", "..", "SOS.Web"));
    if (Directory.Exists(webClientPath))
    {
        var webClientFiles = new PhysicalFileProvider(webClientPath);
        app.UseDefaultFiles(new DefaultFilesOptions
        {
            FileProvider = webClientFiles
        });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = webClientFiles,
            OnPrepareResponse = context =>
            {
                context.Context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
                context.Context.Response.Headers.Pragma = "no-cache";
                context.Context.Response.Headers.Expires = "0";
            }
        });
    }
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();

app.MapHub<SOS.API.Hubs.SafetyAlertHub>(
    "/hubs/safety-alerts", options => options.CloseOnAuthenticationExpiration = true
);

app.Run();

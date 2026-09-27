using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOS.API.Extensions;
using SOS.DAL.Database;

var builder = WebApplication.CreateBuilder(args);
const string developmentWebCorsPolicy = "DevelopmentWeb";

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddCors(options => options.AddPolicy(
        developmentWebCorsPolicy,
        policy => policy
            .SetIsOriginAllowed(origin =>
                Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
                uri.IsLoopback &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            .AllowAnyHeader()
            .AllowAnyMethod()));
}

builder.Services.AddDbContext<SosDbContext>(options =>
{
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        npgsqlOptions =>
        {
            npgsqlOptions.UseNetTopologySuite();
        });
});

builder.Services.AddSignalR();

builder.Services.AddPresentation(builder.Environment);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    app.MapGet("/api/SafetyCircle/test-user", (ClaimsPrincipal user) => Results.Ok(new
    {
        isAuthenticated = user.Identity?.IsAuthenticated == true,
        userId = user.FindFirstValue(ClaimTypes.NameIdentifier),
        role = user.FindFirstValue(ClaimTypes.Role)
    })).RequireAuthorization();
}

app.UseHttpsRedirection();

if (app.Environment.IsDevelopment())
{
    app.UseCors(developmentWebCorsPolicy);
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapHub<SOS.API.Hubs.SafetyAlertHub>(
    "/hubs/safety-alerts"
);

app.Run();

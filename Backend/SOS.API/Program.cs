using Microsoft.EntityFrameworkCore;
using SOS.API.Extensions;
using SOS.DAL.Database;

var builder = WebApplication.CreateBuilder(args);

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

builder.Services.AddPresentation();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapHub<SOS.API.Hubs.SafetyAlertHub>(
    "/hubs/safety-alerts"
);

app.Run();
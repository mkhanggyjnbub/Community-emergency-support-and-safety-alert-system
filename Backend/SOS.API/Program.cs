using SOS.API.Extensions;

var builder = WebApplication.CreateBuilder(args);
const string developmentWebCorsPolicy = "DevelopmentWeb";

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddCors(options => options.AddPolicy(
        developmentWebCorsPolicy,
        policy => policy
            .WithOrigins("http://localhost:3000")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()));
}

builder.Services.AddPresentation(builder.Configuration);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseRouting();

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

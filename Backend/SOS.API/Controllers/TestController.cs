using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/test")]
public sealed class TestController : ControllerBase
{
    private readonly ISystemHealthService _healthService;
    private readonly IWebHostEnvironment _environment;

    public TestController(
        ISystemHealthService healthService,
        IWebHostEnvironment environment)
    {
        _healthService = healthService;
        _environment = environment;
    }

    [HttpGet("database")]
    public async Task<IActionResult> TestDatabase(CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment()) return NotFound();

        try
        {
            var connected = await _healthService.CanConnectToDatabaseAsync(cancellationToken);
            var data = new DatabaseHealthResponse(connected);
            return connected
                ? Ok(ApiResponse<DatabaseHealthResponse>.Ok(
                    data,
                    "Neon PostgreSQL connection successful"))
                : StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    ApiResponse<DatabaseHealthResponse>.Fail("Cannot connect to database"));
        }
        catch (Exception exception)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                ApiResponse<DatabaseHealthResponse>.Fail(
                    "Database health check failed.",
                    exception.Message));
        }
    }

    public sealed record DatabaseHealthResponse(bool Connected);
}

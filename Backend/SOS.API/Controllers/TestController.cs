using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/test")]
public class TestController : ControllerBase
{
    private readonly SosDbContext _context;

    public TestController(SosDbContext context)
    {
        _context = context;
    }


    [HttpGet("database")]
    public async Task<IActionResult> TestDatabase()
    {
        try
        {
            var result = await _context.Database.CanConnectAsync();

            return Ok(new
            {
                Connected = result,
                Message = result
                    ? "Neon PostgreSQL connection successful"
                    : "Cannot connect to database"
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new
            {
                Connected = false,
                Error = ex.Message
            });
        }
    }
}
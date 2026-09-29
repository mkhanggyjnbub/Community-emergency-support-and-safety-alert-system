using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Contracts.SosRequests;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class SosRequestController : ControllerBase
{
    private readonly ISosRequestService _sosRequestService;
    private readonly IWebHostEnvironment _environment;

    public SosRequestController(
        ISosRequestService sosRequestService,
        IWebHostEnvironment environment)
    {
        _sosRequestService = sosRequestService;
        _environment = environment;
    }

    [HttpPost]
    [ProducesResponseType<CreateSosResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<CreateSosResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CreateSosResponse>> Create(
        [FromBody] CreateSosRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (!IsIdempotencyKeyValid(request.ClientRequestId, idempotencyKey))
        {
            return BadRequest();
        }

        var requesterUserId = ResolveRequesterUserId(request);
        if (requesterUserId is null)
        {
            return Unauthorized();
        }

        return await CreateResponseAsync(
            requesterUserId.Value,
            request,
            cancellationToken);
    }

    [HttpPut("{sosRequestId:guid}/close")]
    [ProducesResponseType<CloseSosResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CloseSosResponse>> Close(
        Guid sosRequestId,
        [FromBody] CloseSosRequest request,
        CancellationToken cancellationToken)
    {
        var requesterUserId = ResolveRequesterUserId(request.RequesterUserId);
        if (requesterUserId is null)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _sosRequestService.CloseAsync(
                requesterUserId.Value,
                sosRequestId,
                request,
                cancellationToken));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (ArgumentException)
        {
            return BadRequest();
        }
        catch (InvalidOperationException)
        {
            return Conflict();
        }
    }

    private Guid? ResolveRequesterUserId(CreateSosRequest request)
    {
        return ResolveRequesterUserId(request.RequesterUserId);
    }

    private Guid? ResolveRequesterUserId(Guid? requestedUserId)
    {
        var claimValue =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        if (Guid.TryParse(claimValue, out var authenticatedUserId))
        {
            return authenticatedUserId;
        }

        return _environment.IsDevelopment()
            ? requestedUserId
            : null;
    }

    private static bool IsIdempotencyKeyValid(
        Guid clientRequestId,
        string? idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return true;
        }

        return Guid.TryParse(idempotencyKey, out var headerValue)
            && headerValue == clientRequestId;
    }

    private async Task<ActionResult<CreateSosResponse>> CreateResponseAsync(
        Guid requesterUserId,
        CreateSosRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _sosRequestService.CreateAsync(
                requesterUserId,
                request,
                cancellationToken);
            return response.Created
                ? StatusCode(StatusCodes.Status201Created, response)
                : Ok(response);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (ArgumentException)
        {
            return BadRequest();
        }
        catch (InvalidOperationException)
        {
            return Conflict();
        }
    }
}

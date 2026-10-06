using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Contracts.Contacts;
using System.Data;

namespace SOS.API.Controllers;

[ApiController]
[Authorize(Roles = "Customer,Supporter")]
[Route("api/contacts")]
public sealed class ContactController : ControllerBase
{
    private readonly IContactService _contacts;

    public ContactController(IContactService contacts)
    {
        _contacts = contacts;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ContactResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ContactResponse>>> GetContacts(
        CancellationToken cancellationToken)
    {
        var claimValue =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(claimValue, out var userId) || userId == Guid.Empty)
        {
            return Unauthorized();
        }

        return Ok(await _contacts.GetContactsAsync(userId, cancellationToken));
    }

    [HttpGet("settings")]
    public async Task<ActionResult<ContactSettingsResponse>> GetSettings(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        try { return Ok(await _contacts.GetSettingsAsync(userId, cancellationToken)); }
        catch (KeyNotFoundException) { return NotFound(); }
    }

    [HttpPost]
    public async Task<ActionResult<ContactResponse>> CreateContact(
        [FromBody] ContactMutationRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        try
        {
            var created = await _contacts.CreateContactAsync(userId, request, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, created);
        }
        catch (ArgumentException error) { return BadRequest(new { message = error.Message }); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (DBConcurrencyException error) { return Conflict(new { message = error.Message }); }
    }

    [HttpPut("{contactId:guid}")]
    public async Task<ActionResult<ContactResponse>> UpdateContact(
        Guid contactId, [FromBody] ContactMutationRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        try { return Ok(await _contacts.UpdateContactAsync(userId, contactId, request, cancellationToken)); }
        catch (ArgumentException error) { return BadRequest(new { message = error.Message }); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (DBConcurrencyException error) { return Conflict(new { message = error.Message }); }
    }

    [HttpDelete("{contactId:guid}")]
    public async Task<IActionResult> DeleteContact(Guid contactId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        try
        {
            await _contacts.DeleteContactAsync(userId, contactId, cancellationToken);
            return NoContent();
        }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (DBConcurrencyException error) { return Conflict(new { message = error.Message }); }
    }

    [HttpPut("settings")]
    public async Task<ActionResult<ContactSettingsResponse>> SaveSettings(
        [FromBody] SaveContactSettingsRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        try { return Ok(await _contacts.SaveSettingsAsync(userId, request, cancellationToken)); }
        catch (ArgumentException error) { return BadRequest(new { message = error.Message }); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (DBConcurrencyException error) { return Conflict(new { message = error.Message }); }
    }

    private bool TryGetUserId(out Guid userId)
    {
        var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        return Guid.TryParse(claimValue, out userId) && userId != Guid.Empty;
    }
}

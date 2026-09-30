using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Contracts.Contacts;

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
}

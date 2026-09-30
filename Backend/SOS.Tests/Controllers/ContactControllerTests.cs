using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.API.Controllers;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Contracts.Contacts;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class ContactControllerTests
{
    [TestMethod]
    public async Task GetContacts_UsesAuthenticatedSubjectAndReturnsEmpty200()
    {
        var ownerId = Guid.NewGuid();
        var service = new ContactServiceStub();
        var controller = CreateController(service, ownerId.ToString());

        var result = await controller.GetContacts(CancellationToken.None);

        Assert.AreEqual(ownerId, service.RequestedOwnerId);
        var ok = result.Result as OkObjectResult;
        Assert.IsNotNull(ok);
        Assert.AreEqual(StatusCodes.Status200OK, ok.StatusCode);
        Assert.HasCount(0, (IReadOnlyList<ContactResponse>)ok.Value!);
    }

    [TestMethod]
    public async Task GetContacts_WithInvalidSubject_ReturnsUnauthorizedWithoutQuery()
    {
        var service = new ContactServiceStub();
        var controller = CreateController(service, "invalid");

        var result = await controller.GetContacts(CancellationToken.None);

        Assert.IsInstanceOfType<UnauthorizedResult>(result.Result);
        Assert.IsNull(service.RequestedOwnerId);
    }

    [TestMethod]
    public void Controller_RequiresCustomerOrSupporterRole()
    {
        var policy = (AuthorizeAttribute?)Attribute.GetCustomAttribute(
            typeof(ContactController), typeof(AuthorizeAttribute));

        Assert.IsNotNull(policy);
        CollectionAssert.AreEquivalent(
            new[] { "Customer", "Supporter" },
            policy.Roles!.Split(','));
    }

    private static ContactController CreateController(IContactService service, string subject) =>
        new(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, subject)], "Test"))
                }
            }
        };

    private sealed class ContactServiceStub : IContactService
    {
        public Guid? RequestedOwnerId { get; private set; }

        public Task<IReadOnlyList<ContactResponse>> GetContactsAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            RequestedOwnerId = userId;
            return Task.FromResult<IReadOnlyList<ContactResponse>>([]);
        }
    }
}

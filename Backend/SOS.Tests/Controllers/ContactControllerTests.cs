using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.API.Controllers;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.DTOs.Contacts;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class ContactControllerTests
{
    // Chức năng UC-4.1 View Contacts. Mục đích: xác minh chủ tài khoản hợp lệ chỉ xem danh bạ của mình.
    // Arrange: claim chủ sở hữu và dịch vụ trả danh sách rỗng; Act: gọi GetContacts; Assert: truy vấn đúng chủ và trả 200 với danh sách rỗng.
    [TestCategory("UT017-05")]
    [TestMethod]
    [TestCategory("UT170-01")]
    public async Task UT170_01_GetContacts_AuthenticatedOwner_ReturnsOwnEmptyList()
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

    // Chức năng UC-4.1 View Contacts. Mục đích: ngăn truy cập khi claim định danh không hợp lệ.
    // Arrange: claim sai định dạng; Act: gọi GetContacts; Assert: trả 401 và không gọi dịch vụ danh bạ.
    [TestCategory("UT017-06")]
    [TestMethod]
    [TestCategory("UT170-02")]
    public async Task UT170_02_GetContacts_InvalidSubject_RejectsWithoutServiceCall()
    {
        var service = new ContactServiceStub();
        var controller = CreateController(service, "invalid");

        var result = await controller.GetContacts(CancellationToken.None);

        Assert.IsInstanceOfType<UnauthorizedResult>(result.Result);
        Assert.IsNull(service.RequestedOwnerId);
    }

    // Chức năng UC-4.1 View Contacts. Mục đích: kiểm tra khai báo quyền của controller liên hệ.
    // Arrange: lấy thuộc tính Authorize bằng reflection; Act: đọc danh sách vai trò; Assert: chỉ Customer và Supporter được khai báo.
    [TestCategory("UT017-07")]
    [TestCategory("Architecture")]
    [TestMethod]
    public void UT017_07_ViewContacts_ControllerRolePolicy_RequiresCustomerOrSupporter()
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

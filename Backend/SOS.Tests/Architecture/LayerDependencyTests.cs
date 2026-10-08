using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.API.Controllers;
using SOS.BLL.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;

namespace SOS.Tests.Architecture;

[TestClass]
public sealed class LayerDependencyTests
{
    [TestMethod]
    public void Api_DoesNotReferenceDalDirectly()
    {
        var references = typeof(EvidenceController).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name)
            .ToArray();

        CollectionAssert.DoesNotContain(references, "SOS.DAL");
    }

    [TestMethod]
    public void BusinessLogic_DoesNotReferenceAspNetCore()
    {
        var references = typeof(IEvidenceService).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name ?? string.Empty)
            .Where(name => name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal))
            .ToArray();

        Assert.HasCount(0, references);
    }

    [TestMethod]
    public void BusinessLogic_DoesNotReferenceInfrastructureImplementations()
    {
        var references = typeof(IEvidenceService).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name ?? string.Empty)
            .ToArray();

        CollectionAssert.DoesNotContain(references, "BCrypt.Net-Next");
        CollectionAssert.DoesNotContain(references, "BCrypt.Net");
        CollectionAssert.DoesNotContain(references, "QRCoder");
        CollectionAssert.DoesNotContain(references, "System.IdentityModel.Tokens.Jwt");
    }

    [TestMethod]
    public void ViolationBehaviorController_SeparatesViewerAndAdministratorRoles()
    {
        var get = typeof(ViolationBehaviorsController).GetMethod("Get")!;
        var create = typeof(ViolationBehaviorsController).GetMethod("Create")!;
        var getAuthorize = get.GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>().Single();
        var createAuthorize = create.GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>().Single();

        Assert.AreEqual("Administrator,Customer,Supporter", getAuthorize.Roles);
        Assert.AreEqual("Administrator", createAuthorize.Roles);
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.API.Controllers;
using SOS.BLL.DTOs.Auth;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Responses;

namespace SOS.Tests.Architecture;

[TestClass]
public sealed class LayerDependencyTests
{
    [TestMethod]
    public void GoogleLoginEndpoints_HaveSeparateTypedAnonymousActions()
    {
        var routes = typeof(AuthController).GetMethods()
            .SelectMany(method => method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.HttpPostAttribute), true)
                .Cast<Microsoft.AspNetCore.Mvc.HttpPostAttribute>().Select(route => (Method: method, route.Template)))
            .ToDictionary(item => item.Template!, item => item.Method);
        Assert.IsFalse(routes.ContainsKey("google"));
        foreach (var (route, dto) in new[] {
            ("google_user", typeof(GoogleUserLoginRequest)),
            ("google_staff", typeof(GoogleStaffLoginRequest)) })
        {
            var method = routes[route];
            Assert.AreEqual(dto, method.GetParameters()[0].ParameterType);
            Assert.IsTrue(method.IsDefined(typeof(AllowAnonymousAttribute), true));
            Assert.IsNull(dto.GetProperty("LoginType"));
        }
    }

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
    public void Shared_DoesNotReferenceOtherProjects()
    {
        var references = typeof(SOS.Shared.Responses.ApiResponse<>).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name ?? string.Empty)
            .ToArray();

        CollectionAssert.DoesNotContain(references, "SOS.API");
        CollectionAssert.DoesNotContain(references, "SOS.BLL");
        CollectionAssert.DoesNotContain(references, "SOS.DAL");
    }

    [TestMethod]
    public void FeatureDtosAndValidators_LiveInBusinessLogic()
    {
        var bll = typeof(IEvidenceService).Assembly;
        var shared = typeof(SOS.Shared.Responses.ApiResponse<>).Assembly;

        Assert.AreEqual(bll, typeof(SOS.BLL.DTOs.Auth.UserLoginRequest).Assembly);
        Assert.AreEqual(bll, typeof(SOS.BLL.Validators.UserLoginRequestValidator).Assembly);
        Assert.IsFalse(shared.GetTypes().Any(type => type.Namespace == "SOS.Shared.Contracts.Auth"));
    }

    [TestMethod]
    public void BusinessExceptions_AreNotInShared()
    {
        var shared = typeof(SOS.Shared.Responses.ApiResponse<>).Assembly;

        Assert.IsNull(shared.GetType("SOS.Shared.Exceptions.AuthenticationFailedException"));
        Assert.IsNull(shared.GetType("SOS.Shared.Exceptions.AccountDisabledException"));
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

    [TestMethod]
    public void PenaltyController_SeparatesViewerAndAdministratorRoles()
    {
        var get = typeof(PenaltiesController).GetMethod("Get")!;
        var create = typeof(PenaltiesController).GetMethod("Create")!;
        var update = typeof(PenaltiesController).GetMethod("Update")!;
        var delete = typeof(PenaltiesController).GetMethod("Delete")!;

        Assert.AreEqual(
            "Administrator,Customer,Supporter",
            get.GetCustomAttributes(typeof(AuthorizeAttribute), true)
                .Cast<AuthorizeAttribute>().Single().Roles);
        foreach (var action in new[] { create, update, delete })
        {
            Assert.AreEqual(
                "Administrator",
                action.GetCustomAttributes(typeof(AuthorizeAttribute), true)
                    .Cast<AuthorizeAttribute>().Single().Roles);
        }
    }

    [TestMethod]
    public void Shared_DoesNotReferenceApplicationLayers()
    {
        var references = typeof(ApiResponse<>).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name ?? string.Empty)
            .ToArray();

        CollectionAssert.DoesNotContain(references, "SOS.API");
        CollectionAssert.DoesNotContain(references, "SOS.BLL");
        CollectionAssert.DoesNotContain(references, "SOS.DAL");
    }

    [TestMethod]
    public void FeatureDtos_AreOwnedByBusinessLogic_NotShared()
    {
        Assert.AreEqual("SOS.BLL", typeof(UserLoginRequest).Assembly.GetName().Name);

        var sharedFeatureContracts = typeof(ApiResponse<>).Assembly
            .GetTypes()
            .Where(type => type.Namespace?.StartsWith(
                "SOS.Shared.Contracts",
                StringComparison.Ordinal) == true)
            .Select(type => type.FullName ?? type.Name)
            .ToArray();

        Assert.HasCount(0, sharedFeatureContracts);
    }

    [TestMethod]
    public void CheckpointRepository_DoesNotExposeEfEntities()
    {
        var exposedEntityTypes = typeof(ICheckpointRepository)
            .GetMethods()
            .SelectMany(method => method.GetParameters()
                .Select(parameter => parameter.ParameterType)
                .Append(method.ReturnType))
            .Select(type => type.ToString())
            .Where(typeName => typeName.Contains("SOS.DAL.Entities", StringComparison.Ordinal))
            .ToArray();

        Assert.HasCount(0, exposedEntityTypes);
        Assert.IsFalse(typeof(ICheckpointRepository).GetInterfaces().Any(interfaceType =>
            interfaceType.IsGenericType
            && interfaceType.GetGenericTypeDefinition() == typeof(IGenericRepository<>)));
    }

    [TestMethod]
    public void LiveLocationStoreImplementation_LivesInDataAccess()
    {
        Assert.AreEqual(
            "SOS.DAL",
            typeof(SOS.DAL.Repositories.Implementations.InMemoryLiveLocationStore)
                .Assembly
                .GetName()
                .Name);
    }
}

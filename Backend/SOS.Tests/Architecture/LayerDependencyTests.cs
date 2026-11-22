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
    public void ApiControllersAndHubs_DoNotExposeDalDependencies()
    {
        var apiAssembly = typeof(EvidenceController).Assembly;
        var violations = apiAssembly.GetTypes()
            .Where(type => type.Namespace?.StartsWith("SOS.API.Controllers", StringComparison.Ordinal) == true
                || type.Namespace?.StartsWith("SOS.API.Hubs", StringComparison.Ordinal) == true)
            .SelectMany(type => type.GetConstructors()
                .SelectMany(constructor => constructor.GetParameters())
                .Select(parameter => $"{type.FullName} constructor: {parameter.ParameterType}"))
            .Where(signature => signature.Contains("SOS.DAL", StringComparison.Ordinal))
            .ToArray();

        Assert.HasCount(0, violations,
            "Controllers and hubs must use BLL services instead of DAL dependencies.");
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

        Assert.AreEqual(bll, typeof(SOS.BLL.DTOs.Auth.LoginRequest).Assembly);
        Assert.AreEqual(bll, typeof(SOS.BLL.Validators.LoginRequestValidator).Assembly);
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
        var getById = typeof(ViolationBehaviorsController).GetMethod("GetById")!;
        var create = typeof(ViolationBehaviorsController).GetMethod("Create")!;
        var update = typeof(ViolationBehaviorsController).GetMethod("Update")!;
        var delete = typeof(ViolationBehaviorsController).GetMethod("Delete")!;

        AssertRoles(get, "Administrator", "Dispatcher", "MapModerator", "Customer", "Supporter");
        AssertRoles(getById, "Administrator", "Dispatcher", "MapModerator", "Customer", "Supporter");
        foreach (var action in new[] { create, update, delete })
        {
            AssertRoles(action, "Administrator");
        }
    }

    [TestMethod]
    public void PenaltyController_SeparatesViewerAndAdministratorRoles()
    {
        var get = typeof(PenaltiesController).GetMethod("Get")!;
        var create = typeof(PenaltiesController).GetMethod("Create")!;
        var update = typeof(PenaltiesController).GetMethod("Update")!;
        var delete = typeof(PenaltiesController).GetMethod("Delete")!;

        var getById = typeof(PenaltiesController).GetMethod("GetById")!;
        AssertRoles(get, "Administrator", "Dispatcher", "MapModerator", "Customer", "Supporter");
        AssertRoles(getById, "Administrator", "Dispatcher", "MapModerator", "Customer", "Supporter");
        foreach (var action in new[] { create, update, delete })
        {
            AssertRoles(action, "Administrator");
        }
    }

    [TestMethod]
    public void CredibilityAccessRulesController_IsAdministratorOnly()
    {
        var authorize = typeof(CredibilityAccessRulesController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>()
            .Single();

        Assert.AreEqual("Administrator", authorize.Roles);
        Assert.IsFalse(typeof(CredibilityAccessRulesController).GetMethods()
            .Any(method => method.GetCustomAttributes(typeof(AllowAnonymousAttribute), true).Any()));
    }

    private static void AssertRoles(System.Reflection.MethodInfo action, params string[] expected)
    {
        var authorize = action.GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>()
            .Single();
        var actual = (authorize.Roles ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        CollectionAssert.AreEquivalent(expected, actual, $"Unexpected roles on {action.DeclaringType?.Name}.{action.Name}.");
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
        Assert.AreEqual("SOS.BLL", typeof(LoginRequest).Assembly.GetName().Name);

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

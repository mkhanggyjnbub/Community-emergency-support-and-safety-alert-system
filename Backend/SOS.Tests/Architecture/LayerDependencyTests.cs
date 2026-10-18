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
}

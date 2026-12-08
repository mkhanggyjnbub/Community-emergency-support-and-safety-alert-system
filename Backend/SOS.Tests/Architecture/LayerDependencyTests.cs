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
    [TestCategory("UT121-40")]
    public void UT121_40_CheckLayerDependency_ApiConstructor_UsesBusinessContracts()
    {
        // Arrange: Chuẩn bị kiểm tra constructor của controller và hub.
        // Act: Gọi API constructors với dữ liệu của từng trường hợp.
        // Assert: Xác minh không có tham số phụ thuộc DAL.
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
    [TestCategory("UT121-41")]
    public void UT121_41_CheckLayerDependency_SharedReferences_ExcludeApplicationLayers()
    {
        // Arrange: Chuẩn bị liệt kê assembly được Shared tham chiếu.
        // Act: Gọi Shared assemblies với dữ liệu của từng trường hợp.
        // Assert: Xác minh không phụ thuộc API, BLL hoặc DAL.
        var references = typeof(SOS.Shared.Responses.ApiResponse<>).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name ?? string.Empty)
            .ToArray();

        CollectionAssert.DoesNotContain(references, "SOS.API");
        CollectionAssert.DoesNotContain(references, "SOS.BLL");
        CollectionAssert.DoesNotContain(references, "SOS.DAL");
    }

    [TestMethod]
    [TestCategory("UT121-42")]
    public void UT121_42_CheckLayerDependency_AuthContracts_BelongToBusinessLayer()
    {
        // Arrange: Chuẩn bị kiểm tra kiểu dữ liệu đăng nhập và validator.
        // Act: Gọi Business contracts với dữ liệu của từng trường hợp.
        // Assert: Xác minh cả hai thuộc BLL.
        var bll = typeof(IEvidenceService).Assembly;
        var shared = typeof(SOS.Shared.Responses.ApiResponse<>).Assembly;

        Assert.AreEqual(bll, typeof(SOS.BLL.DTOs.Auth.LoginRequest).Assembly);
        Assert.AreEqual(bll, typeof(SOS.BLL.Validators.LoginRequestValidator).Assembly);
        Assert.IsFalse(shared.GetTypes().Any(type => type.Namespace == "SOS.Shared.Contracts.Auth"));
    }

    [TestMethod]
    [TestCategory("UT121-43")]
    public void UT121_43_CheckLayerDependency_BusinessExceptions_AreAbsentFromShared()
    {
        // Arrange: Chuẩn bị kiểm tra các kiểu lỗi xác thực.
        // Act: Gọi Business exceptions với dữ liệu của từng trường hợp.
        // Assert: Xác minh không tìm thấy lỗi nghiệp vụ trong Shared.
        var shared = typeof(SOS.Shared.Responses.ApiResponse<>).Assembly;

        Assert.IsNull(shared.GetType("SOS.Shared.Exceptions.AuthenticationFailedException"));
        Assert.IsNull(shared.GetType("SOS.Shared.Exceptions.AccountDisabledException"));
    }

    [TestMethod]
    [TestCategory("UT121-44")]
    public void UT121_44_CheckLayerDependency_BusinessLayer_DoesNotRequireAspNet()
    {
        // Arrange: Chuẩn bị kiểm tra assembly được BLL tham chiếu.
        // Act: Gọi Business references với dữ liệu của từng trường hợp.
        // Assert: Xác minh không có ASP.NET Core.
        var references = typeof(IEvidenceService).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name ?? string.Empty)
            .Where(name => name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal))
            .ToArray();

        Assert.HasCount(0, references);
    }

    [TestMethod]
    [TestCategory("UT121-45")]
    public void UT121_45_CheckLayerDependency_BusinessLayer_ExcludesInfrastructureLibraries()
    {
        // Arrange: Chuẩn bị kiểm tra thư viện hạ tầng của BLL.
        // Act: Gọi Business references với dữ liệu của từng trường hợp.
        // Assert: Xác minh không tham chiếu trực tiếp thư viện hạ tầng.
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
    [TestCategory("UT121-46")]
    public void UT121_46_CheckViolationBehaviorRoles_ReadAndWrite_UseDistinctPermissions()
    {
        // Arrange: Chuẩn bị kiểm tra quyền đọc và ghi hành vi vi phạm.
        // Act: Gọi Get / GetById / Create / Update / Delete với dữ liệu của từng trường hợp.
        // Assert: Xác minh vai trò chỉnh sửa chỉ có quản trị viên.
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
    [TestCategory("UT121-47")]
    public void UT121_47_CheckPenaltyRoles_ReadAndWrite_UseDistinctPermissions()
    {
        // Arrange: Chuẩn bị kiểm tra quyền đọc và sửa hình phạt.
        // Act: Gọi Get / GetById / Create / Update / Delete với dữ liệu của từng trường hợp.
        // Assert: Xác minh vai trò chỉnh sửa chỉ có quản trị viên.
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
    [TestCategory("UT121-48")]
    public void UT121_48_CheckCredibilityRuleRoles_AdminController_HasNoAnonymousAction()
    {
        // Arrange: Chuẩn bị kiểm tra quyền quản trị quy tắc uy tín.
        // Act: Gọi Authorization metadata với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ quản trị viên truy cập và không có truy cập ẩn danh.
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
    [TestCategory("UT121-49")]
    public void UT121_49_CheckLayerDependency_SharedAssembly_ExcludesBusinessAndStorage()
    {
        // Arrange: Chuẩn bị kiểm tra assembly chứa ApiResponse.
        // Act: Gọi Shared assemblies với dữ liệu của từng trường hợp.
        // Assert: Xác minh không tham chiếu tầng ứng dụng hoặc lưu trữ.
        var references = typeof(ApiResponse<>).Assembly
            .GetReferencedAssemblies()
            .Select(assembly => assembly.Name ?? string.Empty)
            .ToArray();

        CollectionAssert.DoesNotContain(references, "SOS.API");
        CollectionAssert.DoesNotContain(references, "SOS.BLL");
        CollectionAssert.DoesNotContain(references, "SOS.DAL");
    }

    [TestMethod]
    [TestCategory("UT121-50")]
    public void UT121_50_CheckLayerDependency_FeatureDto_ExistsOnlyInBusinessLayer()
    {
        // Arrange: Chuẩn bị kiểm tra sở hữu DTO của tính năng.
        // Act: Gọi Feature contracts với dữ liệu của từng trường hợp.
        // Assert: Xác minh không đặt hợp đồng nghiệp vụ trong Shared.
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
    [TestCategory("UT121-51")]
    public void UT121_51_CheckLayerDependency_CheckpointRepository_HidesEfEntities()
    {
        // Arrange: Chuẩn bị kiểm tra chữ ký kho checkpoint.
        // Act: Gọi ICheckpointRepository với dữ liệu của từng trường hợp.
        // Assert: Xác minh không công khai kiểu EF hoặc kế thừa kho thực thể chung.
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
    [TestCategory("UT121-52")]
    public void UT121_52_CheckLayerDependency_LiveLocationStore_ResidesInDataAccess()
    {
        // Arrange: Chuẩn bị kiểm tra kiểu cài đặt kho vị trí.
        // Act: Gọi InMemoryLiveLocationStore với dữ liệu của từng trường hợp.
        // Assert: Xác minh cài đặt thuộc tầng truy cập dữ liệu.
        Assert.AreEqual(
            "SOS.DAL",
            typeof(SOS.DAL.Repositories.Implementations.InMemoryLiveLocationStore)
                .Assembly
                .GetName()
                .Name);
    }
}

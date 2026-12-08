using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using SOS.API.Controllers;
using SOS.BLL.DTOs.Credibility;
using SOS.BLL.DTOs.Map;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class MapControllerAuthorizationTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    [TestMethod]
    [TestCategory("Architecture")]
    public void DirectionsEndpoint_AllowsAnonymousMapUsers()
    {
        var method = typeof(MapController).GetMethod(nameof(MapController.GetDirections))
            ?? throw new InvalidOperationException("Directions endpoint was not found.");

        Assert.IsNull(method.GetCustomAttribute<AuthorizeAttribute>());
    }

    [TestMethod]
    [TestCategory("Architecture")]
    [DataRow(nameof(MapController.GetDangerZones))]
    [DataRow(nameof(MapController.GetDangerZone))]
    [DataRow(nameof(MapController.GetDangerZoneImage))]
    public void DangerZoneViewingEndpoints_AllowCommunityAndReportReviewStaff(string methodName)
    {
        var method = typeof(MapController).GetMethod(methodName)
            ?? throw new InvalidOperationException($"Method {methodName} was not found.");
        var authorize = method.GetCustomAttribute<AuthorizeAttribute>();

        Assert.IsNotNull(authorize);
        CollectionAssert.AreEquivalent(
            new[] { "Customer", "Supporter", "Administrator", "Dispatcher", "MapModerator" },
            authorize.Roles?.Split(',', StringSplitOptions.RemoveEmptyEntries)
                ?? Array.Empty<string>());
    }

    [TestMethod]
    [TestCategory("Architecture")]
    [DataRow(nameof(MapController.GetManagedCheckpoints))]
    [DataRow(nameof(MapController.CreateManagedCheckpoint))]
    [DataRow(nameof(MapController.GetPendingCheckpointChangeRequests))]
    [DataRow(nameof(MapController.ReviewCheckpointChangeRequest))]
    [DataRow(nameof(MapController.GetCheckpointChangeRequestImage))]
    [DataRow(nameof(MapController.GetManagedDangerZones))]
    [DataRow(nameof(MapController.CreateDangerZone))]
    [DataRow(nameof(MapController.UpdateDangerZone))]
    [DataRow(nameof(MapController.DeleteDangerZone))]
    public void CheckpointManagementEndpoints_AllowOnlyMapModerator(
        string methodName)
    {
        var method = typeof(MapController).GetMethod(methodName)
            ?? throw new InvalidOperationException($"Method {methodName} was not found.");
        var authorize = method.GetCustomAttribute<AuthorizeAttribute>();

        Assert.IsNotNull(authorize);
        CollectionAssert.AreEquivalent(
            new[] { "MapModerator" },
            authorize.Roles?.Split(',', StringSplitOptions.RemoveEmptyEntries)
                ?? Array.Empty<string>());
    }

    [TestMethod]
    [TestCategory("Architecture")]
    [DataRow(nameof(MapController.CreateCheckpoint), "Customer", "Supporter")]
    [DataRow(nameof(MapController.CreateDangerousRoute), "Customer", "Supporter")]
    [DataRow(nameof(MapController.UpdateCheckpoint), "Customer", "Supporter", "MapModerator")]
    [DataRow(nameof(MapController.DeleteCheckpoint), "Customer", "Supporter", "MapModerator")]
    [DataRow(nameof(MapController.UpdateDangerousRoute), "Customer", "Supporter", "MapModerator")]
    [DataRow(nameof(MapController.DeleteDangerousRoute), "Customer", "Supporter", "MapModerator")]
    public void CommunityMapMutationEndpoints_AllowOnlyUsersAndMapModerator(
        string methodName,
        params string[] expectedRoles)
    {
        var method = typeof(MapController).GetMethod(methodName)
            ?? throw new InvalidOperationException($"Method {methodName} was not found.");
        var authorize = method.GetCustomAttribute<AuthorizeAttribute>();

        Assert.IsNotNull(authorize);
        CollectionAssert.AreEquivalent(
            expectedRoles,
            authorize.Roles?.Split(',', StringSplitOptions.RemoveEmptyEntries)
                ?? Array.Empty<string>());
    }

    [TestMethod]
    [TestCategory("Architecture")]
    [DataRow(nameof(MapController.UpdateCheckpoint))]
    [DataRow(nameof(MapController.DeleteCheckpoint))]
    public void SharedCheckpointMutationEndpoints_DeclareAllowedRoles(
        string methodName)
    {
        var method = typeof(MapController).GetMethod(methodName)
            ?? throw new InvalidOperationException($"Method {methodName} was not found.");
        var authorize = method.GetCustomAttribute<AuthorizeAttribute>();

        Assert.IsNotNull(authorize);
        CollectionAssert.AreEquivalent(
            new[] { "Customer", "Supporter", "MapModerator" },
            authorize.Roles?.Split(',', StringSplitOptions.RemoveEmptyEntries)
                ?? Array.Empty<string>());
    }

    [TestMethod]
    [TestCategory("UT171-02")]
    public async Task UT171_02_DeleteCheckpoint_PrivateContentWithReviewRule_CreatesChangeRequest()
    {
        var maps = new Mock<IMapService>();
        var access = Access(CredibilityFeatureCodes.CheckpointDelete, requiresReview: true);
        var controller = Controller(maps, access);

        var result = await controller.DeleteCheckpoint(Guid.NewGuid(), default);

        Assert.IsInstanceOfType<AcceptedResult>(result);
        maps.Verify(item => item.DeleteOwnedPrivateCheckpointAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        maps.Verify(item => item.CreateCheckpointChangeRequestAsync(
            It.IsAny<Guid>(), UserId,
            It.Is<CreateCheckpointChangeRequest>(request => request.RequestType == "delete"),
            null, null, null, 0, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT171-01")]
    public async Task UT171_01_DeleteCheckpoint_PrivateContentWithAllowRule_DeletesDirectly()
    {
        var maps = new Mock<IMapService>();
        maps.Setup(item => item.DeleteOwnedPrivateCheckpointAsync(
                It.IsAny<Guid>(), UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var controller = Controller(maps, Access(CredibilityFeatureCodes.CheckpointDelete));

        var result = await controller.DeleteCheckpoint(Guid.NewGuid(), default);

        Assert.IsInstanceOfType<NoContentResult>(result);
        maps.Verify(item => item.CreateCheckpointChangeRequestAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CreateCheckpointChangeRequest>(),
            It.IsAny<Stream?>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<long>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT172-02")]
    public async Task UT172_02_DeleteDangerousRoute_PrivateContentWithReviewRule_CreatesChangeRequest()
    {
        var maps = new Mock<IMapService>();
        var controller = Controller(maps,
            Access(CredibilityFeatureCodes.DangerousRouteDelete, requiresReview: true));

        var result = await controller.DeleteDangerousRoute(Guid.NewGuid(), default);

        Assert.IsInstanceOfType<AcceptedResult>(result);
        maps.Verify(item => item.DeleteOwnedPrivateDangerousRouteAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        maps.Verify(item => item.CreateDangerousRouteChangeRequestAsync(
            It.IsAny<Guid>(), UserId,
            It.Is<CreateDangerousRouteChangeRequest>(request => request.RequestType == "delete"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT172-01")]
    public async Task UT172_01_DeleteDangerousRoute_PrivateContentWithAllowRule_DeletesDirectly()
    {
        var maps = new Mock<IMapService>();
        maps.Setup(item => item.DeleteOwnedPrivateDangerousRouteAsync(
                It.IsAny<Guid>(), UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var controller = Controller(maps, Access(CredibilityFeatureCodes.DangerousRouteDelete));

        var result = await controller.DeleteDangerousRoute(Guid.NewGuid(), default);

        Assert.IsInstanceOfType<NoContentResult>(result);
        maps.Verify(item => item.CreateDangerousRouteChangeRequestAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CreateDangerousRouteChangeRequest>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    private static MapController Controller(
        Mock<IMapService> maps,
        CredibilityAccessDecision decision)
    {
        var credibility = new Mock<ICredibilityAccessService>();
        credibility.Setup(item => item.CheckAsync(
                UserId, decision.FeatureCode, It.IsAny<CancellationToken>()))
            .ReturnsAsync(decision);
        var controller = new MapController(maps.Object, credibility.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, UserId.ToString()),
                        new Claim(ClaimTypes.Role, "Customer"),
                        new Claim(AuthConstants.LoginTypeClaim, AuthConstants.UserLoginType)
                    ], "test"))
                }
            }
        };
        return controller;
    }

    private static CredibilityAccessDecision Access(string featureCode, bool requiresReview = false) =>
        new(featureCode, true,
            requiresReview ? CredibilityAccessModes.RequireReview : CredibilityAccessModes.Allow,
            requiresReview ? 49 : 95, 90,
            requiresReview ? CredibilityLevel.Restricted : CredibilityLevel.Excellent,
            "Allowed", RequiresReview: requiresReview);
}

using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using SOS.API.Controllers;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class MapControllerAuthorizationTests
{
    [TestMethod]
    public void DirectionsEndpoint_AllowsAnonymousMapUsers()
    {
        var method = typeof(MapController).GetMethod(nameof(MapController.GetDirections))
            ?? throw new InvalidOperationException("Directions endpoint was not found.");

        Assert.IsNull(method.GetCustomAttribute<AuthorizeAttribute>());
    }

    [TestMethod]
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
    [DataRow(nameof(MapController.UpdateCheckpoint))]
    [DataRow(nameof(MapController.DeleteCheckpoint))]
    public void SharedCheckpointMutationEndpoints_RequireAuthenticationAndResolveRoleInController(
        string methodName)
    {
        var method = typeof(MapController).GetMethod(methodName)
            ?? throw new InvalidOperationException($"Method {methodName} was not found.");
        var authorize = method.GetCustomAttribute<AuthorizeAttribute>();

        Assert.IsNotNull(authorize);
        Assert.IsTrue(string.IsNullOrEmpty(authorize.Roles));
    }
}

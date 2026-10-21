using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using SOS.API.Controllers;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class MapControllerAuthorizationTests
{
    [TestMethod]
    [DataRow(nameof(MapController.GetManagedCheckpoints))]
    [DataRow(nameof(MapController.CreateManagedCheckpoint))]
    [DataRow(nameof(MapController.GetPendingCheckpointChangeRequests))]
    [DataRow(nameof(MapController.ReviewCheckpointChangeRequest))]
    [DataRow(nameof(MapController.GetCheckpointChangeRequestImage))]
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

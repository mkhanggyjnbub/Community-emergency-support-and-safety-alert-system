using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SosDispatchServiceTests
{
    [TestMethod]
    [DataRow(0, 0.8, 1.0)]
    [DataRow(14, 0.8, 1.0)]
    [DataRow(15, 0.8, 3.0)]
    [DataRow(29, 0.8, 3.0)]
    [DataRow(30, 0.8, 5.0)]
    [DataRow(59, 0.8, 5.0)]
    [DataRow(60, 0.8, 10.0)]
    public void ResolveRadiusKm_UsesConfiguredTimeline(
        int elapsedSeconds, double candidateDistanceKm, double expectedRadiusKm)
    {
        var radius = SosDispatchService.ResolveRadiusKm(
            TimeSpan.FromSeconds(elapsedSeconds), [candidateDistanceKm]);

        Assert.AreEqual(expectedRadiusKm, radius);
    }

    [TestMethod]
    [DataRow(0, 2.0, 3.0)]
    [DataRow(0, 4.0, 5.0)]
    [DataRow(0, 8.0, 10.0)]
    public void ResolveRadiusKm_WhenCurrentRadiusIsEmpty_ExpandsImmediately(
        int elapsedSeconds, double nearestDistanceKm, double expectedRadiusKm)
    {
        var radius = SosDispatchService.ResolveRadiusKm(
            TimeSpan.FromSeconds(elapsedSeconds), [nearestDistanceKm]);

        Assert.AreEqual(expectedRadiusKm, radius);
    }

    [TestMethod]
    public void ResolveRadiusKm_WhenNoSupporterExists_ReachesMaximumRadius()
    {
        var radius = SosDispatchService.ResolveRadiusKm(TimeSpan.Zero, []);

        Assert.AreEqual(10.0, radius);
    }
}

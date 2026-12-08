using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.API.Controllers;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class SupporterPerformanceRestoreEndpointTests
{
    [TestMethod]
    [TestCategory("UT188-01")]
    public void UT188_01_SupporterPerformanceController_RestoreManagementEndpointsUseExpectedRoutesAndReviewerRoles_RestoreManagementEndpointsUseExpectedRoutesAndReviewerRoles()
    {
        AssertEndpoint<HttpGetAttribute>(
            nameof(SupporterPerformanceController.GetRestoreRequests),
            "restore-requests");
        AssertEndpoint<HttpGetAttribute>(
            nameof(SupporterPerformanceController.GetRestoreRequestById),
            "restore-requests/{restoreRequestId:guid}");
        AssertEndpoint<HttpPostAttribute>(
            nameof(SupporterPerformanceController.ReviewRestoreRequest),
            "restore-requests/{restoreRequestId:guid}/review");
    }

    private static void AssertEndpoint<TAttribute>(string methodName, string expectedTemplate)
        where TAttribute : HttpMethodAttribute
    {
        var method = typeof(SupporterPerformanceController).GetMethod(methodName);
        Assert.IsNotNull(method);
        var route = method.GetCustomAttributes(typeof(TAttribute), inherit: true)
            .Cast<TAttribute>()
            .Single();
        Assert.AreEqual(expectedTemplate, route.Template);
        var authorize = method.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>()
            .Single();
        Assert.AreEqual("Administrator,Dispatcher,MapModerator", authorize.Roles);
    }
}

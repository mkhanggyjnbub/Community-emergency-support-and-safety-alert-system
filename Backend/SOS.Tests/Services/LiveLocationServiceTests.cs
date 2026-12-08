using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.SafetyCircles;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class LiveLocationServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    [TestCategory("UT083-06")]
    public async Task UT083_06_StartAsync_DeviceStatusFiltersInvalidBatteryNetworkAndSpeedValues_DeviceStatusFiltersInvalidBatteryNetworkAndSpeedValues()
    {
        var context = Context();
        var result = await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now, double.NaN,
                new LiveDeviceStatus(Now, 150, "invalid")));

        Assert.IsNull(result.Speed);
        Assert.IsNull(result.Device!.BatteryPercentage);
        Assert.IsNull(result.Device.NetworkType);
        Assert.IsNull(context.Store.Get(context.UserId, Now)!.Sample.Device!.NetworkType);
    }

    [TestMethod]
    [TestCategory("UT083-07")]
    public async Task UT083_07_StartAsync_DeviceStatusPreservesBatteryAndNetworkAndClearsMissingUpdates_DeviceStatusPreservesBatteryAndNetworkAndClearsMissingUpdates()
    {
        var context = Context();
        var result = await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now, 3,
                new LiveDeviceStatus(Now, 65, "wifi")));
        var device = result.Device!;
        Assert.AreEqual(65, device.BatteryPercentage);
        Assert.AreEqual("wifi", device.NetworkType);
        Assert.AreEqual(3d, result.Speed);
        var publishedDevice = context.Publisher.LastLocation?.Device;
        Assert.AreEqual(device, publishedDevice);
        CollectionAssert.AreEquivalent(
            new[] { "capturedAt", "batteryPercentage", "networkType" },
            JsonSerializer.SerializeToElement(
                    publishedDevice!,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web))
                .EnumerateObject()
                .Select(property => property.Name)
                .ToArray());

        var updated = await context.Service.UpdateAsync(context.UserId,
            new UpdateLiveLocationRequest(10.77, 106.70, 5, Now));
        Assert.IsNull(updated.Device);
        Assert.IsNull(context.Store.Get(context.UserId, Now)!.Sample.Device);
    }

    [TestMethod]
    [TestCategory("UT239-02")]
    public async Task UT239_02_GetCurrentAsync_DeviceStatusDoesNotExposeStaleDeviceSnapshot_DeviceStatusDoesNotExposeStaleDeviceSnapshot()
    {
        var clock = new TestTimeProvider(Now);
        var context = Context(clock);
        var started = await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now, null,
                new LiveDeviceStatus(Now, 65, "mobile")));
        Assert.AreEqual("mobile", started.Device!.NetworkType);

        clock.UtcNow = Now.AddSeconds(31);
        var visible = await context.Service.GetCurrentAsync(context.Circle.OwnerUserId, context.Circle.CircleId);
        Assert.IsFalse(visible.Single().IsLive);
        Assert.IsNull(visible.Single().Device);
    }

    [TestMethod]
    [TestCategory("UT239-03")]
    public async Task UT239_03_GetCurrentAsync_DeviceStatusIsInaccessibleToOutsidersAndAfterConsentRevocationOrStop_DeviceStatusIsInaccessibleToOutsidersAndAfterConsentRevocationOrStop()
    {
        var context = Context();
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now, null,
                new LiveDeviceStatus(Now, 65, "wifi")));
        Assert.AreEqual(0, (await context.Service.GetCurrentAsync(Guid.NewGuid(), context.Circle.CircleId)).Count);
        Assert.AreEqual(1, (await context.Service.GetCurrentAsync(context.Circle.OwnerUserId, context.Circle.CircleId)).Count);

        await context.Service.UpdateConsentAsync(context.UserId, context.Circle.CircleId, false);
        Assert.AreEqual(0, (await context.Service.GetCurrentAsync(context.Circle.OwnerUserId, context.Circle.CircleId)).Count);
        await context.Service.StopAsync(context.UserId);
        Assert.AreEqual(0, (await context.Service.GetCurrentAsync(context.UserId, null)).Count);
    }

    [TestMethod]
    [TestCategory("UT200-01")]
    public void UT200_01_LiveDeviceStatus_DeviceStatusContractContainsOnlySupportedProperties_DeviceStatusContractContainsOnlySupportedProperties()
    {
        var properties = typeof(LiveDeviceStatus).GetProperties()
            .Select(property => property.Name)
            .ToArray();

        CollectionAssert.AreEquivalent(
            new[] { "CapturedAt", "BatteryPercentage", "NetworkType" },
            properties);

        var json = JsonSerializer.SerializeToElement(
            new LiveDeviceStatus(Now, 80, "wifi"),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        CollectionAssert.AreEquivalent(
            new[] { "capturedAt", "batteryPercentage", "networkType" },
            json.EnumerateObject().Select(property => property.Name).ToArray());
    }

    [TestMethod]
    [TestCategory("UT083-08")]
    public async Task UT083_08_StartAsync_RealtimeLocationExcludesPendingRecipients_RealtimeLocationExcludesPendingRecipients()
    {
        var context = Context();
        var pendingUser = Guid.NewGuid();
        context.Circle.SafetyCircleMembers.Add(new SafetyCircleMember
        {
            MemberUserId = pendingUser, Status = "invited"
        });
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now));
        Assert.IsFalse(context.Publisher.LocationRecipients.Contains(pendingUser));
        Assert.IsTrue(context.Publisher.LocationRecipients.Contains(context.Circle.OwnerUserId));
    }

    [TestMethod]
    [TestCategory("UT083-01")]
    public async Task UT083_01_StartAsync_WithValidDuration_StoresAndPublishesLocation()
    {
        // Mục đích: xác minh ShareLiveLocation với điều kiện thời lượng 15 phút hợp lệ.
        // Arrange: thời lượng 15 phút hợp lệ. Act: bắt đầu chia sẻ. Assert: lưu vị trí và phát thông báo bắt đầu.
        var context = Context();

        var result = await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now));

        Assert.AreEqual(Now.AddMinutes(15), result.ExpiresAt);
        Assert.IsTrue(result.IsLive);
        Assert.IsNotNull(context.Store.Get(context.UserId, Now));
        Assert.AreEqual("LocationSharingStarted", context.Publisher.LastEventName);
    }

    // Mục đích: xem vị trí thành viên Circle với tên riêng và avatar được phép hiển thị.
    [TestMethod]
    [TestCategory("UT239-01")]
    public async Task UT239_01_GetCurrentAsync_AcceptedMember_ShowsCircleNameAndAvatar()
    {
        // Arrange: thành viên đồng ý chia sẻ, có tên gợi nhớ và avatar.
        var context = Context();
        context.Repository.Member!.EvocativeName = "My trusted friend";
        context.Repository.Member.MemberUser.AvatarUrl = "https://cdn.example/member.png";
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now));

        // Act: chủ Circle xem vị trí thành viên.
        var result = await context.Service.GetCurrentAsync(
            context.Circle.OwnerUserId, context.Circle.CircleId);

        // Assert: chỉ trả một vị trí với tên và avatar tương ứng Circle.
        Assert.HasCount(1, result);
        Assert.AreEqual("My trusted friend", result[0].DisplayName);
        Assert.AreEqual("https://cdn.example/member.png", result[0].AvatarUrl);
    }

    // Mục đích: dừng phiên chia sẻ vị trí và thông báo cho thành viên được phép xem.
    [TestMethod]
    [TestCategory("UT240-01")]
    public async Task UT240_01_StopAsync_ActiveSession_RemovesAndPublishesStopped()
    {
        // Arrange: người dùng đã bắt đầu phiên chia sẻ cho Circle hợp lệ.
        var context = Context();
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now));

        // Act: người dùng dừng chia sẻ.
        await context.Service.StopAsync(context.UserId);

        // Assert: vị trí bị xóa, hai Circle hợp lệ nhận sự kiện dừng và không còn vị trí để xem.
        Assert.IsNull(context.Store.Get(context.UserId, Now));
        Assert.AreEqual(2, context.Publisher.StoppedPublishCount);
        CollectionAssert.Contains(context.Publisher.StoppedRecipients.ToArray(), context.Circle.OwnerUserId);
        Assert.IsEmpty(await context.Service.GetCurrentAsync(context.Circle.OwnerUserId, context.Circle.CircleId));
    }

    // Mục đích: dừng lại khi phiên đã kết thúc không phát thông báo trùng.
    [TestMethod]
    [TestCategory("UT240-02")]
    public async Task UT240_02_StopAsync_InactiveSession_DoesNotPublishAgain()
    {
        // Arrange: không có phiên vị trí hoạt động.
        var context = Context();

        // Act: gọi dừng chia sẻ hai lần.
        await context.Service.StopAsync(context.UserId);
        await context.Service.StopAsync(context.UserId);

        // Assert: không phát sự kiện dừng và không còn vị trí.
        Assert.AreEqual(0, context.Publisher.StoppedPublishCount);
        Assert.IsNull(context.Store.Get(context.UserId, Now));
    }

    [TestMethod]
    [TestCategory("UT083-02")]
    public async Task UT083_02_StartAsync_WithInvalidDuration_RejectsWithoutStoringLocation()
    {
        // Mục đích: xác minh ShareLiveLocation với điều kiện thời lượng 30 phút không hỗ trợ.
        // Arrange: thời lượng 30 phút không hỗ trợ. Act: bắt đầu chia sẻ. Assert: báo lỗi, không lưu hay phát vị trí.
        var context = Context();

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            context.Service.StartAsync(context.UserId,
                new StartLiveLocationRequest("30m", 10.77, 106.70, 5, Now)));

        Assert.AreEqual("Choose a valid sharing duration. (Parameter 'request')", exception.Message);
        Assert.IsNull(context.Store.Get(context.UserId, Now));
        Assert.AreEqual(0, context.Publisher.LocationPublishCount);
    }

    [TestMethod]
    [TestCategory("UT083-03")]
    public async Task UT083_03_StartAsync_WithSampleExactlyTwoMinutesOld_AcceptsBoundarySample()
    {
        // Mục đích: xác minh ShareLiveLocation với điều kiện mẫu vị trí đúng hai phút tuổi.
        // Arrange: mẫu vị trí đúng hai phút tuổi. Act: bắt đầu chia sẻ. Assert: chấp nhận mẫu ở biên và không xem là vị trí trực tiếp.
        var context = Context();

        var result = await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("untilStopped", 10.77, 106.70, 5, Now.AddMinutes(-2)));

        Assert.IsNull(result.ExpiresAt);
        Assert.AreEqual(Now.AddMinutes(-2), result.CapturedAt);
        Assert.IsFalse(result.IsLive);
    }

    [TestMethod]
    [TestCategory("UT083-04")]
    public async Task UT083_04_StartAsync_WithSampleAtMaximumFutureSkew_AcceptsBoundarySample()
    {
        // Mục đích: xác minh ShareLiveLocation với điều kiện mẫu vị trí ở giới hạn tương lai năm giây.
        // Arrange: mẫu vị trí ở giới hạn tương lai năm giây. Act: bắt đầu chia sẻ. Assert: lưu và phát vị trí.
        var context = Context();

        var result = await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now.AddSeconds(5)));

        Assert.AreEqual(Now.AddSeconds(5), result.CapturedAt);
        Assert.IsNotNull(context.Store.Get(context.UserId, Now));
        Assert.AreEqual("LocationSharingStarted", context.Publisher.LastEventName);
    }

    [TestMethod]
    [TestCategory("UT083-05")]
    public async Task UT083_05_StartAsync_WithSampleOlderThanTwoMinutes_RejectsBeforeStoreOrPublish()
    {
        // Mục đích: xác minh ShareLiveLocation với điều kiện mẫu vị trí quá hai phút một tick.
        // Arrange: mẫu vị trí quá hai phút một tick. Act: bắt đầu chia sẻ. Assert: từ chối trước khi lưu hoặc phát.
        var context = Context();

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            context.Service.StartAsync(context.UserId,
                new StartLiveLocationRequest(
                    "15m", 10.77, 106.70, 5, Now.AddMinutes(-2).AddTicks(-1))));

        Assert.AreEqual("Enter a valid, recent location sample.", exception.Message);
        Assert.IsNull(context.Store.Get(context.UserId, Now));
        Assert.AreEqual(0, context.Publisher.LocationPublishCount);
    }

    [TestMethod]
    [TestCategory("UT084-01")]
    public async Task UT084_01_UpdateAsync_WithActiveSharing_UpdatesAndPublishesSample()
    {
        // Mục đích: xác minh ShareLiveLocation với điều kiện phiên chia sẻ còn hoạt động.
        // Arrange: phiên chia sẻ còn hoạt động. Act: cập nhật vị trí. Assert: lưu mẫu mới và phát sự kiện.
        var context = Context();
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("1h", 10.77, 106.70, 5, Now.AddSeconds(-1)));

        var result = await context.Service.UpdateAsync(context.UserId,
            new UpdateLiveLocationRequest(10.78, 106.71, 3, Now));

        Assert.AreEqual(10.78, result.Latitude, 0.000001);
        Assert.AreEqual("LocationUpdated", context.Publisher.LastEventName);
        Assert.AreEqual(Now, context.Store.Get(context.UserId, Now)!.Sample.CapturedAt);
    }

    [TestMethod]
    [TestCategory("UT084-02")]
    public async Task UT084_02_UpdateAsync_WhenSharingIsInactive_ThrowsWithoutPublishing()
    {
        // Mục đích: xác minh ShareLiveLocation với điều kiện không có phiên chia sẻ.
        // Arrange: không có phiên chia sẻ. Act: cập nhật vị trí. Assert: báo lỗi và không phát vị trí.
        var context = Context();

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            context.Service.UpdateAsync(context.UserId,
                new UpdateLiveLocationRequest(10.77, 106.70, 5, Now)));

        Assert.AreEqual("Live location sharing is no longer active.", exception.Message);
        Assert.AreEqual(0, context.Publisher.LocationPublishCount);
    }

    [TestMethod]
    [TestCategory("UT084-03")]
    public async Task UT084_03_UpdateAsync_WithSampleExactlyTwoMinutesOld_AcceptsBoundarySample()
    {
        // Mục đích: xác minh ShareLiveLocation với điều kiện mẫu cập nhật đúng hai phút tuổi.
        // Arrange: mẫu cập nhật đúng hai phút tuổi. Act: cập nhật vị trí. Assert: chấp nhận mẫu ở biên.
        var context = Context();
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("1h", 10.77, 106.70, 5, Now.AddMinutes(-2)));

        var result = await context.Service.UpdateAsync(context.UserId,
            new UpdateLiveLocationRequest(10.78, 106.71, 3, Now.AddMinutes(-2)));

        Assert.AreEqual(Now.AddMinutes(-2), result.CapturedAt);
        Assert.IsFalse(result.IsLive);
    }

    [TestMethod]
    [TestCategory("UT084-04")]
    public async Task UT084_04_UpdateAsync_WithOlderSample_RetainsLatestStateWithoutPublishingUpdate()
    {
        // Mục đích: xác minh ShareLiveLocation với điều kiện mẫu cập nhật cũ hơn mẫu đã lưu.
        // Arrange: mẫu cập nhật cũ hơn mẫu đã lưu. Act: cập nhật vị trí. Assert: giữ mẫu mới nhất và không phát cập nhật.
        var context = Context();
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("1h", 10.77, 106.70, 5, Now));
        var publishesBeforeUpdate = context.Publisher.LocationPublishCount;

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            context.Service.UpdateAsync(context.UserId,
                new UpdateLiveLocationRequest(10.78, 106.71, 3, Now.AddSeconds(-1))));

        Assert.AreEqual(
            "Live location sharing expired or the sample is older than the latest update.",
            exception.Message);
        Assert.AreEqual(Now, context.Store.Get(context.UserId, Now)!.Sample.CapturedAt);
        Assert.AreEqual(publishesBeforeUpdate, context.Publisher.LocationPublishCount);
    }

    [TestMethod]
    [TestCategory("UT084-05")]
    public async Task UT084_05_UpdateAsync_WhenEligibleCirclesDoNotContainOwnCircle_UpdatesThenThrows()
    {
        // Mục đích: xác minh ShareLiveLocation với điều kiện danh sách Circle hợp lệ thiếu Circle của người chia sẻ.
        // Arrange: danh sách Circle hợp lệ thiếu Circle của người chia sẻ. Act: cập nhật vị trí. Assert: báo thiếu Circle sau khi lưu và phát cho Circle đủ điều kiện.
        var context = Context(includeOwnCircleInEligible: false);
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("1h", 10.77, 106.70, 5, Now.AddSeconds(-1)));

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            context.Service.UpdateAsync(context.UserId,
                new UpdateLiveLocationRequest(10.78, 106.71, 3, Now)));

        Assert.AreEqual(Now, context.Store.Get(context.UserId, Now)!.Sample.CapturedAt);
        Assert.AreEqual("LocationUpdated", context.Publisher.LastEventName);
    }

    [TestMethod]
    [TestCategory("UT085-01")]
    public async Task UT085_01_GetStatusAsync_WithActiveSharing_ReturnsStoredTimestamps()
    {
        // Mục đích: xác minh ViewLiveLocationStatus với điều kiện phiên chia sẻ đang hoạt động.
        // Arrange: phiên chia sẻ đang hoạt động. Act: xem trạng thái. Assert: trả thời gian bắt đầu, hết hạn và mẫu cuối.
        var context = Context();
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now));

        var result = await context.Service.GetStatusAsync(context.UserId);

        Assert.IsTrue(result.Active);
        Assert.AreEqual(Now, result.StartedAt);
        Assert.AreEqual(Now.AddMinutes(15), result.ExpiresAt);
        Assert.AreEqual(Now, result.LastCapturedAt);
    }

    [TestMethod]
    [TestCategory("UT085-02")]
    public async Task UT085_02_GetStatusAsync_WithoutSharing_ReturnsInactiveStatus()
    {
        // Mục đích: xác minh ViewLiveLocationStatus với điều kiện chưa có phiên chia sẻ.
        // Arrange: chưa có phiên chia sẻ. Act: xem trạng thái. Assert: trả không hoạt động và thời gian rỗng.
        var context = Context();

        var result = await context.Service.GetStatusAsync(context.UserId);

        Assert.IsFalse(result.Active);
        Assert.IsNull(result.StartedAt);
        Assert.IsNull(result.ExpiresAt);
        Assert.IsNull(result.LastCapturedAt);
    }

    [TestMethod]
    [TestCategory("UT085-03")]
    public async Task UT085_03_GetStatusAsync_AtExactExpiryBoundary_ReturnsInactiveStatus()
    {
        // Mục đích: xác minh ViewLiveLocationStatus với điều kiện đúng mốc hết hạn.
        // Arrange: đúng mốc hết hạn. Act: xem trạng thái. Assert: trả không hoạt động và xóa state hết hạn.
        var clock = new TestTimeProvider(Now);
        var context = Context(clock);
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, Now));
        clock.UtcNow = Now.AddMinutes(15);

        var result = await context.Service.GetStatusAsync(context.UserId);

        Assert.IsFalse(result.Active);
        Assert.IsNull(context.Store.Get(context.UserId, clock.UtcNow));
    }

    [TestMethod]
    [TestCategory("UT085-04")]
    public async Task UT085_04_GetStatusAsync_WithEmptyUserId_RejectsBeforeStoreLookup()
    {
        // Mục đích: xác minh ViewLiveLocationStatus với điều kiện ID người dùng rỗng.
        // Arrange: ID người dùng rỗng. Act: xem trạng thái. Assert: từ chối trước khi đọc store.
        var context = Context();
        var lookupsBeforeCall = context.Store.GetCount;

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            context.Service.GetStatusAsync(Guid.Empty));

        Assert.AreEqual(lookupsBeforeCall, context.Store.GetCount);
    }

    [TestMethod]
    [TestCategory("UT086-01")]
    public async Task UT086_01_UpdateConsentAsync_ForAcceptedMember_SavesAndPublishesActiveLocation()
    {
        // Mục đích: xác minh ManageLocationConsent với điều kiện thành viên accepted chưa đồng ý chia sẻ.
        // Arrange: thành viên accepted chưa đồng ý chia sẻ. Act: bật đồng ý. Assert: lưu đồng ý và phát vị trí hoạt động.
        var context = Context(memberConsent: false);
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("1h", 10.77, 106.70, 5, Now));

        var result = await context.Service.UpdateConsentAsync(
            context.UserId, context.Circle.CircleId, true);

        Assert.IsTrue(result.LocationSharingConsent);
        Assert.IsTrue(context.Repository.Member!.LocationSharingConsent);
        Assert.AreEqual(Now.UtcDateTime, context.Repository.Member.UpdatedAt);
        Assert.AreEqual(1, context.Repository.SaveCount);
        Assert.AreEqual("LocationSharingStarted", context.Publisher.LastEventName);
    }

    [TestMethod]
    [TestCategory("UT086-02")]
    public async Task UT086_02_UpdateConsentAsync_WhenMembershipIsNotAccepted_ThrowsWithoutSaving()
    {
        // Mục đích: xác minh ManageLocationConsent với điều kiện thành viên mới invited.
        // Arrange: thành viên mới invited. Act: bật đồng ý. Assert: từ chối và không lưu.
        var context = Context(memberStatus: "invited");

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            context.Service.UpdateConsentAsync(context.UserId, context.Circle.CircleId, true));

        Assert.AreEqual(0, context.Repository.SaveCount);
        Assert.AreEqual(0, context.Publisher.LocationPublishCount);
    }

    [TestMethod]
    [TestCategory("UT086-03")]
    public async Task UT086_03_UpdateConsentAsync_WhenConsentIsUnchanged_ReturnsWithoutSaving()
    {
        // Mục đích: xác minh ManageLocationConsent với điều kiện trạng thái đồng ý không đổi.
        // Arrange: trạng thái đồng ý không đổi. Act: bật đồng ý lần nữa. Assert: không lưu hay phát lại.
        var context = Context(memberConsent: true);

        var result = await context.Service.UpdateConsentAsync(
            context.UserId, context.Circle.CircleId, true);

        Assert.IsTrue(result.LocationSharingConsent);
        Assert.AreEqual(0, context.Repository.SaveCount);
        Assert.AreEqual(0, context.Publisher.LocationPublishCount);
    }

    [TestMethod]
    [TestCategory("UT086-04")]
    public async Task UT086_04_UpdateConsentAsync_DisablingActiveSharing_SavesAndPublishesStoppedWithoutRemovingState()
    {
        // Mục đích: xác minh ManageLocationConsent với điều kiện phiên đang hoạt động.
        // Arrange: phiên đang hoạt động. Act: tắt đồng ý trong Circle. Assert: thông báo dừng cho Circle, giữ state phiên gốc.
        var context = Context(memberConsent: true);
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("1h", 10.77, 106.70, 5, Now));

        var result = await context.Service.UpdateConsentAsync(
            context.UserId, context.Circle.CircleId, false);

        Assert.IsFalse(result.LocationSharingConsent);
        Assert.IsFalse(context.Repository.Member!.LocationSharingConsent);
        Assert.AreEqual(Now.UtcDateTime, context.Repository.Member.UpdatedAt);
        Assert.AreEqual(1, context.Repository.SaveCount);
        Assert.AreEqual(1, context.Publisher.StoppedPublishCount);
        CollectionAssert.AreEquivalent(
            new[] { context.UserId, context.Circle.OwnerUserId },
            context.Publisher.LastStoppedRecipients.ToArray());
        Assert.IsNotNull(context.Store.Get(context.UserId, Now));
    }

    [TestMethod]
    [TestCategory("UT086-05")]
    public async Task UT086_05_UpdateConsentAsync_AtExactSharingExpiry_SavesWithoutPublishingStartedLocation()
    {
        // Mục đích: xác minh ManageLocationConsent với điều kiện phiên vừa hết hạn.
        // Arrange: phiên vừa hết hạn. Act: bật đồng ý. Assert: lưu đồng ý nhưng không phát vị trí đã hết hạn.
        var start = Now.AddMinutes(-15);
        var clock = new TestTimeProvider(start);
        var context = Context(clock, memberConsent: false);
        await context.Service.StartAsync(context.UserId,
            new StartLiveLocationRequest("15m", 10.77, 106.70, 5, start));
        var publishesBeforeConsent = context.Publisher.LocationPublishCount;
        clock.UtcNow = Now;

        var result = await context.Service.UpdateConsentAsync(
            context.UserId, context.Circle.CircleId, true);

        Assert.IsTrue(result.LocationSharingConsent);
        Assert.AreEqual(1, context.Repository.SaveCount);
        Assert.AreEqual(publishesBeforeConsent, context.Publisher.LocationPublishCount);
        Assert.IsNull(context.Store.Get(context.UserId, Now));
    }

    private static TestContextData Context(TestTimeProvider? clock = null,
        string memberStatus = "accepted", bool memberConsent = true,
        bool includeOwnCircleInEligible = true)
    {
        var userId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var circle = new SafetyCircle
        {
            CircleId = Guid.NewGuid(), OwnerUserId = ownerId, CircleName = "Family",
            OwnerUser = new AppUser { AppUserId = ownerId, FullName = "Owner" }
        };
        var member = new SafetyCircleMember
        {
            CircleMemberId = Guid.NewGuid(), CircleId = circle.CircleId,
            MemberUserId = userId, Status = memberStatus,
            LocationSharingConsent = memberConsent, Circle = circle,
            MemberUser = new AppUser { AppUserId = userId, FullName = "Member" }
        };
        circle.SafetyCircleMembers.Add(member);
        var ownCircle = new SafetyCircle
        {
            CircleId = Guid.NewGuid(),
            OwnerUserId = userId,
            CircleName = "Own circle",
            OwnerUser = member.MemberUser
        };
        var repository = new CircleRepositoryStub(
            circle, ownCircle, member, includeOwnCircleInEligible);
        var store = new TrackingLiveLocationStore();
        var publisher = new PublisherStub();
        var time = clock ?? new TestTimeProvider(Now);
        return new TestContextData(userId, circle, repository, store, publisher,
            new LiveLocationService(repository, store, publisher, time));
    }

    private sealed record TestContextData(Guid UserId, SafetyCircle Circle,
        CircleRepositoryStub Repository, TrackingLiveLocationStore Store,
        PublisherStub Publisher, LiveLocationService Service);

    private sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    private sealed class PublisherStub : ILiveLocationRealtimePublisher
    {
        public HashSet<Guid> LocationRecipients { get; } = [];
        public string? LastEventName { get; private set; }
        public LiveLocationResponse? LastLocation { get; private set; }
        public int LocationPublishCount { get; private set; }
        public int StoppedPublishCount { get; private set; }
        public HashSet<Guid> StoppedRecipients { get; } = [];
        public IReadOnlyCollection<Guid> LastStoppedRecipients { get; private set; } = [];

        public Task PublishLocationAsync(string eventName, IReadOnlyCollection<Guid> recipients,
            LiveLocationResponse location, CancellationToken cancellationToken)
        {
            LastEventName = eventName;
            LastLocation = location;
            LocationRecipients.UnionWith(recipients);
            LocationPublishCount++;
            return Task.CompletedTask;
        }

        public Task PublishStoppedAsync(IReadOnlyCollection<Guid> recipients,
            LiveLocationStoppedResponse stopped, CancellationToken cancellationToken)
        {
            StoppedPublishCount++;
            LastStoppedRecipients = recipients;
            StoppedRecipients.UnionWith(recipients);
            return Task.CompletedTask;
        }

        public Task PublishAccessRevokedAsync(Guid userId, Guid circleId,
            CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class TrackingLiveLocationStore : ILiveLocationStore
    {
        private readonly InMemoryLiveLocationStore _inner = new();
        public int GetCount { get; private set; }

        public LiveLocationStateData? Get(Guid userId, DateTimeOffset now)
        {
            GetCount++;
            return _inner.Get(userId, now);
        }

        public IReadOnlyList<LiveLocationStateData> GetAll(DateTimeOffset now) =>
            _inner.GetAll(now);

        public void Set(LiveLocationStateData state) => _inner.Set(state);

        public bool TryUpdate(Guid userId, LiveLocationSampleData sample,
            DateTimeOffset now, out LiveLocationStateData? updated) =>
            _inner.TryUpdate(userId, sample, now, out updated);

        public bool Remove(Guid userId) => _inner.Remove(userId);
    }

    private sealed class CircleRepositoryStub(
        SafetyCircle circle,
        SafetyCircle ownCircle,
        SafetyCircleMember member,
        bool includeOwnCircleInEligible)
        : ISafetyCircleRepository
    {
        public SafetyCircleMember? Member => member;
        public int SaveCount { get; private set; }

        public Task<SafetyCircle?> GetOverviewByOwnerAsync(Guid ownerUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<SafetyCircle?>(
                circle.OwnerUserId == ownerUserId
                    ? circle
                    : includeOwnCircleInEligible && ownCircle.OwnerUserId == ownerUserId
                        ? ownCircle
                        : null);

        public Task<SafetyCircle?> GetOrCreateOverviewByOwnerAsync(Guid ownerUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<SafetyCircle?>(
                ownCircle.OwnerUserId == ownerUserId ? ownCircle : null);

        public Task<IReadOnlyList<SafetyCircleMember>> GetMembershipsByUserAsync(Guid memberUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SafetyCircleMember>>(
                member.MemberUserId == memberUserId ? [member] : []);

        public Task<SafetyCircle?> GetCircleWithParticipantsAsync(Guid circleId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<SafetyCircle?>(
                circle.CircleId == circleId
                    ? circle
                    : ownCircle.CircleId == circleId ? ownCircle : null);

        public Task<SafetyCircleMember?> GetMemberByCircleAndUserAsync(Guid circleId, Guid memberUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<SafetyCircleMember?>(member.CircleId == circleId && member.MemberUserId == memberUserId
                ? member : null);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }

        public Task<(IReadOnlyList<SafetyCircleMember> Items, int TotalCount)> GetPageAsync(
            Expression<Func<SafetyCircleMember, bool>> predicate,
            Expression<Func<SafetyCircleMember, object>> orderBy, int page, int pageSize,
            CancellationToken cancellationToken = default,
            params Expression<Func<SafetyCircleMember, object>>[] includes) => throw new NotSupportedException();
        public Task<IReadOnlyList<SafetyCircleMember>> GetMembersByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SafetyCircleMember>>([]);
        public Task<IReadOnlySet<Guid>> GetAcceptedParticipantUserIdsAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>());
        public Task<SafetyCircleMember?> GetMemberAsync(Guid ownerUserId, Guid memberId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<AppUser?> GetActiveUserByConnectionCodeAsync(string connectionCode, CancellationToken cancellationToken = default) => Task.FromResult<AppUser?>(null);
        public Task<ISafetyCircleJoinTransaction?> BeginJoinRequestAsync(Guid circleId, CancellationToken cancellationToken = default) => Task.FromResult<ISafetyCircleJoinTransaction?>(null);
        public Task SaveJoinRequestAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<SafetyCircleMember?> GetPendingRequestAsync(Guid ownerUserId, Guid memberId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<SafetyCircleMember?> GetByIdAsync(object[] keyValues, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<IReadOnlyList<SafetyCircleMember>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SafetyCircleMember>>([]);
        public Task<SafetyCircleMember?> FirstOrDefaultAsync(Expression<Func<SafetyCircleMember, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<bool> ExistsAsync(Expression<Func<SafetyCircleMember, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<int> CountAsync(Expression<Func<SafetyCircleMember, bool>>? predicate = null, CancellationToken cancellationToken = default) => Task.FromResult(0);
        public Task AddAsync(SafetyCircleMember entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AddRangeAsync(IEnumerable<SafetyCircleMember> entities, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(SafetyCircleMember entity) { }
        public void Delete(SafetyCircleMember entity) { }
        public void DeleteRange(IEnumerable<SafetyCircleMember> entities) { }
    }
}

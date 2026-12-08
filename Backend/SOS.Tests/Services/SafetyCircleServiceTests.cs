using System.Linq.Expressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.DTOs.Notifications;
using Moq;
using SOS.BLL.Policies.Credibility;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SafetyCircleServiceTests
{
    // Mục đích: chủ Circle xóa thành viên accepted và thu hồi quyền đồng ý chia sẻ cũ.
    [TestMethod]
    [TestCategory("UT312-01")]
    public async Task UT312_01_DeleteMemberAsync_OwnAcceptedMember_RemovesAndRevokesConsent()
    {
        // Arrange: thành viên accepted có đồng ý chia sẻ, dịch vụ thông báo kiểm tra thứ tự lưu.
        var repository = new CircleRepositoryStub();
        repository.Member = NewMember(repository, "accepted");
        repository.Member.LocationSharingConsent = true;
        var notifications = new NotificationStub { OnPublish = () => Assert.IsTrue(repository.Saved) };
        var service = CreateService(repository, notifications);

        // Act: chủ Circle xóa thành viên.
        await service.DeleteMemberAsync(repository.OwnerId, repository.Member.CircleMemberId);

        // Assert: quan hệ bị removed, đồng ý vị trí bị thu hồi, thông báo gửi sau lưu.
        Assert.AreEqual("removed", repository.Member.Status);
        Assert.IsFalse(repository.Member.LocationSharingConsent);
        Assert.IsTrue(repository.Saved);
        CollectionAssert.AreEqual(new[] { repository.MemberId }, notifications.PublishedRecipientIds);
        Assert.IsEmpty(await service.GetMembersAsync(repository.OwnerId));
    }

    // Mục đích: người không sở hữu Circle không thể xóa thành viên của Circle khác.
    [TestMethod]
    [TestCategory("UT312-02")]
    public async Task UT312_02_DeleteMemberAsync_ForeignOwner_RejectsWithoutMutation()
    {
        // Arrange: thành viên accepted thuộc Circle của một người chủ khác.
        var repository = new CircleRepositoryStub();
        repository.Member = NewMember(repository, "accepted");
        var notifications = new NotificationStub();
        var service = CreateService(repository, notifications);

        // Act và Assert: người ngoài bị từ chối, quan hệ và thông báo không thay đổi.
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.DeleteMemberAsync(Guid.NewGuid(), repository.Member.CircleMemberId));
        Assert.AreEqual("accepted", repository.Member.Status);
        Assert.IsFalse(repository.Saved);
        Assert.AreEqual(0, notifications.PublishCount);
    }

    [TestMethod]
    [TestCategory("UT314-01")]
    public async Task UT314_01_GetMembersAsyncGetMembershipsAsync_ReadOnlyPolicy_AllowsViewing()
    {
        // Mục đích: xác minh ViewCircleMembers_ReadOnlyPolicy_AllowsViewing khi quyền quản lý bị giới hạn.
        // Arrange: quyền quản lý bị giới hạn. Act: xem thành viên và thử sửa tên. Assert: xem được, sửa bị chặn.
        var repository = new CircleRepositoryStub();
        var access = new Mock<ICredibilityAccessService>();
        access.Setup(service => service.EnsureAllowedAsync(
                repository.OwnerId,
                CredibilityFeatureCodes.SafetyCircleManage,
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("read-only"));
        var service = new SafetyCircleService(repository, new NotificationStub(), credibilityAccess: access.Object);

        await service.GetMembersAsync(repository.OwnerId);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.UpdateEvocativeNameAsync(repository.OwnerId, Guid.NewGuid(), "Family"));

        access.Verify(item => item.EnsureAllowedAsync(
            repository.OwnerId,
            CredibilityFeatureCodes.SafetyCircleManage,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // BR-077: a nickname belongs to the owner's Circle relationship, not the member profile.
    [TestMethod]
    [TestCategory("BR077-01")]
    // Thiết kế nghiệm thu: UTD-03.03-01.
    [TestCategory("UT318-01")]
    public async Task UT318_01_UpdateEvocativeNameAsync_OwnerAndForeignActor_EnforcesOwnership()
    {
        // Mục đích: xác minh UpdateMemberDisplayName_OwnerAndForeignActor_EnforcesOwnership khi chủ Circle và người ngoài.
        // Arrange: chủ Circle và người ngoài. Act: đổi tên gợi nhớ. Assert: chủ đổi được mà tên hồ sơ gốc giữ nguyên, người ngoài bị từ chối.
        var repository = new CircleRepositoryStub();
        repository.Member = NewMember(repository, "accepted");
        var member = repository.Member;
        var profileName = member.MemberUser.FullName;
        var service = CreateService(repository);

        var result = await service.UpdateEvocativeNameAsync(
            repository.OwnerId, member.CircleMemberId, "  Mum  ");

        Assert.AreEqual("Mum", result.EvocativeName);
        Assert.AreEqual("Mum", member.EvocativeName);
        Assert.AreEqual(profileName, member.MemberUser.FullName);
        Assert.IsTrue(repository.Saved);
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.UpdateEvocativeNameAsync(Guid.NewGuid(), member.CircleMemberId, "Other"));
        Assert.AreEqual("Mum", member.EvocativeName);
    }

    // BR-078: the trimmed nickname accepts one through fifty characters only.
    [TestMethod]
    [TestCategory("BR078-01")]
    // Thiết kế nghiệm thu: UTD-03.03-02.
    [TestCategory("UT318-02")]
    public async Task UT318_02_UpdateEvocativeNameAsync_LengthBoundaries_EnforcesOneToFifty()
    {
        // Mục đích: xác minh UpdateMemberDisplayName_LengthBoundaries_EnforcesOneToFifty khi tên rỗng, 1, 50 và 51 ký tự.
        // Arrange: tên rỗng, 1, 50 và 51 ký tự. Act: đổi tên gợi nhớ. Assert: chỉ tên 1–50 ký tự sau trim hợp lệ.
        var repository = new CircleRepositoryStub();
        repository.Member = NewMember(repository, "accepted");
        var service = CreateService(repository);
        var memberId = repository.Member.CircleMemberId;

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.UpdateEvocativeNameAsync(repository.OwnerId, memberId, null));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.UpdateEvocativeNameAsync(repository.OwnerId, memberId, "   "));
        await service.UpdateEvocativeNameAsync(repository.OwnerId, memberId, " X ");
        Assert.AreEqual("X", repository.Member.EvocativeName);
        await service.UpdateEvocativeNameAsync(repository.OwnerId, memberId, new string('N', 50));
        Assert.AreEqual(50, repository.Member.EvocativeName!.Length);
        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.UpdateEvocativeNameAsync(repository.OwnerId, memberId, new string('N', 51)));
        Assert.AreEqual(50, repository.Member.EvocativeName.Length);
    }

    // BR-075: removed and declined relationships are excluded from Circle lists.
    [TestMethod]
    [TestCategory("BR075-01")]
    // Thiết kế nghiệm thu: UTD-03.02-01.
    [TestCategory("UT314-02")]
    public async Task UT314_02_GetMembersAsyncGetMembershipsAsync_MembershipStatuses_FiltersInactive()
    {
        // Mục đích: xác minh ViewCircleMembers_MembershipStatuses_FiltersInactive khi accepted, invited, removed và declined.
        // Arrange: accepted, invited, removed và declined. Act: xem danh sách Circle. Assert: chỉ accepted và invited xuất hiện.
        var repository = new CircleRepositoryStub();
        var service = CreateService(repository);

        foreach (var status in new[] { "accepted", "invited", "removed", "declined" })
        {
            repository.Member = NewMember(repository, status);
            var ownerMembers = await service.GetMembersAsync(repository.OwnerId);
            var userMemberships = await service.GetMembershipsAsync(repository.MemberId);
            var visible = status is "accepted" or "invited";
            Assert.AreEqual(visible ? 1 : 0, ownerMembers.Count);
            Assert.AreEqual(visible ? 1 : 0, userMemberships.Count);
        }
    }

    // BR-076: an invitation exposes the Circle summary but not accepted-member details.
    [TestMethod]
    [TestCategory("BR076-01")]
    // Thiết kế nghiệm thu: UTD-03.02-02.
    [TestCategory("UT314-03")]
    public async Task UT314_03_GetMembersAsyncGetMembershipsAsync_InvitedUser_HidesParticipantList()
    {
        // Mục đích: xác minh ViewCircleMembers_InvitedUser_HidesParticipantList khi thành viên invited rồi accepted.
        // Arrange: thành viên invited rồi accepted. Act: xem thông tin Circle. Assert: invited chỉ thấy tóm tắt, accepted thấy thành viên.
        var repository = new CircleRepositoryStub();
        repository.Member = NewMember(repository, "invited");
        repository.Member.Circle.SafetyCircleMembers.Add(repository.Member);
        var service = CreateService(repository);

        var invited = (await service.GetMembershipsAsync(repository.MemberId)).Single();
        Assert.AreEqual("Family", invited.CircleName);
        Assert.AreEqual("Owner", invited.OwnerName);
        Assert.HasCount(0, invited.Members);

        repository.Member.Status = "accepted";
        var accepted = (await service.GetMembershipsAsync(repository.MemberId)).Single();
        Assert.HasCount(1, accepted.Members);
        Assert.AreEqual(repository.MemberId, accepted.Members.Single().UserId);
    }

    [TestMethod]
    [TestCategory("UT028-09")]
    public async Task UT028_09_RequestToJoinAsync_ProfileCodePreviewAndJoinResolveTheSameAccount_ProfileCodePreviewAndJoinResolveTheSameAccount()
    {
        var repository = new CircleRepositoryStub();
        var service = CreateService(repository);

        var preview = await service.GetJoinPreviewAsync(repository.MemberId, " owner ");
        var joined = await service.RequestToJoinAsync(repository.MemberId, preview.ConnectionCode);

        Assert.AreEqual("OWNER", preview.ConnectionCode);
        Assert.AreEqual(preview.OwnerName, joined.OwnerName);
        Assert.AreEqual("invited", joined.Status);
    }

    [TestMethod]
    [TestCategory("UT313-01")]
    public async Task UT313_01_GetJoinPreviewAsync_ProfileCodePreviewRejectsOwnAndUnknownCodes_ProfileCodePreviewRejectsOwnAndUnknownCodes()
    {
        var repository = new CircleRepositoryStub();
        var service = CreateService(repository);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.GetJoinPreviewAsync(repository.OwnerId, "OWNER"));
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.GetJoinPreviewAsync(repository.MemberId, "UNKNOWN"));
    }

    [TestMethod]
    [TestCategory("UT027-01")]
    public async Task UT027_01_AddMemberByCodeAsync_ValidConnectionCode_CreatesMembershipWithoutConsent()
    {
        // Mục đích: xác minh AddCircleMember_ValidConnectionCode_CreatesMembershipWithoutConsent khi mã thành viên hợp lệ.
        // Arrange: mã thành viên hợp lệ. Act: thêm thành viên. Assert: accepted trong Circle của chủ, chưa đồng ý chia sẻ, thông báo sau commit.
        var repository = new CircleRepositoryStub();
        var notifications = new NotificationStub
        {
            OnPublish = () => Assert.AreEqual(1, repository.TransactionCommitCount)
        };
        var service = CreateService(repository, notifications);

        var preview = await service.PreviewMemberByCodeAsync(repository.OwnerId, " member ");
        var added = await service.AddMemberByCodeAsync(repository.OwnerId, preview.ConnectionCode);

        Assert.AreEqual("Member", preview.FullName);
        Assert.AreEqual(repository.MemberId, added.MemberUserId);
        Assert.AreEqual("accepted", added.Status);
        Assert.IsFalse(repository.Member!.LocationSharingConsent);
        Assert.AreEqual(repository.CircleId, repository.Member.CircleId);
        Assert.AreEqual(1, notifications.JoinedQueued);
        CollectionAssert.AreEquivalent(
            new[] { repository.OwnerId, repository.MemberId },
            notifications.PublishedRecipientIds);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.AddMemberByCodeAsync(repository.OwnerId, "MEMBER"));
    }

    [TestMethod]
    [TestCategory("UT027-02")]
    public async Task UT027_02_AddMemberByCodeAsync_OwnOrInactiveCode_RejectsRequest()
    {
        // Mục đích: xác minh AddCircleMember_OwnOrInactiveCode_RejectsRequest khi mã của chủ hoặc tài khoản không hoạt động.
        // Arrange: mã của chủ hoặc tài khoản không hoạt động. Act: thêm thành viên. Assert: từ chối cả hai trường hợp.
        var repository = new CircleRepositoryStub();
        var service = CreateService(repository);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.AddMemberByCodeAsync(repository.OwnerId, "OWNER"));
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.AddMemberByCodeAsync(repository.OwnerId, "INACTIVE"));
    }

    [TestMethod]
    [TestCategory("UT026-02")]
    public async Task UT026_02_PreviewMemberByCodeAsync_BlankConnectionCode_RejectsBeforeLookup()
    {
        // Mục đích: xác minh ScanQrCode_BlankConnectionCode_RejectsBeforeLookup khi mã toàn khoảng trắng.
        // Arrange: mã toàn khoảng trắng. Act: xem trước thành viên. Assert: từ chối trước khi tra cứu.
        var repository = new CircleRepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository).PreviewMemberByCodeAsync(repository.OwnerId, "   "));

        Assert.IsNull(repository.LastConnectionCode);
    }

    [TestMethod]
    [TestCategory("UT026-01")]
    public async Task UT026_01_PreviewMemberByCodeAsync_ValidConnectionCode_ReturnsMemberPreview()
    {
        // Mục đích: xác minh ScanQrCode_ValidConnectionCode_ReturnsMemberPreview khi mã thành viên có khoảng trắng.
        // Arrange: mã thành viên có khoảng trắng. Act: xem trước thành viên. Assert: mã được chuẩn hóa, trả tên và loại người dùng.
        var repository = new CircleRepositoryStub();

        var result = await CreateService(repository)
            .PreviewMemberByCodeAsync(repository.OwnerId, " member ");

        Assert.AreEqual("member", repository.LastConnectionCode);
        Assert.AreEqual("Member", result.FullName);
        Assert.AreEqual("Customer", result.UserType);
    }

    [TestMethod]
    [TestCategory("UT026-03")]
    public async Task UT026_03_PreviewMemberByCodeAsync_MaximumLengthCode_ReturnsMemberPreview()
    {
        // Mục đích: xác minh ScanQrCode_MaximumLengthCode_ReturnsMemberPreview khi mã đúng 100 ký tự.
        // Arrange: mã đúng 100 ký tự. Act: xem trước thành viên. Assert: trả đúng người dùng.
        var repository = new CircleRepositoryStub();
        var code = new string('M', 100);

        var result = await CreateService(repository).PreviewMemberByCodeAsync(repository.OwnerId, code);

        Assert.AreEqual(repository.MemberId, repository.LastResolvedUserId);
        Assert.AreEqual(code, repository.LastConnectionCode);
        Assert.AreEqual("Member", result.FullName);
    }

    [TestMethod]
    [TestCategory("UT026-04")]
    public async Task UT026_04_PreviewMemberByCodeAsync_OwnConnectionCode_RejectsSelfPreview()
    {
        // Mục đích: xác minh ScanQrCode_OwnConnectionCode_RejectsSelfPreview khi mã của chính chủ Circle.
        // Arrange: mã của chính chủ Circle. Act: xem trước thành viên. Assert: từ chối tự thêm mình.
        var repository = new CircleRepositoryStub();

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            CreateService(repository).PreviewMemberByCodeAsync(repository.OwnerId, "OWNER"));

        Assert.AreEqual("You cannot add yourself to your Safety Circle.", exception.Message);
        Assert.AreEqual("OWNER", repository.LastConnectionCode);
    }

    [TestMethod]
    [TestCategory("UT026-05")]
    public async Task UT026_05_PreviewMemberByCodeAsync_UnknownConnectionCode_RejectsWithoutMutation()
    {
        // Mục đích: xác minh ScanQrCode_UnknownConnectionCode_RejectsWithoutMutation khi mã không tồn tại.
        // Arrange: mã không tồn tại. Act: xem trước thành viên. Assert: báo không tìm thấy và không tạo quan hệ.
        var repository = new CircleRepositoryStub();

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            CreateService(repository).PreviewMemberByCodeAsync(repository.OwnerId, "UNKNOWN"));

        Assert.AreEqual("UNKNOWN", repository.LastConnectionCode);
        Assert.IsNull(repository.Member);
        Assert.AreEqual(0, repository.AddCount);
    }

    [TestMethod]
    [TestCategory("UT026-06")]
    public async Task UT026_06_PreviewMemberByCodeAsync_OverlongConnectionCode_RejectsBeforeLookup()
    {
        // Mục đích: xác minh ScanQrCode_OverlongConnectionCode_RejectsBeforeLookup khi mã 101 ký tự.
        // Arrange: mã 101 ký tự. Act: xem trước thành viên. Assert: từ chối trước khi tra cứu.
        var repository = new CircleRepositoryStub();

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository).PreviewMemberByCodeAsync(
                repository.OwnerId, new string('M', 101)));

        Assert.AreEqual("code", exception.ParamName);
        Assert.AreEqual(0, repository.ActiveUserLookupCount);
    }

    [TestMethod]
    [TestCategory("UT027-03")]
    public async Task UT027_03_AddMemberByCodeAsync_MaximumLengthCode_CreatesMembership()
    {
        // Mục đích: xác minh AddCircleMember_MaximumLengthCode_CreatesMembership khi mã đúng 100 ký tự.
        // Arrange: mã đúng 100 ký tự. Act: thêm thành viên. Assert: tạo quan hệ accepted.
        var repository = new CircleRepositoryStub();

        var result = await CreateService(repository).AddMemberByCodeAsync(
            repository.OwnerId, new string('M', 100));

        Assert.AreEqual("accepted", result.Status);
        Assert.AreEqual(1, repository.AddCount);
    }

    [TestMethod]
    [TestCategory("UT027-04")]
    public async Task UT027_04_AddMemberByCodeAsync_AlreadyAccepted_RejectsDuplicate()
    {
        // Mục đích: xác minh AddCircleMember_AlreadyAccepted_RejectsDuplicate khi thành viên đã accepted.
        // Arrange: thành viên đã accepted. Act: thêm lại. Assert: từ chối, không lưu hay commit.
        var repository = new CircleRepositoryStub
        {
            Member = null
        };
        repository.Member = NewMember(repository, "accepted");

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            CreateService(repository).AddMemberByCodeAsync(repository.OwnerId, "MEMBER"));

        Assert.AreEqual("This account is already a member or has a pending request.", exception.Message);
        Assert.AreEqual(0, repository.AddCount);
        Assert.AreEqual(0, repository.SaveJoinCallCount);
        Assert.AreEqual(0, repository.TransactionCommitCount);
        Assert.AreEqual(1, repository.TransactionDisposeCount);
    }

    [TestMethod]
    [TestCategory("UT027-05")]
    public async Task UT027_05_AddMemberByCodeAsync_RemovedRelationship_ReusesWithoutConsent()
    {
        // Mục đích: xác minh AddCircleMember_RemovedRelationship_ReusesWithoutConsent khi quan hệ removed có tên và đồng ý cũ.
        // Arrange: quan hệ removed có tên và đồng ý cũ. Act: thêm lại. Assert: tái sử dụng quan hệ, xóa tên và thu hồi đồng ý cũ.
        var repository = new CircleRepositoryStub();
        repository.Member = NewMember(repository, "removed");
        repository.Member.EvocativeName = "Old name";
        repository.Member.LocationSharingConsent = true;
        var originalId = repository.Member.CircleMemberId;

        var result = await CreateService(repository)
            .AddMemberByCodeAsync(repository.OwnerId, "MEMBER");

        Assert.AreEqual(originalId, result.CircleMemberId);
        Assert.AreEqual("accepted", repository.Member.Status);
        Assert.IsNull(repository.Member.EvocativeName);
        Assert.IsFalse(repository.Member.LocationSharingConsent);
        Assert.IsNotNull(repository.Member.JoinedAt);
        Assert.AreEqual(0, repository.AddCount);
        Assert.AreEqual(1, repository.SaveJoinCallCount);
        Assert.AreEqual(1, repository.TransactionCommitCount);
    }

    [TestMethod]
    [TestCategory("UT027-06")]
    public async Task UT027_06_AddMemberByCodeAsync_SaveFailure_DoesNotCommit()
    {
        // Mục đích: xác minh AddCircleMember_SaveFailure_DoesNotCommit khi repository lưu thất bại.
        // Arrange: repository lưu thất bại. Act: thêm thành viên. Assert: không commit và giải phóng transaction.
        var repository = new CircleRepositoryStub
        {
            SaveJoinFailure = new InvalidOperationException("save failed")
        };

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            CreateService(repository).AddMemberByCodeAsync(repository.OwnerId, "MEMBER"));

        Assert.AreEqual("save failed", exception.Message);
        Assert.AreEqual(1, repository.AddCount);
        Assert.AreEqual(1, repository.SaveJoinCallCount);
        Assert.AreEqual(0, repository.TransactionCommitCount);
        Assert.AreEqual(1, repository.TransactionDisposeCount);
    }

    [TestMethod]
    [TestCategory("UT028-02")]
    public async Task UT028_02_RequestToJoinAsync_OwnCode_RejectsSelfRequest()
    {
        // Mục đích: xác minh JoinCircle_OwnCode_RejectsSelfRequest khi mã của chính mình.
        // Arrange: mã của chính mình. Act: xin gia nhập. Assert: từ chối và không tạo quan hệ.
        var repository = new CircleRepositoryStub();
        var service = CreateService(repository);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.RequestToJoinAsync(repository.OwnerId, "OWNER"));
        Assert.IsNull(repository.Member);
    }

    /// <summary>
    /// UT028-04 - Xin gia nhập Safety Circle: thành viên đã accepted.
    /// Kỳ vọng: cả preview và request đều bị chặn, không gửi thông báo;
    /// loại Abnormal; BR: chưa đối chiếu.
    /// </summary>
    [TestMethod]
    [TestCategory("UT317-01")]
    public async Task UT317_01_RequestToJoinAsyncGetJoinPreviewAsync_AcceptedMember_RejectsDuplicateRequest()
        => await AssertExistingMemberCannotPreviewOrRequestAgainAsync(
            "accepted", "You have already joined this Safety Circle.");

    /// <summary>
    /// UT028-07 - Xin gia nhập Safety Circle: người dùng đang có lời mời pending.
    /// Kỳ vọng: không tạo yêu cầu mới hoặc gửi thông báo; loại Abnormal;
    /// BR: chưa đối chiếu.
    /// </summary>
    [TestMethod]
    [TestCategory("UT317-02")]
    public async Task UT317_02_RequestToJoinAsyncGetJoinPreviewAsync_InvitedMember_RejectsDuplicateRequest()
        => await AssertExistingMemberCannotPreviewOrRequestAgainAsync(
            "invited", "You already have a pending request to join this Safety Circle.");

    private static async Task AssertExistingMemberCannotPreviewOrRequestAgainAsync(string status, string message)
    {
        // Arrange: Thành viên đã có quan hệ accepted hoặc invited với vòng an toàn.
        var repository = new CircleRepositoryStub();
        repository.Member = NewMember(repository, status);
        var notifications = new NotificationStub();
        var service = CreateService(repository, notifications);

        // Act: Thử xem preview và xin gia nhập lại cùng một vòng an toàn.
        var previewException = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.GetJoinPreviewAsync(repository.MemberId, "OWNER"));
        var requestException = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.RequestToJoinAsync(repository.MemberId, "OWNER"));

        // Assert: Cả hai hành động bị từ chối, trạng thái và hàng đợi thông báo giữ nguyên.
        Assert.AreEqual(message, previewException.Message);
        Assert.AreEqual(message, requestException.Message);
        Assert.AreEqual(status, repository.Member.Status);
        Assert.AreEqual(0, notifications.Queued);
    }

    [TestMethod]
    [TestCategory("UT028-01")]
    public async Task UT028_01_RequestToJoinAsync_ValidOwnerCode_CreatesPendingRequest()
    {
        // Mục đích: xác minh JoinCircle_ValidOwnerCode_CreatesPendingRequest khi người mới và mã chủ Circle hợp lệ.
        // Arrange: người mới và mã chủ Circle hợp lệ. Act: xin gia nhập. Assert: tạo invited và chưa đồng ý chia sẻ.
        var repository = new CircleRepositoryStub();
        var response = await CreateService(repository).RequestToJoinAsync(repository.MemberId, "OWNER");

        Assert.AreEqual("invited", response.Status);
        Assert.AreEqual("invited", repository.Member?.Status);
        Assert.AreEqual(1, repository.AddCount);
        Assert.IsFalse(repository.Member!.LocationSharingConsent);
    }

    // UT028-06: a queued join notification must not be published before the save commits.
    [TestMethod]
    [TestCategory("UT028-05")]
    public async Task UT028_05_RequestToJoinAsync_SaveFailure_DoesNotPublish()
    {
        // Mục đích: xác minh JoinCircle_SaveFailure_DoesNotPublish khi lưu yêu cầu thất bại.
        // Arrange: lưu yêu cầu thất bại. Act: xin gia nhập. Assert: không commit hay phát thông báo.
        var repository = new CircleRepositoryStub
        {
            SaveJoinFailure = new InvalidOperationException("save failed")
        };
        var notifications = new NotificationStub();

        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            CreateService(repository, notifications).RequestToJoinAsync(repository.MemberId, "OWNER"));

        Assert.AreEqual("save failed", error.Message);
        Assert.AreEqual(1, notifications.Queued);
        Assert.AreEqual(1, repository.SaveJoinCallCount);
        Assert.AreEqual(0, repository.TransactionCommitCount);
        Assert.AreEqual(1, repository.TransactionDisposeCount);
        Assert.AreEqual(0, notifications.PublishCount);
    }

    [TestMethod]
    [TestCategory("UT028-04")]
    public async Task UT028_04_RequestToJoinAsync_PreviouslyRemoved_ReusesMembershipWithoutConsent()
    {
        // Mục đích: xác minh JoinCircle_PreviouslyRemoved_ReusesMembershipWithoutConsent khi thành viên đã bị xóa.
        // Arrange: thành viên đã bị xóa. Act: xin gia nhập lại. Assert: tái sử dụng quan hệ và thu hồi đồng ý cũ.
        var repository = new CircleRepositoryStub();
        repository.Member = NewMember(repository, "accepted");
        repository.Member.LocationSharingConsent = true;
        repository.Member.EvocativeName = "Old name";
        repository.Member.JoinedAt = DateTime.UtcNow.AddDays(-1);
        var originalId = repository.Member.CircleMemberId;
        var service = CreateService(repository);

        await service.DeleteMemberAsync(repository.OwnerId, originalId);
        Assert.AreEqual("removed", repository.Member.Status);
        Assert.IsFalse(repository.Member.LocationSharingConsent);
        Assert.HasCount(0, await service.GetMembersAsync(repository.OwnerId));
        Assert.HasCount(0, await service.GetMembershipsAsync(repository.MemberId));

        var response = await service.RequestToJoinAsync(repository.MemberId, "OWNER");

        Assert.AreEqual("invited", response.Status);
        Assert.AreEqual(originalId, response.CircleMemberId);
        Assert.AreEqual(0, repository.AddCount);
        Assert.IsNull(repository.Member.JoinedAt);
        Assert.IsNull(repository.Member.EvocativeName);
        Assert.IsFalse(repository.Member.LocationSharingConsent);
        Assert.IsNotNull(repository.Member.InvitedAt);
        var memberships = await service.GetMembershipsAsync(repository.MemberId);
        Assert.HasCount(1, memberships);
        Assert.AreEqual("invited", memberships[0].Status);
    }

    [TestMethod]
    [TestCategory("UT029-07")]
    public async Task UT029_07_ReviewJoinRequestAsync_RemovedMemberCanBeApprovedAgain_RemovedMemberCanBeApprovedAgain()
    {
        var repository = new CircleRepositoryStub();
        repository.Member = NewMember(repository, "accepted");
        var service = CreateService(repository);

        await service.DeleteMemberAsync(repository.OwnerId, repository.Member.CircleMemberId);
        await service.RequestToJoinAsync(repository.MemberId, "OWNER");
        await service.ReviewJoinRequestAsync(repository.OwnerId, repository.Member.CircleMemberId, true);

        Assert.AreEqual("accepted", repository.Member.Status);
        Assert.IsNotNull(repository.Member.JoinedAt);
        Assert.IsFalse(repository.Member.LocationSharingConsent);
        Assert.HasCount(1, await service.GetMembersAsync(repository.OwnerId));
    }

    /// <summary> Mục đích: chủ Circle duyệt yêu cầu, lưu accepted và thông báo sau commit. </summary>
    [TestMethod]
    [TestCategory("UT029-01")]
    public Task UT029_01_ReviewJoinRequestAsync_ApprovePending_AcceptsAndNotifies()
        => VerifyReviewJoinRequestAsync(true, "accepted");

    /// <summary> Mục đích: chủ Circle từ chối yêu cầu, lưu declined và thông báo người gửi. </summary>
    [TestMethod]
    [TestCategory("UT029-04")]
    public Task UT029_04_ReviewJoinRequestAsync_DeclinePending_DeclinesAndNotifies()
        => VerifyReviewJoinRequestAsync(false, "declined");

    private static async Task VerifyReviewJoinRequestAsync(bool approve, string expectedStatus)
    {
        // Arrange: yêu cầu gia nhập đang chờ và dịch vụ thông báo kiểm tra thứ tự lưu.
        var repository = new CircleRepositoryStub();
        repository.Member = NewMember(repository, "invited");
        var notifications = new NotificationStub
        {
            OnPublish = () => Assert.IsTrue(repository.Saved)
        };
        var service = CreateService(repository, notifications);

        // Act: chủ Circle duyệt hoặc từ chối yêu cầu.
        await service.ReviewJoinRequestAsync(
            repository.OwnerId, repository.Member.CircleMemberId, approve);

        // Assert: trạng thái, đồng ý chia sẻ và người nhận thông báo đúng quyết định.
        Assert.AreEqual(expectedStatus, repository.Member.Status);
        Assert.IsFalse(repository.Member.LocationSharingConsent);
        Assert.AreEqual(approve, repository.Member.JoinedAt.HasValue);
        Assert.AreEqual(approve ? 0 : 1, notifications.ResultQueued);
        Assert.AreEqual(approve ? 1 : 0, notifications.JoinedQueued);
        if (approve)
        {
            CollectionAssert.AreEquivalent(
                new[] { repository.OwnerId, repository.MemberId },
                notifications.PublishedRecipientIds);
        }
        else
        {
            Assert.AreEqual(repository.OwnerId, notifications.ResultOwnerUserId);
            Assert.AreEqual(repository.MemberId, notifications.ResultRequesterId);
            Assert.AreEqual(repository.Member.CircleMemberId, notifications.ResultCircleMemberId);
            Assert.IsFalse(notifications.ResultApproved);
            CollectionAssert.AreEqual(
                new[] { repository.MemberId }, notifications.PublishedRecipientIds);
        }
    }

    [TestMethod]
    [TestCategory("UT028-08")]
    public async Task UT028_08_RequestToJoinAsync_ConcurrentRequestsCreateOnePendingRelationship_ConcurrentRequestsCreateOnePendingRelationship()
    {
        var repository = new CircleRepositoryStub();
        var notifications = new NotificationStub();
        var service = CreateService(repository, notifications);

        var results = await Task.WhenAll(
            CaptureJoinAsync(service, repository.MemberId),
            CaptureJoinAsync(service, repository.MemberId));

        Assert.AreEqual(1, results.Count(error => error is null));
        Assert.AreEqual(1, results.Count(error => error is InvalidOperationException));
        Assert.AreEqual(1, repository.AddCount);
        Assert.AreEqual(1, notifications.Queued);
        Assert.AreEqual("invited", repository.Member?.Status);
    }

    [TestMethod]
    [TestCategory("UT028-03")]
    public async Task UT028_03_RequestToJoinAsync_MaximumLengthCode_CreatesPendingRequest()
    {
        // Mục đích: xác minh JoinCircle_MaximumLengthCode_CreatesPendingRequest khi mã đúng 100 ký tự.
        // Arrange: mã đúng 100 ký tự. Act: xin gia nhập. Assert: tạo invited.
        var repository = new CircleRepositoryStub();

        var result = await CreateService(repository).RequestToJoinAsync(
            repository.MemberId, new string('O', 100));

        Assert.AreEqual("invited", result.Status);
        Assert.AreEqual(1, repository.AddCount);
    }

    [TestMethod]
    [TestCategory("UT029-02")]
    public async Task UT029_02_ReviewJoinRequestAsync_MissingRequest_RejectsWithoutNotification()
    {
        // Mục đích: xác minh ReviewJoinRequest_MissingRequest_RejectsWithoutNotification khi yêu cầu không tồn tại.
        // Arrange: yêu cầu không tồn tại. Act: duyệt yêu cầu. Assert: từ chối và không thông báo.
        var repository = new CircleRepositoryStub();
        var notifications = new NotificationStub();

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            CreateService(repository, notifications).ReviewJoinRequestAsync(
                repository.OwnerId, Guid.NewGuid(), true));

        Assert.AreEqual(0, notifications.ResultQueued);
        Assert.IsFalse(repository.Saved);
    }

    [TestMethod]
    [TestCategory("UT029-03")]
    public async Task UT029_03_ReviewJoinRequestAsync_EmptyMemberId_RejectsBeforeLookup()
    {
        // Mục đích: xác minh ReviewJoinRequest_EmptyMemberId_RejectsBeforeLookup khi ID thành viên rỗng.
        // Arrange: ID thành viên rỗng. Act: duyệt yêu cầu. Assert: từ chối trước khi tra repository.
        var repository = new CircleRepositoryStub();
        var notifications = new NotificationStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(repository, notifications).ReviewJoinRequestAsync(
                repository.OwnerId, Guid.Empty, true));

        Assert.AreEqual(0, repository.PendingLookupCount);
        Assert.AreEqual(0, notifications.ResultQueued);
    }

    [TestMethod]
    [TestCategory("UT029-05")]
    public async Task UT029_05_ReviewJoinRequestAsync_ForeignOwner_RejectsWithoutMutation()
    {
        // Mục đích: xác minh ReviewJoinRequest_ForeignOwner_RejectsWithoutMutation khi người duyệt không sở hữu Circle.
        // Arrange: người duyệt không sở hữu Circle. Act: duyệt yêu cầu. Assert: từ chối, không lưu hay thông báo.
        var repository = new CircleRepositoryStub();
        repository.Member = NewMember(repository, "invited");
        var notifications = new NotificationStub();

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            CreateService(repository, notifications).ReviewJoinRequestAsync(
                Guid.NewGuid(), repository.Member.CircleMemberId, true));

        Assert.AreEqual("invited", repository.Member.Status);
        Assert.IsFalse(repository.Saved);
        Assert.AreEqual(0, notifications.ResultQueued);
        Assert.AreEqual(0, notifications.PublishCount);
    }

    [TestMethod]
    [TestCategory("UT029-06")]
    public async Task UT029_06_ReviewJoinRequestAsync_SaveFailure_DoesNotPublish()
    {
        // Mục đích: xác minh ReviewJoinRequest_SaveFailure_DoesNotPublish khi lưu quyết định thất bại.
        // Arrange: lưu quyết định thất bại. Act: duyệt yêu cầu. Assert: không phát kết quả.
        var repository = new CircleRepositoryStub
        {
            SaveChangesFailure = new InvalidOperationException("save failed")
        };
        repository.Member = NewMember(repository, "invited");
        var notifications = new NotificationStub();

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            CreateService(repository, notifications).ReviewJoinRequestAsync(
                repository.OwnerId, repository.Member.CircleMemberId, true));

        Assert.AreEqual("save failed", exception.Message);
        Assert.AreEqual(1, notifications.JoinedQueued);
        Assert.AreEqual(0, notifications.ResultQueued);
        Assert.AreEqual(0, notifications.PublishCount);
        Assert.IsFalse(repository.Saved);
    }

    private static async Task<Exception?> CaptureJoinAsync(SafetyCircleService service, Guid userId)
    {
        try
        {
            await service.RequestToJoinAsync(userId, "OWNER");
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private static SafetyCircleMember NewMember(CircleRepositoryStub repository, string status) => new()
    {
        CircleMemberId = Guid.NewGuid(),
        CircleId = repository.CircleId,
        MemberUserId = repository.MemberId,
        Status = status,
        Circle = new SafetyCircle
        {
            CircleId = repository.CircleId,
            CircleName = "Family",
            OwnerUser = new AppUser { FullName = "Owner" }
        },
        MemberUser = new AppUser { FullName = "Member" }
    };

    private static SafetyCircleService CreateService(
        CircleRepositoryStub repository, NotificationStub? notifications = null) =>
        new(repository, notifications ?? new NotificationStub());

    private sealed class NotificationStub : INotificationService
    {
        public int Queued { get; private set; }
        public int ResultQueued { get; private set; }
        public int JoinedQueued { get; private set; }
        public Guid ResultOwnerUserId { get; private set; }
        public Guid ResultRequesterId { get; private set; }
        public Guid ResultCircleMemberId { get; private set; }
        public bool ResultApproved { get; private set; }
        public List<Guid> PublishedRecipientIds { get; } = [];
        public int PublishCount { get; private set; }
        public Action? OnPublish { get; init; }

        public Task<NotificationResponse> QueueSafetyCircleRequestAsync(
            Guid requesterId, Guid ownerUserId, Guid circleMemberId,
            CancellationToken cancellationToken = default)
        {
            Queued++;
            return Task.FromResult(new NotificationResponse
            {
                NotificationId = Guid.NewGuid(),
                NotificationType = "request",
                Title = "Request",
                Summary = "Request",
                CreatedAt = DateTime.UtcNow,
                IsRead = false
            });
        }

        public Task<NotificationResponse> QueueSafetyCircleRequestResultAsync(
            Guid ownerUserId, Guid requesterId, Guid circleMemberId, bool approved,
            CancellationToken cancellationToken = default)
        {
            ResultQueued++;
            ResultOwnerUserId = ownerUserId;
            ResultRequesterId = requesterId;
            ResultCircleMemberId = circleMemberId;
            ResultApproved = approved;
            return Task.FromResult(new NotificationResponse
            {
                NotificationId = Guid.NewGuid(),
                NotificationType = "request_result",
                Title = "Request result",
                Summary = "Request result",
                CreatedAt = DateTime.UtcNow,
                IsRead = false
            });
        }

        public Task<IReadOnlyList<UserNotificationDelivery>> QueueSafetyCircleMemberJoinedAsync(
            Guid ownerUserId, Guid memberUserId, Guid circleMemberId,
            string memberName, string circleName,
            CancellationToken cancellationToken = default)
        {
            JoinedQueued++;
            return Task.FromResult<IReadOnlyList<UserNotificationDelivery>>(
            [
                new(ownerUserId, NewNotification("member_joined")),
                new(memberUserId, NewNotification("member_joined"))
            ]);
        }

        public Task<NotificationResponse> QueueSafetyCircleMemberRemovedAsync(
            Guid ownerUserId, Guid removedUserId, Guid circleMemberId,
            string ownerName, string circleName, DateTime removedAt,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(NewNotification("member_removed"));

        private static NotificationResponse NewNotification(string type) => new()
        {
            NotificationId = Guid.NewGuid(),
            NotificationType = type,
            Title = "Safety Circle updated",
            Summary = "Safety Circle updated",
            CreatedAt = DateTime.UtcNow,
            IsRead = false
        };

        public Task PublishUserNotificationAsync(
            Guid recipientUserId, NotificationResponse notification,
            CancellationToken cancellationToken = default)
        {
            OnPublish?.Invoke();
            PublishCount++;
            PublishedRecipientIds.Add(recipientUserId);
            return Task.CompletedTask;
        }

        public Task NotifySosAsync(
            Guid requesterId, string requesterName, string? requesterPhoneNumber,
            string sosContent, Guid sosRequestId,
            bool notifySupportersAndDispatchers, bool notifySafetyCircle,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<NotificationResponse>> GetUserNotificationsAsync(
            Guid actorId, string loginType, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<NotificationResponse>>([]);

        public Task<NotificationPageResponse<NotificationResponse>> SearchReceivedNotificationsAsync(
            Guid staffId, ReceivedNotificationQuery query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new NotificationPageResponse<NotificationResponse>
            {
                Items = [],
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = 0,
                TotalPages = 0
            });

        public Task<NotificationDetailResponse?> GetNotificationDetailAsync(
            Guid notificationId, Guid actorId, string loginType,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<NotificationDetailResponse?>(null);

        public Task DeleteNotificationAsync(
            Guid notificationId, Guid actorId, string loginType,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<CreatedNotificationResponse> CreateManagedNotificationAsync(
            Guid staffId, CreateNotificationRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<CreatedNotificationResponse>> GetCreatedNotificationsAsync(
            Guid staffId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CreatedNotificationResponse>>([]);

        public Task<NotificationPageResponse<CreatedNotificationResponse>> SearchCreatedNotificationsAsync(
            Guid staffId, CreatedNotificationQuery query,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new NotificationPageResponse<CreatedNotificationResponse>
            {
                Items = [],
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = 0,
                TotalPages = 0
            });

        public Task<CreatedNotificationResponse?> GetCreatedNotificationAsync(
            Guid notificationId, Guid staffId, CancellationToken cancellationToken = default) =>
            Task.FromResult<CreatedNotificationResponse?>(null);

        public Task DeleteCreatedNotificationAsync(
            Guid notificationId, Guid staffId,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<CreatedNotificationResponse> UpdateScheduledNotificationAsync(
            Guid notificationId, Guid staffId, UpdateScheduledNotificationRequest request,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task RegisterPushTokenAsync(
            Guid actorId, string loginType, Guid sessionId, RegisterPushTokenRequest request,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ProcessDueScheduledNotificationsAsync(
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class CircleRepositoryStub : ISafetyCircleRepository
    {
        public Task<(IReadOnlyList<SafetyCircleMember> Items, int TotalCount)> GetPageAsync(
            Expression<Func<SafetyCircleMember, bool>> predicate, Expression<Func<SafetyCircleMember, object>> orderBy,
            int page, int pageSize, CancellationToken cancellationToken = default,
            params Expression<Func<SafetyCircleMember, object>>[] includes) => throw new NotSupportedException();

        private readonly SemaphoreSlim _joinLock = new(1, 1);
        public Guid CircleId { get; } = Guid.NewGuid();
        public Guid OwnerId { get; } = Guid.NewGuid();
        public Guid MemberId { get; } = Guid.NewGuid();
        public SafetyCircleMember? Member { get; set; }
        public int AddCount { get; private set; }
        public bool Saved { get; private set; }
        public string? LastConnectionCode { get; private set; }
        public Guid? LastResolvedUserId { get; private set; }
        public int PendingLookupCount { get; private set; }
        public int ActiveUserLookupCount { get; private set; }
        public int SaveJoinCallCount { get; private set; }
        public int TransactionCommitCount { get; private set; }
        public int TransactionDisposeCount { get; private set; }
        public Exception? SaveJoinFailure { get; init; }
        public Exception? SaveChangesFailure { get; init; }

        public Task<AppUser?> GetActiveUserByConnectionCodeAsync(
            string connectionCode, CancellationToken cancellationToken = default)
        {
            ActiveUserLookupCount++;
            LastConnectionCode = connectionCode;
            var user = connectionCode.ToUpperInvariant() switch
            {
                "OWNER" => new AppUser { AppUserId = OwnerId, ConnectionCode = "OWNER", FullName = "Owner", Status = "active" },
                "MEMBER" => new AppUser { AppUserId = MemberId, ConnectionCode = "MEMBER", FullName = "Member", Status = "active", UserType = "Customer" },
                var value when value == new string('M', 100) => new AppUser { AppUserId = MemberId, ConnectionCode = value, FullName = "Member", Status = "active", UserType = "Customer" },
                var value when value == new string('O', 100) => new AppUser { AppUserId = OwnerId, ConnectionCode = value, FullName = "Owner", Status = "active" },
                _ => null
            };
            LastResolvedUserId = user?.AppUserId;
            return Task.FromResult<AppUser?>(user);
        }

        public Task<SafetyCircle?> GetCircleWithParticipantsAsync(
            Guid circleId, CancellationToken cancellationToken = default) =>
            Task.FromResult<SafetyCircle?>(null);

        public async Task<ISafetyCircleJoinTransaction?> BeginJoinRequestAsync(
            Guid circleId, CancellationToken cancellationToken = default)
        {
            await _joinLock.WaitAsync(cancellationToken);
            return new JoinTransactionStub(
                _joinLock,
                () => TransactionCommitCount++,
                () => TransactionDisposeCount++);
        }

        public Task<SafetyCircleMember?> GetMemberByCircleAndUserAsync(
            Guid circleId, Guid memberUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Member?.CircleId == circleId && Member.MemberUserId == memberUserId ? Member : null);

        public Task<SafetyCircleMember?> GetMemberAsync(
            Guid ownerUserId, Guid memberId, CancellationToken cancellationToken = default) =>
            Task.FromResult(OwnerId == ownerUserId && Member?.CircleMemberId == memberId && Member.Status == "accepted"
                ? Member : null);

        public Task<SafetyCircleMember?> GetPendingRequestAsync(
            Guid ownerUserId, Guid memberId, CancellationToken cancellationToken = default)
        {
            PendingLookupCount++;
            return Task.FromResult(OwnerId == ownerUserId && Member?.CircleMemberId == memberId && Member.Status == "invited"
                ? Member : null);
        }

        public Task<IReadOnlyList<SafetyCircleMember>> GetMembersByOwnerAsync(
            Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SafetyCircleMember>>(OwnerId == ownerUserId &&
                Member is { Status: "accepted" or "invited" } ? [Member] : []);

        public Task<IReadOnlyList<SafetyCircleMember>> GetMembershipsByUserAsync(
            Guid memberUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SafetyCircleMember>>(Member?.MemberUserId == memberUserId &&
                Member.Status is "accepted" or "invited" ? [Member] : []);

        public Task<IReadOnlySet<Guid>> GetAcceptedParticipantUserIdsAsync(
            Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>());

        public Task AddAsync(SafetyCircleMember entity, CancellationToken cancellationToken = default)
        {
            AddCount++;
            Member = entity;
            return Task.CompletedTask;
        }

        public Task SaveJoinRequestAsync(CancellationToken cancellationToken = default)
        {
            SaveJoinCallCount++;
            if (SaveJoinFailure is not null) throw SaveJoinFailure;
            return Task.CompletedTask;
        }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (SaveChangesFailure is not null) throw SaveChangesFailure;
            Saved = true;
            return Task.FromResult(1);
        }
        public Task<SafetyCircle?> GetOverviewByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircle?>(null);
        public Task<SafetyCircle?> GetOrCreateOverviewByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<SafetyCircle?>(ownerUserId == OwnerId ? new SafetyCircle
            {
                CircleId = CircleId, OwnerUserId = OwnerId, CircleName = "Family",
                OwnerUser = new AppUser { AppUserId = OwnerId, FullName = "Owner", ConnectionCode = "OWNER" }
            } : null);
        public Task<SafetyCircleMember?> GetByIdAsync(object[] keyValues, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<IReadOnlyList<SafetyCircleMember>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SafetyCircleMember>>([]);
        public Task<SafetyCircleMember?> FirstOrDefaultAsync(Expression<Func<SafetyCircleMember, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult<SafetyCircleMember?>(null);
        public Task<bool> ExistsAsync(Expression<Func<SafetyCircleMember, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<int> CountAsync(Expression<Func<SafetyCircleMember, bool>>? predicate = null, CancellationToken cancellationToken = default) => Task.FromResult(0);
        public Task AddRangeAsync(IEnumerable<SafetyCircleMember> entities, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(SafetyCircleMember entity) { }
        public void Delete(SafetyCircleMember entity) { }
        public void DeleteRange(IEnumerable<SafetyCircleMember> entities) { }
    }

    private sealed class JoinTransactionStub(
        SemaphoreSlim joinLock,
        Action onCommit,
        Action onDispose) : ISafetyCircleJoinTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            onCommit();
            return Task.CompletedTask;
        }
        public ValueTask DisposeAsync()
        {
            onDispose();
            joinLock.Release();
            return ValueTask.CompletedTask;
        }
    }
}

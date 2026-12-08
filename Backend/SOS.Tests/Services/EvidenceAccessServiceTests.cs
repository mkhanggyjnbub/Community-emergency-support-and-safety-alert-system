using System.Linq.Expressions;
using System.IO.Compression;
using Microsoft.Extensions.Logging;
using Moq;
using SOS.BLL.DTOs.EvidenceAccess;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.Tests.Services;

[TestClass]
public sealed class EvidenceAccessServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 23, 3, 0, 0, DateTimeKind.Utc);
    private readonly Mock<IEvidenceAccessRepository> _access = new();
    private readonly Mock<IEvidenceRepository> _evidence = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IStaffRepository> _staff = new();
    private readonly Mock<IAuthTokenRepository> _tokens = new();
    private readonly Mock<IVerificationTokenHasher> _hasher = new();
    private readonly Mock<IEvidenceFileStorage> _files = new();
    private readonly Mock<INotificationRepository> _notifications = new();
    private readonly Mock<INotificationRealtimePublisher> _realtime = new();
    private readonly Mock<ILogger<EvidenceAccessService>> _logger = new();

    // Mục đích: phát OTP duyệt quyền truy cập bằng chứng cho đúng chủ sở hữu.
    [TestMethod]
    [TestCategory("UT232-01")]
    public async Task UT232_01_IssueEvidenceAccessReviewOtpAsync_IssueOtp_ReturnsSixDigitCode()
    {
        // Arrange: chuẩn bị yêu cầu truy cập, bộ băm và kho token giả lập.
        var (request, _) = Request();
        AuthToken? added = null;
        _access.Setup(x => x.GetRequestAsync(request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(request);
        _hasher.Setup(x => x.HashOtp(It.IsAny<Guid>(), AuthConstants.EvidenceAccessApprovalPurpose, It.IsAny<string>()))
            .Returns("hashed-otp");
        _tokens.Setup(x => x.AddAsync(It.IsAny<AuthToken>(), It.IsAny<CancellationToken>()))
            .Callback<AuthToken, CancellationToken>((token, _) => added = token);

        // Act: yêu cầu phát OTP cho chủ sở hữu.
        var response = await Service().IssueEvidenceAccessReviewOtpAsync(request.TargetUserId, request.EvidenceAccessRequestId);

        // Assert: OTP gồm sáu chữ số ASCII, hết hạn sau năm phút và token gắn với đúng yêu cầu.
        Assert.IsTrue(response.Otp.Length == 6 && response.Otp.All(char.IsAsciiDigit));
        Assert.AreEqual(Now.AddMinutes(5), response.ExpiresAt);
        Assert.IsNotNull(added);
        Assert.AreEqual("hashed-otp", added.TokenHash);
        Assert.AreEqual(request.EvidenceAccessRequestId, added.ContextId);
    }

    // Mục đích: từ chối OTP sai mà không cấp quyền truy cập.
    [TestMethod]
    [TestCategory("UT230-01")]
    public async Task UT230_01_ApproveEvidenceAccessReviewAsync_WrongOtp_RejectsWithoutGrant()
    {
        // Arrange: chuẩn bị yêu cầu, token và bộ xác minh trả về sai.
        var (request, _) = Request();
        var token = Token(request);
        _access.Setup(x => x.GetRequestAsync(request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(request);
        _tokens.Setup(x => x.FindLatestByContextAsync(request.TargetUserId, AuthConstants.EvidenceAccessApprovalPurpose,
            request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(token);
        _hasher.Setup(x => x.VerifyOtp(token.TokenId, token.Purpose, "111111", token.TokenHash)).Returns(false);

        // Act: gửi yêu cầu duyệt với OTP sai.
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().ApproveEvidenceAccessReviewAsync(
            request.TargetUserId, request.EvidenceAccessRequestId, new ApproveEvidenceAccessRequest("111111")));

        // Assert: không tạo grant và tăng số lần thử sai.
        _access.Verify(x => x.AddGrantAsync(It.IsAny<EvidenceAccessGrant>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.AreEqual(1, token.AttemptCount);
    }

    // Mục đích: duyệt quyền bằng OTP hợp lệ cho đúng quản trị viên và yêu cầu.
    [TestMethod]
    [TestCategory("UT230-02")]
    public async Task UT230_02_ApproveEvidenceAccessReviewAsync_ValidOtp_CreatesBoundGrant()
    {
        // Arrange: chuẩn bị yêu cầu, token hợp lệ và quản trị viên.
        var (request, admin) = Request();
        var token = Token(request);
        EvidenceAccessGrant? added = null;
        _access.Setup(x => x.GetRequestAsync(request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(request);
        _tokens.Setup(x => x.FindLatestByContextAsync(request.TargetUserId, AuthConstants.EvidenceAccessApprovalPurpose,
            request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(token);
        _hasher.Setup(x => x.VerifyOtp(token.TokenId, token.Purpose, "123456", token.TokenHash)).Returns(true);
        _access.Setup(x => x.AddGrantAsync(It.IsAny<EvidenceAccessGrant>(), It.IsAny<CancellationToken>()))
            .Callback<EvidenceAccessGrant, CancellationToken>((grant, _) => { added = grant; request.Grant = grant; });
        _staff.Setup(x => x.FirstOrDefaultAsync(It.IsAny<Expression<Func<Staff, bool>>>(), It.IsAny<CancellationToken>())).ReturnsAsync(admin);

        // Act: duyệt yêu cầu với OTP đúng.
        var response = await Service().ApproveEvidenceAccessReviewAsync(request.TargetUserId, request.EvidenceAccessRequestId,
            new ApproveEvidenceAccessRequest("123456"));

        // Assert: grant gắn đúng người, hết hạn sau 15 phút và chỉ được tạo một lần.
        Assert.IsNotNull(added);
        Assert.AreEqual(request.RequestedByStaffId, added.GrantedToStaffId);
        Assert.AreEqual(request.TargetUserId, added.TargetUserId);
        Assert.AreEqual(Now.AddMinutes(15), added.ExpiresAt);
        Assert.AreEqual("approved", request.Status);
        Assert.AreEqual(Now, token.UsedAt);
        Assert.AreEqual(added.EvidenceAccessGrantId, response.GrantId);
        _access.Verify(x => x.AddGrantAsync(It.IsAny<EvidenceAccessGrant>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // Mục đích: ngăn người không sở hữu yêu cầu dùng OTP để duyệt quyền.
    [TestMethod]
    [TestCategory("UT230-03")]
    public async Task UT230_03_ApproveEvidenceAccessReviewAsync_ForeignOwner_RejectsBeforeOtpLookup()
    {
        // Arrange: chuẩn bị yêu cầu thuộc một người khác.
        var (request, _) = Request();
        _access.Setup(x => x.GetRequestAsync(request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(request);

        // Act: thử duyệt bằng định danh người lạ.
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => Service().ApproveEvidenceAccessReviewAsync(
            Guid.NewGuid(), request.EvidenceAccessRequestId, new ApproveEvidenceAccessRequest("123456")));

        // Assert: báo cấm và không truy vấn OTP.
        _tokens.Verify(x => x.FindLatestByContextAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // Mục đích: từ chối OTP đã hết hạn khi duyệt quyền.
    [TestMethod]
    [TestCategory("UT230-04")]
    public async Task UT230_04_ApproveEvidenceAccessReviewAsync_ExpiredOtp_RejectsWithoutGrant()
    {
        // Arrange: chuẩn bị token có thời điểm hết hạn bằng thời điểm hiện tại.
        var (request, _) = Request();
        var token = Token(request); token.ExpiresAt = Now;
        _access.Setup(x => x.GetRequestAsync(request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(request);
        _tokens.Setup(x => x.FindLatestByContextAsync(request.TargetUserId, AuthConstants.EvidenceAccessApprovalPurpose,
            request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(token);

        // Act: gửi yêu cầu duyệt với OTP hết hạn.
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().ApproveEvidenceAccessReviewAsync(
            request.TargetUserId, request.EvidenceAccessRequestId, new ApproveEvidenceAccessRequest("123456")));

        // Assert: không tạo grant.
        _access.Verify(x => x.AddGrantAsync(It.IsAny<EvidenceAccessGrant>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // Mục đích: không tạo thêm grant khi yêu cầu đã được duyệt.
    [TestMethod]
    [TestCategory("UT230-05")]
    public async Task UT230_05_ApproveEvidenceAccessReviewAsync_RepeatedApproval_PreventsSecondGrant()
    {
        // Arrange: chuẩn bị yêu cầu, token hợp lệ và kho grant giả lập.
        var (request, admin) = Request();
        var token = Token(request);
        _access.Setup(x => x.GetRequestAsync(request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(request);
        _tokens.Setup(x => x.FindLatestByContextAsync(request.TargetUserId, AuthConstants.EvidenceAccessApprovalPurpose,
            request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(token);
        _hasher.Setup(x => x.VerifyOtp(token.TokenId, token.Purpose, "123456", token.TokenHash)).Returns(true);
        _access.Setup(x => x.AddGrantAsync(It.IsAny<EvidenceAccessGrant>(), It.IsAny<CancellationToken>()))
            .Callback<EvidenceAccessGrant, CancellationToken>((grant, _) => request.Grant = grant);
        _staff.Setup(x => x.FirstOrDefaultAsync(It.IsAny<Expression<Func<Staff, bool>>>(), It.IsAny<CancellationToken>())).ReturnsAsync(admin);

        // Act: duyệt hai lần cùng một yêu cầu.
        await Service().ApproveEvidenceAccessReviewAsync(request.TargetUserId, request.EvidenceAccessRequestId, new ApproveEvidenceAccessRequest("123456"));
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().ApproveEvidenceAccessReviewAsync(
            request.TargetUserId, request.EvidenceAccessRequestId, new ApproveEvidenceAccessRequest("123456")));

        // Assert: lần thứ hai báo xung đột và tổng số grant vẫn là một.
        _access.Verify(x => x.AddGrantAsync(It.IsAny<EvidenceAccessGrant>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // Mục đích: chặn quyền xem khi grant đã hết hạn dù trạng thái lưu vẫn active.
    [TestMethod]
    [TestCategory("UT234-01")]
    public async Task UT234_01_ViewEvidenceAccessAsync_ExpiredGrant_RejectsAccess()
    {
        // Arrange: chuẩn bị grant hết hạn một giây và quản trị viên hợp lệ.
        var (request, admin) = Request();
        var grant = Grant(request, admin.StaffId, Now.AddSeconds(-1));
        SetupAdministrator(admin);
        _access.Setup(x => x.GetGrantAsync(grant.EvidenceAccessGrantId, It.IsAny<CancellationToken>())).ReturnsAsync(grant);

        // Act: yêu cầu xem bằng chứng qua grant đó.
        var error = await Assert.ThrowsExactlyAsync<ForbiddenException>(() => Service().ViewEvidenceAccessAsync(
            admin.StaffId, grant.EvidenceAccessGrantId, request.Items.First().EvidenceId));

        // Assert: báo hết hạn và không tải bằng chứng.
        StringAssert.Contains(error.Message, "expired");
        _access.Verify(x => x.GetEvidenceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // Mục đích: chặn xem bằng chứng nằm ngoài phạm vi grant.
    [TestMethod]
    [TestCategory("UT234-02")]
    public async Task UT234_02_ViewEvidenceAccessAsync_OutsideGrantScope_RejectsAccess()
    {
        // Arrange: chuẩn bị grant hợp lệ cho một bằng chứng.
        var (request, admin) = Request();
        var grant = Grant(request, admin.StaffId, Now.AddMinutes(5));
        SetupAdministrator(admin);
        _access.Setup(x => x.GetGrantAsync(grant.EvidenceAccessGrantId, It.IsAny<CancellationToken>())).ReturnsAsync(grant);

        // Act: yêu cầu xem ID bằng chứng khác.
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => Service().ViewEvidenceAccessAsync(
            admin.StaffId, grant.EvidenceAccessGrantId, Guid.NewGuid()));

        // Assert: báo cấm và không tải bằng chứng.
        _access.Verify(x => x.GetEvidenceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // Mục đích: ngăn quản trị viên khác sử dụng grant được cấp riêng.
    [TestMethod]
    [TestCategory("UT234-03")]
    public async Task UT234_03_ViewEvidenceAccessAsync_OtherAdministrator_RejectsAccess()
    {
        // Arrange: chuẩn bị grant cho quản trị viên A và đăng nhập quản trị viên B.
        var (request, admin) = Request();
        var otherAdmin = new Staff { StaffId = Guid.NewGuid(), FullName = "Other", Position = "Administrator", Status = "active" };
        var grant = Grant(request, admin.StaffId, Now.AddMinutes(5));
        SetupAdministrator(otherAdmin);
        _access.Setup(x => x.GetGrantAsync(grant.EvidenceAccessGrantId, It.IsAny<CancellationToken>())).ReturnsAsync(grant);

        // Act: B yêu cầu xem bằng chứng qua grant của A.
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => Service().ViewEvidenceAccessAsync(
            otherAdmin.StaffId, grant.EvidenceAccessGrantId, request.Items.First().EvidenceId));

        // Assert: báo cấm và không tải bằng chứng.
        _access.Verify(x => x.GetEvidenceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // Mục đích: xuất bằng chứng khi grant còn hiệu lực và có quyền export.
    [TestMethod]
    [TestCategory("UT231-01")]
    public async Task UT231_01_ExportEvidenceAccessAsync_ActiveGrant_ReturnsZipWithManifest()
    {
        // Arrange: chuẩn bị grant, bằng chứng, file và kho tải giả lập.
        var (request, admin) = Request();
        var grant = Grant(request, admin.StaffId, Now.AddMinutes(5));
        grant.Permissions = ["view", "export"];
        var evidenceId = request.Items.Single().EvidenceId;
        var attachmentId = Guid.NewGuid();
        var storedFileName = $"{new string('a', 32)}.jpg";
        var row = new Evidence
        {
            EvidenceId = evidenceId,
            OwnerUserId = request.TargetUserId,
            EvidenceGroupId = Guid.NewGuid(),
            VersionNumber = 1,
            VersionStatus = "active",
            EvidenceTitle = "Incident photo",
            CreatedAt = Now.AddHours(-1),
            Attachments = [new EvidenceAttachment
            {
                EvidenceAttachmentId = attachmentId,
                EvidenceId = evidenceId,
                MediaType = "image/jpeg",
                FileUrl = $"/api/evidence/file/{storedFileName}",
                FileSizeBytes = 4,
                SortOrder = 1,
                CreatedAt = Now.AddHours(-1)
            }]
        };
        SetupAdministrator(admin);
        _access.Setup(x => x.GetGrantAsync(grant.EvidenceAccessGrantId, It.IsAny<CancellationToken>())).ReturnsAsync(grant);
        _access.Setup(x => x.GetEvidenceAsync(request.TargetUserId, evidenceId, It.IsAny<CancellationToken>())).ReturnsAsync(row);
        _files.Setup(x => x.DownloadAsync(request.TargetUserId, storedFileName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EvidenceFileContent([1, 2, 3, 4], "image/jpeg"));

        // Act: xuất bằng chứng ra một tệp ZIP.
        var result = await Service().ExportEvidenceAccessAsync(admin.StaffId, grant.EvidenceAccessGrantId);

        // Assert: ZIP chứa manifest, metadata và đúng nội dung file đính kèm.
        Assert.AreEqual("application/zip", result.ContentType);
        StringAssert.EndsWith(result.FileName, ".zip");
        using var stream = new MemoryStream(result.Bytes);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        Assert.IsNotNull(archive.GetEntry("manifest.json"));
        var info = archive.GetEntry("evidence-01_Incident-photo/evidence-info.txt");
        Assert.IsNotNull(info);
        using (var reader = new StreamReader(info.Open()))
        {
            var text = await reader.ReadToEndAsync();
            StringAssert.Contains(text, "Title: Incident photo");
            StringAssert.Contains(text, "Description: No description");
            StringAssert.Contains(text, $"Evidence ID: {evidenceId}");
        }
        var attachment = archive.Entries.Single(x => x.Name.EndsWith(".jpg", StringComparison.Ordinal));
        using var attachmentStream = attachment.Open();
        using var copy = new MemoryStream();
        await attachmentStream.CopyToAsync(copy);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, copy.ToArray());
    }

    // Mục đích: từ chối xuất bằng chứng nếu grant chỉ cho xem.
    [TestMethod]
    [TestCategory("UT231-02")]
    public async Task UT231_02_ExportEvidenceAccessAsync_MissingPermission_RejectsExport()
    {
        // Arrange: chuẩn bị grant còn hiệu lực nhưng thiếu quyền export.
        var (request, admin) = Request();
        var grant = Grant(request, admin.StaffId, Now.AddMinutes(5));
        SetupAdministrator(admin);
        _access.Setup(x => x.GetGrantAsync(grant.EvidenceAccessGrantId, It.IsAny<CancellationToken>())).ReturnsAsync(grant);

        // Act: yêu cầu xuất bằng chứng.
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() =>
            Service().ExportEvidenceAccessAsync(admin.StaffId, grant.EvidenceAccessGrantId));

        // Assert: báo cấm và không tải bằng chứng.
        _access.Verify(x => x.GetEvidenceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT233-01")]
    public async Task UT233_01_RevokeEvidenceAccessReviewAsync_Owner_RevokesActiveGrant()
    {
        // Arrange: chủ bằng chứng đã cấp quyền còn hiệu lực cho quản trị viên.
        var (request, admin) = Request();
        var grant = Grant(request, admin.StaffId, Now.AddMinutes(5));
        _access.Setup(x => x.GetGrantAsync(grant.EvidenceAccessGrantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(grant);

        // Act: chủ sở hữu thu hồi quyền truy cập.
        await Service().RevokeEvidenceAccessReviewAsync(request.TargetUserId, grant.EvidenceAccessGrantId);

        // Assert: grant bị thu hồi và ghi thời điểm thu hồi.
        Assert.AreEqual("revoked", grant.Status);
        Assert.AreEqual(Now, grant.RevokedAt);
    }

    [TestMethod]
    [TestCategory("UT233-02")]
    public async Task UT233_02_RevokeEvidenceAccessReviewAsync_ForeignUser_RejectsWithoutMutation()
    {
        // Arrange: quyền truy cập thuộc người dùng khác.
        var (request, admin) = Request();
        var grant = Grant(request, admin.StaffId, Now.AddMinutes(5));
        _access.Setup(x => x.GetGrantAsync(grant.EvidenceAccessGrantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(grant);

        // Act/Assert: người lạ bị từ chối và grant vẫn còn hiệu lực.
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => Service()
            .RevokeEvidenceAccessReviewAsync(Guid.NewGuid(), grant.EvidenceAccessGrantId));
        Assert.AreEqual("active", grant.Status);
        Assert.IsNull(grant.RevokedAt);
    }

    private EvidenceAccessService Service() => new(_access.Object, _evidence.Object, _users.Object, _staff.Object,
        _tokens.Object, new InlineUnitOfWork(), _hasher.Object, _files.Object,
        _notifications.Object, _realtime.Object, new FixedTimeProvider(Now), _logger.Object);

    private void SetupAdministrator(Staff admin) => _staff
        .Setup(x => x.FirstOrDefaultAsync(It.IsAny<Expression<Func<Staff, bool>>>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync(admin);

    private static (EvidenceAccessRequest Request, Staff Admin) Request()
    {
        var admin = new Staff { StaffId = Guid.NewGuid(), FullName = "Admin", Position = "Administrator", Status = "active" };
        var request = new EvidenceAccessRequest
        {
            EvidenceAccessRequestId = Guid.NewGuid(), RequestedByStaffId = admin.StaffId, TargetUserId = Guid.NewGuid(),
            Reason = "Incident review", ScopeType = "items", RequestedPermissions = ["view", "export"], Status = "pending",
            CreatedAt = Now.AddMinutes(-1), RequestExpiresAt = Now.AddHours(1),
            Items = [new EvidenceAccessRequestItem { EvidenceAccessRequestItemId = Guid.NewGuid(), EvidenceId = Guid.NewGuid() }]
        };
        return (request, admin);
    }

    private static AuthToken Token(EvidenceAccessRequest request) => new()
    {
        TokenId = Guid.NewGuid(), AppUserId = request.TargetUserId, ContextId = request.EvidenceAccessRequestId,
        Purpose = AuthConstants.EvidenceAccessApprovalPurpose, TokenHash = new('a', 64), CreatedAt = Now,
        ExpiresAt = Now.AddMinutes(5)
    };

    private static EvidenceAccessGrant Grant(EvidenceAccessRequest request, Guid adminId, DateTime expiresAt)
    {
        var grant = new EvidenceAccessGrant
        {
            EvidenceAccessGrantId = Guid.NewGuid(), EvidenceAccessRequestId = request.EvidenceAccessRequestId,
            GrantedToStaffId = adminId, TargetUserId = request.TargetUserId, Permissions = ["view"],
            GrantedAt = Now.AddMinutes(-1), ExpiresAt = expiresAt, Status = "active", Request = request
        };
        request.Status = "approved"; request.Grant = grant;
        return grant;
    }

    private sealed class InlineUnitOfWork : IAuthUnitOfWork
    {
        public Task<T> ExecuteAsync<T>(string lockKey, Func<CancellationToken, Task<T>> operation,
            CancellationToken cancellationToken = default) => operation(cancellationToken);
    }

    private sealed class FixedTimeProvider(DateTime value) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(value);
    }
}

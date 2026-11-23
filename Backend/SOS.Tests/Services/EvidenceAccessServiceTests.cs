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

    [TestMethod]
    public async Task IssueEvidenceAccessReviewOtp_ReturnsCodeToAuthenticatedApp()
    {
        var (request, _) = Request();
        AuthToken? added = null;
        _access.Setup(x => x.GetRequestAsync(request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(request);
        _hasher.Setup(x => x.HashOtp(It.IsAny<Guid>(), AuthConstants.EvidenceAccessApprovalPurpose, It.IsAny<string>()))
            .Returns("hashed-otp");
        _tokens.Setup(x => x.AddAsync(It.IsAny<AuthToken>(), It.IsAny<CancellationToken>()))
            .Callback<AuthToken, CancellationToken>((token, _) => added = token);

        var response = await Service().IssueEvidenceAccessReviewOtpAsync(request.TargetUserId, request.EvidenceAccessRequestId);

        Assert.IsTrue(response.Otp.Length == 6 && response.Otp.All(char.IsAsciiDigit));
        Assert.AreEqual(Now.AddMinutes(5), response.ExpiresAt);
        Assert.IsNotNull(added);
        Assert.AreEqual("hashed-otp", added.TokenHash);
        Assert.AreEqual(request.EvidenceAccessRequestId, added.ContextId);
    }

    [TestMethod]
    public async Task ApproveEvidenceAccessReview_WrongOtp_DoesNotCreateGrant()
    {
        var (request, _) = Request();
        var token = Token(request);
        _access.Setup(x => x.GetRequestAsync(request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(request);
        _tokens.Setup(x => x.FindLatestByContextAsync(request.TargetUserId, AuthConstants.EvidenceAccessApprovalPurpose,
            request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(token);
        _hasher.Setup(x => x.VerifyOtp(token.TokenId, token.Purpose, "111111", token.TokenHash)).Returns(false);

        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().ApproveEvidenceAccessReviewAsync(
            request.TargetUserId, request.EvidenceAccessRequestId, new ApproveEvidenceAccessRequest("111111")));

        _access.Verify(x => x.AddGrantAsync(It.IsAny<EvidenceAccessGrant>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.AreEqual(1, token.AttemptCount);
    }

    [TestMethod]
    public async Task ApproveEvidenceAccessReview_CorrectOtp_CreatesOneGrantBoundToRequestAndAdmin()
    {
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

        var response = await Service().ApproveEvidenceAccessReviewAsync(request.TargetUserId, request.EvidenceAccessRequestId,
            new ApproveEvidenceAccessRequest("123456"));

        Assert.IsNotNull(added);
        Assert.AreEqual(request.RequestedByStaffId, added.GrantedToStaffId);
        Assert.AreEqual(request.TargetUserId, added.TargetUserId);
        Assert.AreEqual(Now.AddMinutes(15), added.ExpiresAt);
        Assert.AreEqual("approved", request.Status);
        Assert.AreEqual(Now, token.UsedAt);
        Assert.AreEqual(added.EvidenceAccessGrantId, response.GrantId);
        _access.Verify(x => x.AddGrantAsync(It.IsAny<EvidenceAccessGrant>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task ApproveEvidenceAccessReview_RequestOwnedByAnotherUser_IsForbiddenBeforeOtpCheck()
    {
        var (request, _) = Request();
        _access.Setup(x => x.GetRequestAsync(request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(request);

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => Service().ApproveEvidenceAccessReviewAsync(
            Guid.NewGuid(), request.EvidenceAccessRequestId, new ApproveEvidenceAccessRequest("123456")));

        _tokens.Verify(x => x.FindLatestByContextAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task ApproveEvidenceAccessReview_ExpiredOtp_DoesNotCreateGrant()
    {
        var (request, _) = Request();
        var token = Token(request); token.ExpiresAt = Now;
        _access.Setup(x => x.GetRequestAsync(request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(request);
        _tokens.Setup(x => x.FindLatestByContextAsync(request.TargetUserId, AuthConstants.EvidenceAccessApprovalPurpose,
            request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(token);

        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().ApproveEvidenceAccessReviewAsync(
            request.TargetUserId, request.EvidenceAccessRequestId, new ApproveEvidenceAccessRequest("123456")));

        _access.Verify(x => x.AddGrantAsync(It.IsAny<EvidenceAccessGrant>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task ApproveEvidenceAccessReview_RepeatedCall_CannotCreateSecondGrant()
    {
        var (request, admin) = Request();
        var token = Token(request);
        _access.Setup(x => x.GetRequestAsync(request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(request);
        _tokens.Setup(x => x.FindLatestByContextAsync(request.TargetUserId, AuthConstants.EvidenceAccessApprovalPurpose,
            request.EvidenceAccessRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(token);
        _hasher.Setup(x => x.VerifyOtp(token.TokenId, token.Purpose, "123456", token.TokenHash)).Returns(true);
        _access.Setup(x => x.AddGrantAsync(It.IsAny<EvidenceAccessGrant>(), It.IsAny<CancellationToken>()))
            .Callback<EvidenceAccessGrant, CancellationToken>((grant, _) => request.Grant = grant);
        _staff.Setup(x => x.FirstOrDefaultAsync(It.IsAny<Expression<Func<Staff, bool>>>(), It.IsAny<CancellationToken>())).ReturnsAsync(admin);

        await Service().ApproveEvidenceAccessReviewAsync(request.TargetUserId, request.EvidenceAccessRequestId, new ApproveEvidenceAccessRequest("123456"));
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().ApproveEvidenceAccessReviewAsync(
            request.TargetUserId, request.EvidenceAccessRequestId, new ApproveEvidenceAccessRequest("123456")));

        _access.Verify(x => x.AddGrantAsync(It.IsAny<EvidenceAccessGrant>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task ViewEvidenceAccess_ExpiredGrant_IsForbiddenEvenWhenStoredStatusIsActive()
    {
        var (request, admin) = Request();
        var grant = Grant(request, admin.StaffId, Now.AddSeconds(-1));
        SetupAdministrator(admin);
        _access.Setup(x => x.GetGrantAsync(grant.EvidenceAccessGrantId, It.IsAny<CancellationToken>())).ReturnsAsync(grant);

        var error = await Assert.ThrowsExactlyAsync<ForbiddenException>(() => Service().ViewEvidenceAccessAsync(
            admin.StaffId, grant.EvidenceAccessGrantId, request.Items.First().EvidenceId));

        StringAssert.Contains(error.Message, "expired");
        _access.Verify(x => x.GetEvidenceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task ViewEvidenceAccess_EvidenceOutsideApprovedScope_IsForbidden()
    {
        var (request, admin) = Request();
        var grant = Grant(request, admin.StaffId, Now.AddMinutes(5));
        SetupAdministrator(admin);
        _access.Setup(x => x.GetGrantAsync(grant.EvidenceAccessGrantId, It.IsAny<CancellationToken>())).ReturnsAsync(grant);

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => Service().ViewEvidenceAccessAsync(
            admin.StaffId, grant.EvidenceAccessGrantId, Guid.NewGuid()));

        _access.Verify(x => x.GetEvidenceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task ViewEvidenceAccess_AnotherAdministratorCannotUseGrant()
    {
        var (request, admin) = Request();
        var otherAdmin = new Staff { StaffId = Guid.NewGuid(), FullName = "Other", Position = "Administrator", Status = "active" };
        var grant = Grant(request, admin.StaffId, Now.AddMinutes(5));
        SetupAdministrator(otherAdmin);
        _access.Setup(x => x.GetGrantAsync(grant.EvidenceAccessGrantId, It.IsAny<CancellationToken>())).ReturnsAsync(grant);

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => Service().ViewEvidenceAccessAsync(
            otherAdmin.StaffId, grant.EvidenceAccessGrantId, request.Items.First().EvidenceId));

        _access.Verify(x => x.GetEvidenceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task ExportEvidenceAccess_ActiveGrant_ReturnsOneZipWithAllAttachmentsAndManifest()
    {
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

        var result = await Service().ExportEvidenceAccessAsync(admin.StaffId, grant.EvidenceAccessGrantId);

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

    [TestMethod]
    public async Task ExportEvidenceAccess_GrantWithoutExportPermission_IsForbidden()
    {
        var (request, admin) = Request();
        var grant = Grant(request, admin.StaffId, Now.AddMinutes(5));
        SetupAdministrator(admin);
        _access.Setup(x => x.GetGrantAsync(grant.EvidenceAccessGrantId, It.IsAny<CancellationToken>())).ReturnsAsync(grant);

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() =>
            Service().ExportEvidenceAccessAsync(admin.StaffId, grant.EvidenceAccessGrantId));

        _access.Verify(x => x.GetEvidenceAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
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

using System.Linq.Expressions;
using System.Reflection;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using SOS.API.Extensions;
using Microsoft.AspNetCore.Authorization;
using Moq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.API.Controllers;
using SOS.BLL.DTOs.Account;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Validators;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class AccountServiceTests
{
    private readonly List<AppUser> _users = [];
    private readonly List<Staff> _staff = [];
    private readonly List<LoginDevice> _devices = [];
    private readonly List<AuthToken> _tokens = [];
    private bool _registrationChallengeRevokedWithAccountUpdate;
    private readonly Work _work = new();
    private readonly Mock<ISupporterPerformanceRepository> _performance = new();
    private AccountService Service(TimeProvider? timeProvider = null) => new(
        Repo<AppUser, IUserRepository>(_users), Repo<Staff, IStaffRepository>(_staff), new Hasher(),
        Repo<LoginDevice, ILoginDeviceRepository>(_devices), Repo<AuthToken, IAuthTokenRepository>(_tokens, _registrationChallengeRevokedWithAccountUpdate), _work, timeProvider ?? TimeProvider.System,
        new AccountListRequestValidator(), new CreateAccountRequestValidator(), new UpdateAccountBasicInfoRequestValidator(),
        new UpdateAccountStatusRequestValidator(), _performance.Object);
    private static TInterface Repo<TEntity, TInterface>(List<TEntity> items, bool registrationChallengeRevokedWithAccountUpdate = false) where TEntity : class where TInterface : class
    {
        var proxy = DispatchProxy.Create<TInterface, RepositoryProxy<TEntity>>();
        var repository = (RepositoryProxy<TEntity>)(object)proxy;
        repository.Items = items;
        repository.RegistrationChallengeRevokedWithAccountUpdate = registrationChallengeRevokedWithAccountUpdate;
        return proxy;
    }
    private AppUser AddUser(string name = "User", string email = "user@example.com", string status = "active",
        string? code = null, string role = "Customer")
    {
        var user = new AppUser { AppUserId = Guid.NewGuid(), ConnectionCode = code ?? Guid.NewGuid().ToString("N"), FullName = name,
            Email = email, PhoneNumber = "0912345678", Status = status, UserType = role, PasswordHash = "old", EmailVerifiedAt = DateTime.UtcNow };
        _users.Add(user);
        _devices.Add(new LoginDevice { AppUserId = user.AppUserId, LoginDeviceId = Guid.NewGuid() });
        _tokens.Add(new AuthToken { TokenId = Guid.NewGuid(), AppUserId = user.AppUserId, Purpose = "password_reset" });
        return user;
    }
    private Staff AddStaff(string code, string name, string email, string status = "active", string role = "Dispatcher")
    {
        var staff = new Staff
        {
            StaffId = Guid.NewGuid(), StaffCode = code, FullName = name, Email = email,
            PhoneNumber = "0912345678", Status = status, Position = role, PasswordHash = "old"
        };
        _staff.Add(staff);
        return staff;
    }
    [TestMethod]
    [TestCategory("UT016-12")]
    public async Task UT016_12_CreateAccountAsync_NewUser_InitializesCredibilityTo100()
    {
        // Arrange: Chuẩn bị tạo tài khoản người dùng hợp lệ.
        // Act: Gọi CreateAccountAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh đặt điểm uy tín ban đầu bằng 100.
        await Service().CreateAccountAsync(Create("User", "Customer", "StrongPass1!"));
        Assert.AreEqual(100, _users.Single().CredibilityScore);
    }

    [TestMethod]
    [TestCategory("UT206-01")]
    public async Task UT206_01_PromoteToSupporterAsync_PromoteCustomerChangesRoleAndRevokesOldSessions_PromoteCustomerChangesRoleAndRevokesOldSessions()
    {
        var user = AddUser(); user.CredibilityScore = 73;
        var result = await Service().PromoteToSupporterAsync(user.ConnectionCode);
        Assert.IsNotNull(result); Assert.IsTrue(result.Changed);
        Assert.AreEqual("Supporter", user.UserType); Assert.AreEqual("active", user.SupporterStatus);
        Assert.AreEqual(73, user.CredibilityScore);
        _performance.Verify(repository => repository.InitializePointsIfMissingAsync(
            user.AppUserId, 80, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.IsTrue(_devices.All(d => d.RevokedAt is not null));
    }

    [TestMethod]
    [TestCategory("UT206-08")]
    public async Task UT206_08_PromoteToSupporterAsync_PromoteSupporterRetryDoesNotResetPointsOrSupporterStatus_PromoteSupporterRetryDoesNotResetPointsOrSupporterStatus()
    {
        var user = AddUser(role: "Supporter"); user.SupporterStatus = "suspended";
        user.SupporterPerformance = new() { CurrentSupportPoints = 42 };
        var result = await Service().PromoteToSupporterAsync(user.ConnectionCode);
        Assert.IsNotNull(result); Assert.IsFalse(result.Changed);
        Assert.AreEqual(42, user.SupporterPerformance.CurrentSupportPoints);
        Assert.AreEqual("suspended", user.SupporterStatus);
        _performance.VerifyNoOtherCalls();
        Assert.IsTrue(_devices.All(d => d.RevokedAt is null));
    }

    [TestMethod]
    [TestCategory("UT206-07")]
    public async Task UT206_07_PromoteToSupporterAsync_PromoteSupporterDemotedCustomerMustUseReinstatementWorkflow_PromoteSupporterDemotedCustomerMustUseReinstatementWorkflow()
    {
        var user = AddUser(role: "Customer");
        user.SupporterStatus = "demoted";

        await Assert.ThrowsExactlyAsync<SOS.BLL.Exceptions.ConflictException>(() =>
            Service().PromoteToSupporterAsync(user.ConnectionCode));

        Assert.AreEqual("Customer", user.UserType);
        Assert.AreEqual("demoted", user.SupporterStatus);
    }

    [TestMethod]
    [DataRow("pending", DisplayName = "UT206_05_PromoteToSupporterAsync_PromoteCustomerRejectsInactiveAccountPending_PromoteCustomerRejectsInactiveAccount")]
    [DataRow("suspended", DisplayName = "UT206_06_PromoteToSupporterAsync_PromoteCustomerRejectsInactiveAccountSuspended_PromoteCustomerRejectsInactiveAccount")]
    [DataRow("inactive", DisplayName = "UT206_04_PromoteToSupporterAsync_PromoteCustomerRejectsInactiveAccountInactive_PromoteCustomerRejectsInactiveAccount")]
    [DataRow("deleted", DisplayName = "UT206_03_PromoteToSupporterAsync_PromoteCustomerRejectsInactiveAccountDeleted_PromoteCustomerRejectsInactiveAccount")]
    public async Task PromoteCustomer_RejectsInactiveAccount(string status)
    {
        var user = AddUser(status: status);
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().PromoteToSupporterAsync(user.ConnectionCode));
        Assert.AreEqual("Customer", user.UserType);
    }

    [TestMethod]
    [TestCategory("UT206-02")]
    public async Task UT206_02_PromoteToSupporterAsync_PromoteCustomerMissingAccountReturnsNull_PromoteCustomerMissingAccountReturnsNull()
    {
        Assert.IsNull(await Service().PromoteToSupporterAsync("missing"));
    }

    private static CreateAccountRequest Create(string type = "Staff", string role = "Dispatcher", string password = "123456") => new()
    { AccountType = type, Role = role, Password = password, FullName = " Test ", Email = " STAFF@Example.com ", PhoneNumber = "0912345678" };

    // UT016-01 (Normal): valid STAFF creation normalizes identity, hashes the password, and sets staff defaults.
    [TestMethod]
    [TestCategory("UT016-01")]
    public async Task UT016_01_CreateAccountAsync_ValidStaff_NormalizesIdentityAndStoresHash()
    {
        // Chức năng và mục đích: tạo tài khoản Staff hợp lệ và chuẩn hóa thông tin định danh.
        // Arrange: Staff Dispatcher với mật khẩu hợp lệ. Act: tạo tài khoản. Assert: trạng thái pending, thông tin chuẩn hóa và mật khẩu được băm.
        var now = new DateTimeOffset(2026, 10, 28, 9, 0, 0, TimeSpan.Zero);
        var request = Create(password: "Temporary1!");

        var result = await Service(new FixedTimeProvider(now)).CreateAccountAsync(request);

        Assert.AreEqual(1, _staff.Count);
        var staff = _staff.Single();
        Assert.AreNotEqual(Guid.Empty, staff.StaffId);
        Assert.IsTrue(staff.StaffCode.StartsWith("STF-", StringComparison.Ordinal));
        Assert.AreEqual(10, staff.StaffCode.Length);
        Assert.AreEqual("staff@example.com", result.Email);
        Assert.AreEqual("Test", result.FullName);
        Assert.AreEqual("0912345678", result.PhoneNumber);
        Assert.AreEqual("Dispatcher", result.Role);
        Assert.AreEqual("pending", result.Status);
        Assert.AreEqual("Staff", result.AccountType);
        Assert.AreEqual(staff.StaffId, result.Id);
        Assert.AreEqual(staff.StaffCode, result.Code);
        Assert.AreEqual(now.UtcDateTime, result.JoinedAt);
        Assert.AreEqual("hashed:Temporary1!", staff.PasswordHash);
        Assert.AreEqual(now.UtcDateTime, staff.CreatedAt);
        Assert.AreEqual(now.UtcDateTime, staff.UpdatedAt);
        Assert.IsNull(staff.EmailVerifiedAt);
        Assert.IsTrue(staff.MustChangePassword);
        Assert.AreEqual("staff", request.AccountType);
        Assert.AreEqual("staff@example.com", request.Email);
        Assert.AreEqual("Test", request.FullName);
        Assert.AreEqual("0912345678", request.PhoneNumber);
        Assert.AreEqual(1, _work.Commits);
        Assert.AreEqual("auth:registration:staff@example.com", _work.LastKey);
        Assert.IsNull(typeof(AccountDetailResponse).GetProperty("PasswordHash"));
    }

    // UT016-02 (Normal): valid USER creation applies shared password policy and initializes USER defaults.
    [TestMethod]
    [TestCategory("UT016-02")]
    public async Task UT016_02_CreateAccountAsync_CreateUserRequiresSharedPasswordPolicyAndMatchingRole_CreateUserRequiresSharedPasswordPolicyAndMatchingRole()
    {
        var now = new DateTimeOffset(2026, 10, 28, 10, 0, 0, TimeSpan.Zero);
        var request = Create("User", "Supporter", "Str0ng!Pass");

        var result = await Service(new FixedTimeProvider(now)).CreateAccountAsync(request);

        Assert.AreEqual(1, _users.Count);
        var user = _users.Single();
        Assert.AreNotEqual(Guid.Empty, user.AppUserId);
        Assert.AreEqual(8, user.ConnectionCode.Length);
        Assert.IsTrue(user.ConnectionCode.All(character => char.IsDigit(character) || character is >= 'A' and <= 'F'));
        Assert.AreEqual(user.AppUserId, result.Id);
        Assert.AreEqual(user.ConnectionCode, result.Code);
        Assert.AreEqual("Test", result.FullName);
        Assert.AreEqual("staff@example.com", result.Email);
        Assert.AreEqual("0912345678", result.PhoneNumber);
        Assert.AreEqual("Supporter", result.Role);
        Assert.AreEqual("pending", result.Status);
        Assert.AreEqual("User", result.AccountType);
        Assert.AreEqual(now.UtcDateTime, result.JoinedAt);
        Assert.AreEqual("hashed:Str0ng!Pass", user.PasswordHash);
        Assert.AreEqual(now.UtcDateTime, user.CreatedAt);
        Assert.AreEqual(now.UtcDateTime, user.UpdatedAt);
        Assert.AreEqual(now.UtcDateTime, user.SosSettingsUpdatedAt);
        Assert.IsNull(user.EmailVerifiedAt);
        Assert.AreEqual("I am in danger. Please help me!", user.ContentTemplate);
        Assert.AreEqual(5, user.CountdownSeconds);
        Assert.IsFalse(user.AutoRecordEvidence);
        Assert.IsTrue(user.NotifyContacts);
        Assert.IsFalse(user.NotifySafetyCircle);
        Assert.IsTrue(user.UseContactSettings);
        Assert.AreEqual(1, _work.Commits);
        Assert.AreEqual("auth:registration:staff@example.com", _work.LastKey);
        Assert.IsNull(typeof(AccountDetailResponse).GetProperty("PasswordHash"));
    }

    // UT016-03 (Abnormal): USER password that does not satisfy the shared policy is rejected.
    [TestMethod]
    [TestCategory("UT016-03")]
    public async Task UT016_03_CreateAccountAsync_CreateAccountWeakUserPasswordThrowsWithoutWriting_CreateAccountWeakUserPasswordThrowsWithoutWriting()
    {
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().CreateAccountAsync(Create("User", "Customer", "123456")));

        Assert.AreEqual(PasswordPolicy.RequirementMessage, exception.Message);
        Assert.AreEqual(0, _users.Count);
        Assert.AreEqual(0, _staff.Count);
        Assert.AreEqual(0, _work.Commits);
    }

    // UT016-04 (Abnormal): a role that does not belong to the selected account type is rejected.
    [TestMethod]
    [TestCategory("UT016-04")]
    public async Task UT016_04_CreateAccountAsync_CreateAccountRoleMismatchThrowsWithoutWriting_CreateAccountRoleMismatchThrowsWithoutWriting()
    {
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().CreateAccountAsync(Create("User", "Administrator", "Str0ng!Pass")));

        Assert.AreEqual("Role does not match the account type.", exception.Message);
        Assert.AreEqual(0, _users.Count);
        Assert.AreEqual(0, _staff.Count);
        Assert.AreEqual(0, _work.Commits);
    }

    // UT016-05 (Abnormal): unsupported account type is rejected before the transaction.
    [TestMethod]
    [TestCategory("UT016-05")]
    public async Task UT016_05_CreateAccountAsync_CreateAccountInvalidAccountTypeThrowsWithoutWriting_CreateAccountInvalidAccountTypeThrowsWithoutWriting()
    {
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().CreateAccountAsync(Create("Partner", "Customer", "Str0ng!Pass")));

        Assert.AreEqual("Invalid account type.", exception.Message);
        Assert.AreEqual(0, _users.Count);
        Assert.AreEqual(0, _staff.Count);
        Assert.AreEqual(0, _work.Commits);
    }

    // UT016-06 (Abnormal): invalid profile fields are rejected together before hashing or persistence.
    [TestMethod]
    [TestCategory("UT016-06")]
    public async Task UT016_06_CreateAccountAsync_CreateAccountInvalidProfileThrowsWithoutWriting_CreateAccountInvalidProfileThrowsWithoutWriting()
    {
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().CreateAccountAsync(new CreateAccountRequest
            {
                AccountType = "Staff", Role = "Dispatcher", Password = "123456",
                FullName = "   ", Email = "not-an-email", PhoneNumber = "abc"
            }));

        Assert.AreEqual("Full name must contain 1 to 150 characters.", exception.Message);
        CollectionAssert.AreEqual(new[]
        {
            "Full name must contain 1 to 150 characters.",
            "Email is not valid.",
            "Phone number is not valid."
        }, exception.Errors.ToArray());
        Assert.AreEqual(0, _users.Count);
        Assert.AreEqual(0, _staff.Count);
        Assert.AreEqual(0, _work.Commits);
    }

    // UT016-08 (Abnormal): phone uniqueness is evaluated after removing spaces.
    [TestMethod]
    [TestCategory("UT016-07")]
    public async Task UT016_07_CreateAccountAsync_CreateAccountNormalizedDuplicatePhoneThrowsWithoutWriting_CreateAccountNormalizedDuplicatePhoneThrowsWithoutWriting()
    {
        AddUser("Existing User", "existing@example.com", code: "U001");

        var exception = await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            Service().CreateAccountAsync(new CreateAccountRequest
            {
                AccountType = "User", Role = "Customer", Password = "Str0ng!Pass",
                FullName = "New User", Email = "new@example.com", PhoneNumber = "091 234 5678"
            }));

        Assert.AreEqual("Email or phone number is already registered.", exception.Message);
        Assert.AreEqual(1, _users.Count);
        Assert.AreEqual(0, _staff.Count);
        Assert.AreEqual(0, _work.Commits);
    }

    // UT016-10 (Boundary): STAFF temporary password exactly at the six-character minimum is accepted.
    [TestMethod]
    [TestCategory("UT016-08")]
    public async Task UT016_08_CreateAccountAsync_CreateAccountStaffPasswordAtMinimumLengthSucceeds_CreateAccountStaffPasswordAtMinimumLengthSucceeds()
    {
        var result = await Service().CreateAccountAsync(Create("Staff", "Dispatcher", "123456"));

        Assert.AreEqual("Staff", result.AccountType);
        Assert.AreEqual("hashed:123456", _staff.Single().PasswordHash);
        Assert.IsTrue(_staff.Single().MustChangePassword);
        Assert.AreEqual(1, _staff.Count);
        Assert.AreEqual(1, _work.Commits);
    }

    // UT016-13 (Abnormal): STAFF temporary password below six characters is rejected.
    [TestMethod]
    [TestCategory("UT016-11")]
    public async Task UT016_11_CreateAccountAsync_CreateAccountStaffPasswordBelowMinimumThrowsWithoutWriting_CreateAccountStaffPasswordBelowMinimumThrowsWithoutWriting()
    {
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().CreateAccountAsync(Create("Staff", "Dispatcher", "12345")));

        Assert.AreEqual("Staff password must contain at least 6 characters.", exception.Message);
        Assert.AreEqual(0, _users.Count);
        Assert.AreEqual(0, _staff.Count);
        Assert.AreEqual(0, _work.Commits);
    }

    // UT016-11 (Boundary): FullName exactly at the 150-character maximum is accepted.
    [TestMethod]
    [TestCategory("UT016-09")]
    public async Task UT016_09_CreateAccountAsync_CreateAccountFullNameAtMaximumLengthSucceeds_CreateAccountFullNameAtMaximumLengthSucceeds()
    {
        var maximumName = new string('N', 150);
        var request = new CreateAccountRequest
        {
            AccountType = "User", Role = "Customer", Password = "Str0ng!Pass",
            FullName = maximumName, Email = "maximum.name@example.com", PhoneNumber = "0912345678"
        };

        var result = await Service().CreateAccountAsync(request);

        Assert.AreEqual(150, result.FullName.Length);
        Assert.AreEqual(maximumName, result.FullName);
        Assert.AreEqual(maximumName, _users.Single().FullName);
        Assert.AreEqual(1, _users.Count);
        Assert.AreEqual(1, _work.Commits);
    }

    // UT016-12 (Boundary): a strong USER password exactly at the eight-character minimum is accepted.
    [TestMethod]
    [TestCategory("UT016-10")]
    public async Task UT016_10_CreateAccountAsync_CreateAccountUserPasswordAtMinimumLengthSucceeds_CreateAccountUserPasswordAtMinimumLengthSucceeds()
    {
        const string minimumPassword = "Aa1!aaaa";

        var result = await Service().CreateAccountAsync(Create("User", "Customer", minimumPassword));

        Assert.AreEqual(8, minimumPassword.Length);
        Assert.AreEqual("User", result.AccountType);
        Assert.AreEqual("hashed:Aa1!aaaa", _users.Single().PasswordHash);
        Assert.AreEqual(1, _users.Count);
        Assert.AreEqual(1, _work.Commits);
    }

    // UT014-07 / UT016-07 (Abnormal): an email already used by another USER is rejected without writes.
    [TestMethod]
    // Thiết kế nghiệm thu: UTD-17.05-01, UTD-17.07-01.
    [TestCategory("UT205-01")]
    public async Task UT205_01_CreateAccountAsync_DuplicateIdentity_RejectsBeforeCommit()
    {
        // Arrange: Chuẩn bị tạo hoặc sửa tài khoản dùng dữ liệu định danh đã tồn tại.
        // Act: Gọi CreateAccountAsync / UpdateAccountBasicInfoAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối trước khi ghi.
        var user = AddUser();
        var createException = await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().CreateAccountAsync(new CreateAccountRequest
        { AccountType = "User", Role = "Customer", FullName = "Other", Email = "USER@EXAMPLE.COM", PhoneNumber = "0987654321", Password = "Str0ng! Pass" }));
        Assert.AreEqual("Email or phone number is already registered.", createException.Message);
        Assert.AreEqual(1, _users.Count);
        Assert.AreEqual(0, _work.Commits);
        var other = AddUser("Other", "other@example.com");
        var originalName = other.FullName;
        var originalPhone = other.PhoneNumber;
        var exception = await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().UpdateAccountBasicInfoAsync(other.ConnectionCode, "user",
            new UpdateAccountBasicInfoRequest { FullName = "Other", Email = user.Email, PhoneNumber = "0987654321" }));

        Assert.AreEqual("Email or phone number is already registered.", exception.Message);
        Assert.AreEqual("other@example.com", other.Email);
        Assert.AreEqual(originalName, other.FullName);
        Assert.AreEqual(originalPhone, other.PhoneNumber);
        Assert.AreEqual(2, _users.Count);
        Assert.AreEqual(0, _work.Commits);
    }
    // UT015-01 (Normal): suspending a USER updates status and revokes only that owner's credentials.
    [TestMethod]
    [TestCategory("UT015-01")]
    public async Task UT015_01_UpdateAccountStatusAsync_SuspendUser_RevokesOnlyOwnerCredentials()
    {
        // Chức năng và mục đích: khóa một tài khoản User và chỉ thu hồi phiên của chủ đó.
        // Arrange: hai User đang có phiên. Act: khóa User U001. Assert: U001 suspended, phiên và token của User khác giữ nguyên.
        var now = new DateTimeOffset(2026, 10, 28, 6, 0, 0, TimeSpan.Zero);
        var user = AddUser(code: "U001");
        var originalId = user.AppUserId;
        var originalEmail = user.Email;
        var originalPassword = user.PasswordHash;
        var originalRole = user.UserType;
        var foreign = AddUser("Foreign User", "foreign@example.com", code: "U002");
        _tokens.Add(new AuthToken { TokenId = Guid.NewGuid(), AppUserId = user.AppUserId, Purpose = "otp" });
        _tokens.Add(new AuthToken { TokenId = Guid.NewGuid(), AppUserId = user.AppUserId, Purpose = "email_verification" });

        var result = await Service(new FixedTimeProvider(now)).UpdateAccountStatusAsync(
            "U001", "USER", new UpdateAccountStatusRequest { Status = "SUSPENDED" });

        Assert.IsTrue(result);
        Assert.AreEqual("suspended", user.Status);
        Assert.AreEqual(now.UtcDateTime, user.UpdatedAt);
        Assert.AreEqual(originalId, user.AppUserId);
        Assert.AreEqual(originalEmail, user.Email);
        Assert.AreEqual(originalPassword, user.PasswordHash);
        Assert.AreEqual(originalRole, user.UserType);
        Assert.AreEqual((DateTime?)now.UtcDateTime, _devices.Single(d => d.AppUserId == user.AppUserId).RevokedAt);
        Assert.IsNull(_devices.Single(d => d.AppUserId == foreign.AppUserId).RevokedAt);
        Assert.IsTrue(_tokens.Where(t => t.AppUserId == user.AppUserId).All(t => t.UsedAt == now.UtcDateTime));
        Assert.IsTrue(_tokens.Where(t => t.AppUserId == foreign.AppUserId).All(t => t.UsedAt == null));
        Assert.AreEqual(1, _work.Commits);
        Assert.AreEqual($"auth:owner:{user.AppUserId:N}", _work.LastKey);
    }

    // Xóa mềm tài khoản: giữ bản ghi lịch sử và ẩn khỏi danh sách mặc định.
    [TestMethod]
    // Thiết kế nghiệm thu: UTD-17.08-01.
    [TestCategory("UT015-19")]
    public async Task UT015_19_UpdateAccountStatusAsync_ActiveUser_RetainsRecordAndRevokesSession()
    {
        // Chức năng và mục đích: xóa mềm User mà không xóa dữ liệu cần giữ.
        // Arrange: hai User active. Act: đánh dấu U001 deleted. Assert: chỉ phiên U001 bị thu hồi và danh sách mặc định ẩn U001.
        var now = new DateTimeOffset(2026, 10, 28, 6, 0, 0, TimeSpan.Zero);
        var target = AddUser(code: "U001");
        var other = AddUser("Other User", "other@example.com", code: "U002");
        var service = Service(new FixedTimeProvider(now));

        var changed = await service.UpdateAccountStatusAsync(
            "U001", "user", new UpdateAccountStatusRequest { Status = "deleted" });

        Assert.IsTrue(changed);
        Assert.AreEqual("deleted", target.Status);
        Assert.AreEqual(now.UtcDateTime, _devices.Single(device => device.AppUserId == target.AppUserId).RevokedAt);
        Assert.IsNull(_devices.Single(device => device.AppUserId == other.AppUserId).RevokedAt);
        Assert.AreEqual(1, _work.Commits);

        var visible = await service.GetAccountsAsync(new AccountListRequest());
        var deleted = await service.GetAccountsAsync(new AccountListRequest { Status = "deleted" });
        Assert.AreEqual(other.AppUserId, visible.Items.Single().Id);
        Assert.AreEqual(target.AppUserId, deleted.Items.Single().Id);
    }

    // UT015-02 (Normal): reactivating a verified USER does not revive credentials revoked by suspension.
    [TestMethod]
    [TestCategory("UT015-02")]
    public async Task UT015_02_UpdateAccountStatusAsync_SuspendAndRestoreDoNotReviveOldSessionsOrResetTokens_SuspendAndRestoreDoNotReviveOldSessionsOrResetTokens()
    {
        var suspendedAt = new DateTimeOffset(2026, 10, 28, 7, 0, 0, TimeSpan.Zero);
        var restoredAt = suspendedAt.AddMinutes(5);
        var user = AddUser(code: "U001");
        var verifiedAt = user.EmailVerifiedAt;
        var suspendResult = await Service(new FixedTimeProvider(suspendedAt)).UpdateAccountStatusAsync(
            user.ConnectionCode, "user", new() { Status = "suspended" });
        Assert.IsTrue(suspendResult);
        Assert.AreEqual((DateTime?)suspendedAt.UtcDateTime, _devices.Single().RevokedAt);
        Assert.AreEqual((DateTime?)suspendedAt.UtcDateTime, _tokens.Single().UsedAt);
        Assert.AreEqual($"auth:owner:{user.AppUserId:N}", _work.LastKey);

        var restoreResult = await Service(new FixedTimeProvider(restoredAt)).UpdateAccountStatusAsync(
            user.ConnectionCode, "user", new() { Status = "active" });

        Assert.IsTrue(restoreResult);
        Assert.AreEqual("active", user.Status);
        Assert.AreEqual(restoredAt.UtcDateTime, user.UpdatedAt);
        Assert.AreEqual(verifiedAt, user.EmailVerifiedAt);
        Assert.AreEqual((DateTime?)suspendedAt.UtcDateTime, _devices.Single().RevokedAt);
        Assert.AreEqual((DateTime?)suspendedAt.UtcDateTime, _tokens.Single().UsedAt);
        Assert.AreEqual(2, _work.Commits);
    }
    // UT014-01 (Normal): changing a USER email normalizes profile data and revokes only that owner's credentials.
    [TestMethod]
    [TestCategory("UT014-01")]
    public async Task UT014_01_UpdateAccountBasicInfoAsync_UserEmailChange_NormalizesAndRevokesCredentials()
    {
        // Chức năng và mục đích: sửa hồ sơ User khi email thay đổi.
        // Arrange: U001 và User khác có phiên. Act: đổi email và thông tin U001. Assert: dữ liệu chuẩn hóa, chỉ phiên U001 bị thu hồi.
        var now = new DateTimeOffset(2026, 10, 28, 2, 0, 0, TimeSpan.Zero);
        var user = AddUser(code: "U001");
        var originalId = user.AppUserId;
        var originalPassword = user.PasswordHash;
        var originalRole = user.UserType;
        var originalStatus = user.Status;
        var foreign = AddUser("Foreign User", "foreign@example.com", code: "U002");
        foreign.PhoneNumber = "0987654321";
        _tokens.Add(new AuthToken { TokenId = Guid.NewGuid(), AppUserId = user.AppUserId, Purpose = "otp" });
        _tokens.Add(new AuthToken { TokenId = Guid.NewGuid(), AppUserId = user.AppUserId, Purpose = "email_verification" });

        var result = await Service(new FixedTimeProvider(now)).UpdateAccountBasicInfoAsync(user.ConnectionCode, "USER", new()
        {
            FullName = " New Name ", Email = " NEW@EXAMPLE.COM ", PhoneNumber = "091 234 5678",
            DateOfBirth = new DateOnly(1990, 1, 2), Gender = "Female", Address = "New Address"
        });

        Assert.IsTrue(result);
        Assert.AreEqual("new@example.com", user.Email);
        Assert.AreEqual("New Name", user.FullName);
        Assert.AreEqual("0912345678", user.PhoneNumber);
        Assert.AreEqual((DateOnly?)new DateOnly(1990, 1, 2), user.DateOfBirth);
        Assert.AreEqual("Female", user.Gender);
        Assert.AreEqual("New Address", user.Address);
        Assert.AreEqual(now.UtcDateTime, user.UpdatedAt);
        Assert.IsNull(user.EmailVerifiedAt);
        Assert.AreEqual(originalId, user.AppUserId);
        Assert.AreEqual(originalPassword, user.PasswordHash);
        Assert.AreEqual(originalRole, user.UserType);
        Assert.AreEqual(originalStatus, user.Status);
        Assert.AreEqual((DateTime?)now.UtcDateTime, _devices.Single(d => d.AppUserId == user.AppUserId).RevokedAt);
        Assert.IsNull(_devices.Single(d => d.AppUserId == foreign.AppUserId).RevokedAt);
        Assert.IsTrue(_tokens.Where(t => t.AppUserId == user.AppUserId
            && new[] { "otp", "password_reset", "email_verification" }.Contains(t.Purpose))
            .All(t => t.UsedAt == now.UtcDateTime));
        Assert.IsTrue(_tokens.Where(t => t.AppUserId == foreign.AppUserId).All(t => t.UsedAt == null));
        Assert.AreEqual(1, _work.Commits);
        Assert.AreEqual($"auth:email-write|auth:owner:{user.AppUserId:N}", _work.LastKey);
    }
    // UT012-01 (Normal): default USER listing maps all public fields, sorts by code, and excludes deleted accounts.
    [TestMethod]
    [TestCategory("UT012-01")]
    public async Task UT012_01_GetAccountsAsync_DefaultUserList_SortsAndExcludesDeleted()
    {
        // Chức năng và mục đích: xem danh sách tài khoản User mặc định.
        // Arrange: hai User active và một User deleted. Act: đọc danh sách. Assert: sắp theo mã, ẩn deleted và không lộ mật khẩu.
        AddUser("Second User", "second@example.com", code: "U002");
        var first = AddUser("First Supporter", "first@example.com", code: "U001", role: "Supporter");
        AddUser("Deleted User", "deleted@example.com", "deleted", "U003");
        first.CredibilityScore = 87;
        first.EkycVerifications.Add(new EkycVerification
        {
            VerificationId = Guid.NewGuid(), AppUserId = first.AppUserId, Status = "approved"
        });
        first.SupporterPerformance = new SupporterPerformance
        {
            SupporterUserId = first.AppUserId, CurrentSupportPoints = 35
        };

        var result = await Service().GetAccountsAsync(new AccountListRequest());

        Assert.AreEqual(2, result.TotalCount);
        Assert.AreEqual(1, result.Page);
        Assert.AreEqual(20, result.PageSize);
        CollectionAssert.AreEqual(new[] { "U001", "U002" }, result.Items.Select(x => x.Code).ToArray());
        var mapped = result.Items[0];
        Assert.AreEqual(first.AppUserId, mapped.Id);
        Assert.AreEqual("First Supporter", mapped.FullName);
        Assert.AreEqual("first@example.com", mapped.Email);
        Assert.AreEqual("Supporter", mapped.Role);
        Assert.AreEqual("active", mapped.Status);
        Assert.AreEqual("User", mapped.AccountType);
        Assert.AreEqual((bool?)true, mapped.HasEkyc);
        Assert.AreEqual((int?)87, mapped.CredibilityScore);
        Assert.AreEqual((int?)35, mapped.SupportPoints);
        Assert.IsNull(typeof(AccountResponse).GetProperty("PasswordHash"));
    }

    // UT012-02 (Normal): STAFF listing uses the staff branch, maps staff fields, sorts by code, and excludes deleted staff.
    [TestMethod]
    [TestCategory("UT012-02")]
    public async Task UT012_02_GetAccountsAsync_GetAccountsStaffListMapsSortsAndExcludesDeletedByDefault_GetAccountsStaffListMapsSortsAndExcludesDeletedByDefault()
    {
        AddStaff("S002", "Second Staff", "second.staff@example.com", role: "MapModerator");
        var first = AddStaff("S001", "First Staff", "first.staff@example.com");
        AddStaff("S003", "Deleted Staff", "deleted.staff@example.com", "deleted");

        var result = await Service().GetAccountsAsync(new AccountListRequest { Type = "staff" });

        Assert.AreEqual(2, result.TotalCount);
        Assert.AreEqual(1, result.Page);
        Assert.AreEqual(20, result.PageSize);
        CollectionAssert.AreEqual(new[] { "S001", "S002" }, result.Items.Select(x => x.Code).ToArray());
        var mapped = result.Items[0];
        Assert.AreEqual(first.StaffId, mapped.Id);
        Assert.AreEqual("First Staff", mapped.FullName);
        Assert.AreEqual("first.staff@example.com", mapped.Email);
        Assert.AreEqual("Dispatcher", mapped.Role);
        Assert.AreEqual("active", mapped.Status);
        Assert.AreEqual("Staff", mapped.AccountType);
        Assert.IsNull(mapped.HasEkyc);
        Assert.IsNull(mapped.CredibilityScore);
        Assert.IsNull(mapped.SupportPoints);
        Assert.IsNull(typeof(AccountResponse).GetProperty("PasswordHash"));
    }

    // UT012-03 (Normal): all USER filters are combined and normalized search text treats quotes as data.
    [TestMethod]
    [TestCategory("UT012-03")]
    public async Task UT012_03_GetAccountsAsync_NormalizedText_ReturnsMatchingUser()
    {
        // Chức năng và mục đích: tìm tài khoản bằng tên có dấu nháy và chữ hoa.
        // Arrange: nhiều User khác vai trò, trạng thái, eKYC. Act: tìm O'Connor với bộ lọc. Assert: chỉ U100 phù hợp được trả về.
        var matching = AddUser("O'Connor", "match@example.com", code: "U100", role: "Supporter");
        matching.EkycVerifications.Add(new EkycVerification
        {
            VerificationId = Guid.NewGuid(), AppUserId = matching.AppUserId, Status = "approved"
        });
        var wrongRole = AddUser("O'Connor", "customer@example.com", code: "U101");
        wrongRole.EkycVerifications.Add(new EkycVerification
        {
            VerificationId = Guid.NewGuid(), AppUserId = wrongRole.AppUserId, Status = "approved"
        });
        var wrongStatus = AddUser("O'Connor", "suspended@example.com", "suspended", "U102", "Supporter");
        wrongStatus.EkycVerifications.Add(new EkycVerification
        {
            VerificationId = Guid.NewGuid(), AppUserId = wrongStatus.AppUserId, Status = "approved"
        });
        var wrongSearch = AddUser("Other Name", "other@example.com", code: "U103", role: "Supporter");
        wrongSearch.EkycVerifications.Add(new EkycVerification
        {
            VerificationId = Guid.NewGuid(), AppUserId = wrongSearch.AppUserId, Status = "approved"
        });
        var wrongEkyc = AddUser("O'Connor", "pending@example.com", code: "U104", role: "Supporter");
        wrongEkyc.EkycVerifications.Add(new EkycVerification
        {
            VerificationId = Guid.NewGuid(), AppUserId = wrongEkyc.AppUserId, Status = "pending"
        });

        var result = await Service().GetAccountsAsync(new AccountListRequest
        {
            Type = "user", Role = "Supporter", Status = "active", Search = " O'CONNOR ", Ekyc = true
        });

        Assert.AreEqual(1, result.TotalCount);
        Assert.AreEqual(1, result.Items.Count);
        Assert.AreEqual(matching.AppUserId, result.Items.Single().Id);
        Assert.AreEqual("U100", result.Items.Single().Code);
        Assert.AreEqual((bool?)true, result.Items.Single().HasEkyc);
    }

    // UT012-04 (Normal): STAFF role, status, and normalized search filters are combined in the staff branch.
    [TestMethod]
    [TestCategory("UT012-04")]
    public async Task UT012_04_GetAccountsAsync_StaffRoleAndStatus_ReturnsMatchingStaff()
    {
        // Chức năng và mục đích: lọc Staff theo vai trò, trạng thái và chuỗi tìm kiếm.
        // Arrange: bốn Staff khác vai trò/trạng thái. Act: lọc Dispatcher active. Assert: chỉ S100 được trả về.
        var matching = AddStaff("S100", "O'Connor", "match.staff@example.com");
        AddStaff("S101", "O'Connor", "wrong.role@example.com", role: "MapModerator");
        AddStaff("S102", "O'Connor", "wrong.status@example.com", "suspended");
        AddStaff("S103", "Other Name", "other.staff@example.com");

        var result = await Service().GetAccountsAsync(new AccountListRequest
        {
            Type = "staff", Role = "Dispatcher", Status = "active", Search = " O'CONNOR "
        });

        Assert.AreEqual(1, result.TotalCount);
        Assert.AreEqual(1, result.Items.Count);
        Assert.AreEqual(matching.StaffId, result.Items.Single().Id);
        Assert.AreEqual("S100", result.Items.Single().Code);
        Assert.AreEqual("Dispatcher", result.Items.Single().Role);
        Assert.AreEqual("Staff", result.Items.Single().AccountType);
    }

    // UT012-05 (Normal): pagination is applied after stable code ordering and TotalCount remains unpaged.
    [TestMethod]
    [TestCategory("UT012-05")]
    public async Task UT012_05_GetAccountsAsync_GetAccountsPaginationReturnsStableSecondPageAndTotalCount_GetAccountsPaginationReturnsStableSecondPageAndTotalCount()
    {
        AddUser("Fourth", "fourth@example.com", code: "U004");
        AddUser("Second", "second@example.com", code: "U002");
        AddUser("First", "first@example.com", code: "U001");
        AddUser("Third", "third@example.com", code: "U003");

        var result = await Service().GetAccountsAsync(new AccountListRequest { Page = 2, PageSize = 2 });

        Assert.AreEqual(4, result.TotalCount);
        Assert.AreEqual(2, result.Page);
        Assert.AreEqual(2, result.PageSize);
        CollectionAssert.AreEqual(new[] { "U003", "U004" }, result.Items.Select(x => x.Code).ToArray());
    }

    // UT012-06 (Normal): an empty repository returns an empty page with correct metadata.
    [TestMethod]
    [TestCategory("UT012-06")]
    public async Task UT012_06_GetAccountsAsync_GetAccountsEmptyRepositoryReturnsEmptyPage_GetAccountsEmptyRepositoryReturnsEmptyPage()
    {
        var result = await Service().GetAccountsAsync(new AccountListRequest { Page = 1, PageSize = 20 });

        Assert.AreEqual(0, result.TotalCount);
        Assert.AreEqual(0, result.Items.Count);
        Assert.AreEqual(1, result.Page);
        Assert.AreEqual(20, result.PageSize);
    }

    // UT012-07 (Abnormal): unsupported account type is rejected by the request validator.
    [TestMethod]
    [TestCategory("UT012-07")]
    public async Task UT012_07_GetAccountsAsync_GetAccountsInvalidAccountTypeThrowsValidationException_GetAccountsInvalidAccountTypeThrowsValidationException()
    {
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().GetAccountsAsync(new AccountListRequest { Type = "administrator" }));

        Assert.AreEqual("Invalid account type.", exception.Message);
        Assert.AreEqual(0, _users.Count);
        Assert.AreEqual(0, _staff.Count);
    }

    // UT012-08 (Abnormal): PageSize above the documented maximum is rejected.
    [TestMethod]
    [TestCategory("UT012-08")]
    public async Task UT012_08_GetAccountsAsync_GetAccountsPageSizeAboveMaximumThrowsValidationException_GetAccountsPageSizeAboveMaximumThrowsValidationException()
    {
        AddUser(code: "U001");

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().GetAccountsAsync(new AccountListRequest { PageSize = 101 }));

        Assert.AreEqual("Page must be positive and page size between 1 and 100.", exception.Message);
        Assert.AreEqual(1, _users.Count);
    }

    // UT012-09 (Abnormal): eKYC filtering is rejected for STAFF requests.
    [TestMethod]
    [TestCategory("UT012-09")]
    public async Task UT012_09_GetAccountsAsync_GetAccountsStaffEkycFilterThrowsValidationException_GetAccountsStaffEkycFilterThrowsValidationException()
    {
        AddStaff("S001", "Staff", "staff@example.com");

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().GetAccountsAsync(new AccountListRequest { Type = "staff", Ekyc = true }));

        Assert.AreEqual("eKYC applies only to users.", exception.Message);
        Assert.AreEqual(1, _staff.Count);
    }

    // UT012-10 (Boundary): PageSize exactly 100 is accepted and returns the first 100 sorted records.
    [TestMethod]
    [TestCategory("UT012-10")]
    public async Task UT012_10_GetAccountsAsync_GetAccountsMaximumPageSizeReturnsFirstHundredAndTotalCount_GetAccountsMaximumPageSizeReturnsFirstHundredAndTotalCount()
    {
        for (var number = 101; number >= 1; number--)
            AddUser($"User {number:D3}", $"user{number:D3}@example.com", code: $"U{number:D3}");

        var result = await Service().GetAccountsAsync(new AccountListRequest { Page = 1, PageSize = 100 });

        Assert.AreEqual(101, result.TotalCount);
        Assert.AreEqual(100, result.Items.Count);
        Assert.AreEqual(1, result.Page);
        Assert.AreEqual(100, result.PageSize);
        Assert.AreEqual("U001", result.Items[0].Code);
        Assert.AreEqual("U100", result.Items[^1].Code);
        Assert.IsFalse(result.Items.Any(x => x.Code == "U101"));
    }

    // UT013-01 (Normal): USER detail maps profile, latest eKYC, credibility, and supporter performance fields.
    [TestMethod]
    [TestCategory("UT013-01")]
    public async Task UT013_01_GetAccountDetailAsync_SupporterUser_ReturnsLatestEkycAndMetrics()
    {
        // Chức năng và mục đích: xem chi tiết tài khoản Supporter theo mã.
        // Arrange: User có nhiều eKYC và chỉ số hỗ trợ. Act: xem U001. Assert: lấy eKYC mới nhất, đúng chỉ số, không lộ secret.
        var joinedAt = new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var olderSubmission = joinedAt.AddDays(10);
        var latestSubmission = joinedAt.AddDays(20);
        var selected = AddUser("Selected Supporter", "selected@example.com", code: "U001", role: "Supporter");
        AddUser("Other User", "other@example.com", code: "U002");
        selected.PhoneNumber = "0911111111";
        selected.AvatarUrl = "https://example.com/avatar.png";
        selected.CreatedAt = joinedAt;
        selected.DateOfBirth = new DateOnly(1995, 6, 15);
        selected.Gender = "Female";
        selected.Address = "1 Safety Street";
        selected.CredibilityScore = 92;
        selected.EkycVerifications.Add(new EkycVerification
        {
            VerificationId = Guid.NewGuid(), AppUserId = selected.AppUserId, Status = "approved",
            DocumentReference = "approved-document", SubmittedAt = olderSubmission
        });
        selected.EkycVerifications.Add(new EkycVerification
        {
            VerificationId = Guid.NewGuid(), AppUserId = selected.AppUserId, Status = "pending",
            DocumentReference = "latest-document", SubmittedAt = latestSubmission
        });
        selected.SupporterPerformance = new SupporterPerformance
        {
            SupporterUserId = selected.AppUserId, CurrentSupportPoints = 45,
            CompletedRescues = 4, CancelledRescues = 2, AverageResponseSeconds = 12.5m
        };

        var result = await Service().GetAccountDetailAsync("U001", "USER");

        Assert.IsNotNull(result);
        Assert.AreEqual(selected.AppUserId, result.Id);
        Assert.AreEqual("User", result.AccountType);
        Assert.AreEqual("U001", result.Code);
        Assert.AreEqual("Selected Supporter", result.FullName);
        Assert.AreEqual("selected@example.com", result.Email);
        Assert.AreEqual("0911111111", result.PhoneNumber);
        Assert.AreEqual("Supporter", result.Role);
        Assert.AreEqual("active", result.Status);
        Assert.AreEqual("https://example.com/avatar.png", result.AvatarUrl);
        Assert.AreEqual(joinedAt, result.JoinedAt);
        Assert.AreEqual((DateOnly?)new DateOnly(1995, 6, 15), result.DateOfBirth);
        Assert.AreEqual("Female", result.Gender);
        Assert.AreEqual("1 Safety Street", result.Address);
        Assert.IsTrue(result.HasEkyc);
        Assert.AreEqual("pending", result.EkycStatus);
        Assert.AreEqual("latest-document", result.EkycDocumentReference);
        Assert.AreEqual((DateTime?)latestSubmission, result.EkycSubmittedAt);
        Assert.AreEqual((int?)92, result.CredibilityScore);
        Assert.AreEqual((int?)45, result.SupportPoints);
        Assert.AreEqual((int?)6, result.TasksDone);
        Assert.AreEqual((int?)4, result.TasksResolved);
        Assert.AreEqual((decimal?)12.5m, result.AvgResponseSeconds);
        Assert.IsNull(result.AssignedArea);
        Assert.IsNull(typeof(AccountDetailResponse).GetProperty("PasswordHash"));
        Assert.IsNull(typeof(AccountDetailResponse).GetProperty("RefreshToken"));
    }

    // UT013-02 (Normal): USER detail keeps optional relationship and profile fields null when absent.
    [TestMethod]
    [TestCategory("UT013-02")]
    public async Task UT013_02_GetAccountDetailAsync_GetAccountDetailUserWithoutOptionalDataReturnsNullOptionalFields_GetAccountDetailUserWithoutOptionalDataReturnsNullOptionalFields()
    {
        var user = AddUser("Basic User", "basic@example.com", code: "U010");
        user.PhoneNumber = null;
        user.AvatarUrl = null;
        user.DateOfBirth = null;
        user.Gender = null;
        user.Address = null;

        var result = await Service().GetAccountDetailAsync("U010", "user");

        Assert.IsNotNull(result);
        Assert.AreEqual(user.AppUserId, result.Id);
        Assert.AreEqual("U010", result.Code);
        Assert.IsNull(result.PhoneNumber);
        Assert.IsNull(result.AvatarUrl);
        Assert.IsNull(result.DateOfBirth);
        Assert.IsNull(result.Gender);
        Assert.IsNull(result.Address);
        Assert.IsFalse(result.HasEkyc);
        Assert.IsNull(result.EkycStatus);
        Assert.IsNull(result.EkycDocumentReference);
        Assert.IsNull(result.EkycSubmittedAt);
        Assert.AreEqual((int?)0, result.CredibilityScore);
        Assert.IsNull(result.SupportPoints);
        Assert.IsNull(result.TasksDone);
        Assert.IsNull(result.TasksResolved);
        Assert.IsNull(result.AvgResponseSeconds);
        Assert.IsNull(result.AssignedArea);
    }

    // UT013-03 (Normal): STAFF detail maps staff-specific fields and leaves USER-only fields unset.
    [TestMethod]
    [TestCategory("UT013-03")]
    public async Task UT013_03_GetAccountDetailAsync_GetAccountDetailStaffMapsStaffFieldsAndLeavesUserFieldsNull_GetAccountDetailStaffMapsStaffFieldsAndLeavesUserFieldsNull()
    {
        var joinedAt = new DateTime(2024, 2, 3, 4, 5, 6, DateTimeKind.Utc);
        var selected = AddStaff("S001", "Selected Staff", "selected.staff@example.com", role: "MapModerator");
        AddStaff("S002", "Other Staff", "other.staff@example.com");
        selected.PhoneNumber = "0922222222";
        selected.AvatarUrl = "https://example.com/staff.png";
        selected.CreatedAt = joinedAt;
        selected.AssignedArea = "District 1";

        var result = await Service().GetAccountDetailAsync("S001", "StAfF");

        Assert.IsNotNull(result);
        Assert.AreEqual(selected.StaffId, result.Id);
        Assert.AreEqual("Staff", result.AccountType);
        Assert.AreEqual("S001", result.Code);
        Assert.AreEqual("Selected Staff", result.FullName);
        Assert.AreEqual("selected.staff@example.com", result.Email);
        Assert.AreEqual("0922222222", result.PhoneNumber);
        Assert.AreEqual("MapModerator", result.Role);
        Assert.AreEqual("active", result.Status);
        Assert.AreEqual("https://example.com/staff.png", result.AvatarUrl);
        Assert.AreEqual(joinedAt, result.JoinedAt);
        Assert.AreEqual("District 1", result.AssignedArea);
        Assert.IsFalse(result.HasEkyc);
        Assert.IsNull(result.DateOfBirth);
        Assert.IsNull(result.Gender);
        Assert.IsNull(result.Address);
        Assert.IsNull(result.EkycStatus);
        Assert.IsNull(result.EkycDocumentReference);
        Assert.IsNull(result.EkycSubmittedAt);
        Assert.IsNull(result.CredibilityScore);
        Assert.IsNull(result.SupportPoints);
        Assert.IsNull(result.TasksDone);
        Assert.IsNull(result.TasksResolved);
        Assert.IsNull(result.AvgResponseSeconds);
    }

    // UT013-04 (Abnormal): an unknown USER code returns null rather than throwing an exception.
    [TestMethod]
    [TestCategory("UT013-04")]
    public async Task UT013_04_GetAccountDetailAsync_GetAccountDetailUnknownUserCodeReturnsNull_GetAccountDetailUnknownUserCodeReturnsNull()
    {
        AddUser("Existing User", "existing@example.com", code: "U001");

        var result = await Service().GetAccountDetailAsync("UNKNOWN", "user");

        Assert.IsNull(result);
        Assert.AreEqual(1, _users.Count);
    }

    // UT013-05 (Abnormal): an unknown STAFF code returns null rather than throwing an exception.
    [TestMethod]
    [TestCategory("UT013-05")]
    public async Task UT013_05_GetAccountDetailAsync_GetAccountDetailUnknownStaffCodeReturnsNull_GetAccountDetailUnknownStaffCodeReturnsNull()
    {
        AddStaff("S001", "Existing Staff", "existing.staff@example.com");

        var result = await Service().GetAccountDetailAsync("UNKNOWN", "staff");

        Assert.IsNull(result);
        Assert.AreEqual(1, _staff.Count);
    }

    // UT013-06 (Abnormal): an unsupported account type is rejected before selecting a repository branch.
    [TestMethod]
    [TestCategory("UT013-06")]
    public async Task UT013_06_GetAccountDetailAsync_GetAccountDetailInvalidAccountTypeThrowsValidationException_GetAccountDetailInvalidAccountTypeThrowsValidationException()
    {
        AddUser("Existing User", "existing@example.com", code: "U001");
        AddStaff("S001", "Existing Staff", "existing.staff@example.com");

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().GetAccountDetailAsync("U001", "administrator"));

        Assert.AreEqual("Invalid account type.", exception.Message);
        Assert.AreEqual(1, _users.Count);
        Assert.AreEqual(1, _staff.Count);
    }

    // UT014-02 (Normal): updating USER data without changing email keeps verification and credentials active.
    [TestMethod]
    [TestCategory("UT014-02")]
    public async Task UT014_02_UpdateAccountBasicInfoAsync_UpdateAccountBasicInfoUnchangedUserEmailKeepsVerificationAndCredentials_UpdateAccountBasicInfoUnchangedUserEmailKeepsVerificationAndCredentials()
    {
        var now = new DateTimeOffset(2026, 10, 28, 3, 0, 0, TimeSpan.Zero);
        var user = AddUser(code: "U001");
        var verifiedAt = user.EmailVerifiedAt;
        var originalPassword = user.PasswordHash;
        var originalRole = user.UserType;
        var originalStatus = user.Status;

        var result = await Service(new FixedTimeProvider(now)).UpdateAccountBasicInfoAsync("U001", "user", new()
        {
            FullName = " Updated User ", Email = " USER@EXAMPLE.COM ", PhoneNumber = "090 123 4567",
            DateOfBirth = new DateOnly(1992, 3, 4), Gender = "Other", Address = "Updated Address"
        });

        Assert.IsTrue(result);
        Assert.AreEqual("Updated User", user.FullName);
        Assert.AreEqual("user@example.com", user.Email);
        Assert.AreEqual("0901234567", user.PhoneNumber);
        Assert.AreEqual((DateOnly?)new DateOnly(1992, 3, 4), user.DateOfBirth);
        Assert.AreEqual("Other", user.Gender);
        Assert.AreEqual("Updated Address", user.Address);
        Assert.AreEqual(now.UtcDateTime, user.UpdatedAt);
        Assert.AreEqual(verifiedAt, user.EmailVerifiedAt);
        Assert.AreEqual(originalPassword, user.PasswordHash);
        Assert.AreEqual(originalRole, user.UserType);
        Assert.AreEqual(originalStatus, user.Status);
        Assert.IsNull(_devices.Single().RevokedAt);
        Assert.IsNull(_tokens.Single().UsedAt);
        Assert.AreEqual(1, _work.Commits);
    }

    // UT014-03 (Normal): changing a STAFF email normalizes common fields and revokes staff-owned credentials.
    [TestMethod]
    [TestCategory("UT014-03")]
    public async Task UT014_03_UpdateAccountBasicInfoAsync_UpdateAccountBasicInfoStaffEmailChangeNormalizesFieldsAndRevokesCredentials_UpdateAccountBasicInfoStaffEmailChangeNormalizesFieldsAndRevokesCredentials()
    {
        var now = new DateTimeOffset(2026, 10, 28, 4, 0, 0, TimeSpan.Zero);
        var staff = AddStaff("S001", "Original Staff", "staff@example.com", role: "MapModerator");
        staff.EmailVerifiedAt = now.AddDays(-1).UtcDateTime;
        var originalId = staff.StaffId;
        var originalPassword = staff.PasswordHash;
        var originalRole = staff.Position;
        var originalStatus = staff.Status;
        _devices.Add(new LoginDevice { LoginDeviceId = Guid.NewGuid(), StaffId = staff.StaffId });
        foreach (var purpose in new[] { "otp", "password_reset", "email_verification" })
            _tokens.Add(new AuthToken { TokenId = Guid.NewGuid(), StaffId = staff.StaffId, Purpose = purpose });
        var foreign = AddUser("Foreign User", "foreign@example.com", code: "U002");

        var result = await Service(new FixedTimeProvider(now)).UpdateAccountBasicInfoAsync("S001", "STAFF", new()
        {
            FullName = " Updated Staff ", Email = " NEW.STAFF@EXAMPLE.COM ", PhoneNumber = "093 333 3333",
            DateOfBirth = new DateOnly(1980, 1, 1), Gender = "Ignored", Address = "Ignored"
        });

        Assert.IsTrue(result);
        Assert.AreEqual("Updated Staff", staff.FullName);
        Assert.AreEqual("new.staff@example.com", staff.Email);
        Assert.AreEqual("0933333333", staff.PhoneNumber);
        Assert.AreEqual(now.UtcDateTime, staff.UpdatedAt);
        Assert.IsNull(staff.EmailVerifiedAt);
        Assert.AreEqual(originalId, staff.StaffId);
        Assert.AreEqual(originalPassword, staff.PasswordHash);
        Assert.AreEqual(originalRole, staff.Position);
        Assert.AreEqual(originalStatus, staff.Status);
        Assert.AreEqual((DateTime?)now.UtcDateTime, _devices.Single(d => d.StaffId == staff.StaffId).RevokedAt);
        Assert.IsNull(_devices.Single(d => d.AppUserId == foreign.AppUserId).RevokedAt);
        Assert.IsTrue(_tokens.Where(t => t.StaffId == staff.StaffId).All(t => t.UsedAt == now.UtcDateTime));
        Assert.IsTrue(_tokens.Where(t => t.AppUserId == foreign.AppUserId).All(t => t.UsedAt == null));
        Assert.AreEqual(1, _work.Commits);
        Assert.AreEqual($"auth:email-write|auth:owner:{staff.StaffId:N}", _work.LastKey);
    }

    // UT014-04 (Abnormal): an unknown account code returns false without entering the write transaction.
    [TestMethod]
    [TestCategory("UT014-04")]
    public async Task UT014_04_UpdateAccountBasicInfoAsync_UpdateAccountBasicInfoUnknownCodeReturnsFalseWithoutWriting_UpdateAccountBasicInfoUnknownCodeReturnsFalseWithoutWriting()
    {
        AddUser("Existing User", "existing@example.com", code: "U001");

        var result = await Service().UpdateAccountBasicInfoAsync("UNKNOWN", "user", new()
        { FullName = "Updated", Email = "updated@example.com", PhoneNumber = "0912345678" });

        Assert.IsFalse(result);
        Assert.AreEqual("existing@example.com", _users.Single().Email);
        Assert.AreEqual("Existing User", _users.Single().FullName);
        Assert.AreEqual(0, _work.Commits);
        Assert.IsNull(_devices.Single().RevokedAt);
        Assert.IsNull(_tokens.Single().UsedAt);
    }

    // UT014-05 (Abnormal): unsupported account type is rejected before account lookup or writing.
    [TestMethod]
    [TestCategory("UT014-05")]
    public async Task UT014_05_UpdateAccountBasicInfoAsync_UpdateAccountBasicInfoInvalidAccountTypeThrowsValidationException_UpdateAccountBasicInfoInvalidAccountTypeThrowsValidationException()
    {
        var user = AddUser(code: "U001");

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAccountBasicInfoAsync("U001", "administrator", new()
            { FullName = "Updated", Email = "updated@example.com", PhoneNumber = "0912345678" }));

        Assert.AreEqual("Invalid account type.", exception.Message);
        Assert.AreEqual("user@example.com", user.Email);
        Assert.AreEqual("User", user.FullName);
        Assert.AreEqual(0, _work.Commits);
    }

    // UT014-06 (Abnormal): invalid profile fields are rejected together before lookup or mutation.
    [TestMethod]
    [TestCategory("UT014-06")]
    public async Task UT014_06_UpdateAccountBasicInfoAsync_UpdateAccountBasicInfoInvalidProfileThrowsWithoutChanges_UpdateAccountBasicInfoInvalidProfileThrowsWithoutChanges()
    {
        var user = AddUser(code: "U001");

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAccountBasicInfoAsync("U001", "user", new()
            { FullName = "   ", Email = "not-an-email", PhoneNumber = "abc" }));

        Assert.AreEqual("Full name must contain 1 to 150 characters.", exception.Message);
        CollectionAssert.AreEqual(new[]
        {
            "Full name must contain 1 to 150 characters.",
            "Email is not valid.",
            "Phone number is not valid."
        }, exception.Errors.ToArray());
        Assert.AreEqual("user@example.com", user.Email);
        Assert.AreEqual("User", user.FullName);
        Assert.AreEqual("0912345678", user.PhoneNumber);
        Assert.AreEqual(0, _work.Commits);
        Assert.IsNull(_devices.Single().RevokedAt);
        Assert.IsNull(_tokens.Single().UsedAt);
    }

    // UT014-10 (Boundary): FullName exactly at the 150-character maximum is accepted.
    [TestMethod]
    [TestCategory("UT014-08")]
    public async Task UT014_08_UpdateAccountBasicInfoAsync_UpdateAccountBasicInfoFullNameAtMaximumLengthSucceeds_UpdateAccountBasicInfoFullNameAtMaximumLengthSucceeds()
    {
        var now = new DateTimeOffset(2026, 10, 28, 5, 0, 0, TimeSpan.Zero);
        var user = AddUser(code: "U001");
        var verifiedAt = user.EmailVerifiedAt;
        var maximumName = new string('N', 150);

        var result = await Service(new FixedTimeProvider(now)).UpdateAccountBasicInfoAsync("U001", "user", new()
        { FullName = maximumName, Email = user.Email, PhoneNumber = user.PhoneNumber });

        Assert.IsTrue(result);
        Assert.AreEqual(150, user.FullName.Length);
        Assert.AreEqual(maximumName, user.FullName);
        Assert.AreEqual(now.UtcDateTime, user.UpdatedAt);
        Assert.AreEqual(verifiedAt, user.EmailVerifiedAt);
        Assert.IsNull(_devices.Single().RevokedAt);
        Assert.IsNull(_tokens.Single().UsedAt);
        Assert.AreEqual(1, _work.Commits);
    }

    // UT014-11 (Abnormal): a Google-linked STAFF account cannot change its email through account management.
    [TestMethod]
    [TestCategory("UT014-09")]
    public async Task UT014_09_UpdateAccountBasicInfoAsync_UpdateAccountBasicInfoGoogleLinkedStaffEmailChangeThrowsWithoutChanges_UpdateAccountBasicInfoGoogleLinkedStaffEmailChangeThrowsWithoutChanges()
    {
        var staff = AddStaff("S001", "Google Staff", "google.staff@example.com");
        staff.GoogleSub = "staff-google-subject";
        staff.EmailVerifiedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var originalVerifiedAt = staff.EmailVerifiedAt;
        _devices.Add(new LoginDevice { LoginDeviceId = Guid.NewGuid(), StaffId = staff.StaffId });
        _tokens.Add(new AuthToken
        {
            TokenId = Guid.NewGuid(), StaffId = staff.StaffId, Purpose = "password_reset"
        });

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAccountBasicInfoAsync("S001", "staff", new()
            { FullName = "Changed Staff", Email = "changed.staff@example.com", PhoneNumber = "0912345678" }));

        Assert.AreEqual("A Google-linked email cannot be changed through account management.", exception.Message);
        Assert.AreEqual("Google Staff", staff.FullName);
        Assert.AreEqual("google.staff@example.com", staff.Email);
        Assert.AreEqual(originalVerifiedAt, staff.EmailVerifiedAt);
        Assert.IsNull(_devices.Single().RevokedAt);
        Assert.IsNull(_tokens.Single().UsedAt);
        Assert.AreEqual(0, _work.Commits);
    }

    // UT014-12 (Abnormal): phone uniqueness is evaluated after spaces are removed.
    [TestMethod]
    [TestCategory("UT014-10")]
    public async Task UT014_10_UpdateAccountBasicInfoAsync_UpdateAccountBasicInfoNormalizedDuplicatePhoneThrowsWithoutChanges_UpdateAccountBasicInfoNormalizedDuplicatePhoneThrowsWithoutChanges()
    {
        AddUser("Existing User", "existing@example.com", code: "U001");
        var target = AddUser("Target User", "target@example.com", code: "U002");
        target.PhoneNumber = "0987654321";

        var exception = await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            Service().UpdateAccountBasicInfoAsync("U002", "user", new()
            { FullName = "Changed Target", Email = "target@example.com", PhoneNumber = "091 234 5678" }));

        Assert.AreEqual("Email or phone number is already registered.", exception.Message);
        Assert.AreEqual("Target User", target.FullName);
        Assert.AreEqual("target@example.com", target.Email);
        Assert.AreEqual("0987654321", target.PhoneNumber);
        Assert.IsNull(_devices.Single(d => d.AppUserId == target.AppUserId).RevokedAt);
        Assert.IsNull(_tokens.Single(t => t.AppUserId == target.AppUserId).UsedAt);
        Assert.AreEqual(0, _work.Commits);
    }
    // UT015-04 (Abnormal): an unknown account code returns false without a write transaction.
    [TestMethod]
    [TestCategory("UT015-04")]
    public async Task UT015_04_UpdateAccountStatusAsync_UpdateAccountStatusUnknownCodeReturnsFalseWithoutWriting_UpdateAccountStatusUnknownCodeReturnsFalseWithoutWriting()
    {
        AddUser("Existing User", "existing@example.com", code: "U001");

        var result = await Service().UpdateAccountStatusAsync(
            "UNKNOWN", "user", new UpdateAccountStatusRequest { Status = "suspended" });

        Assert.IsFalse(result);
        Assert.AreEqual("active", _users.Single().Status);
        Assert.IsNull(_devices.Single().RevokedAt);
        Assert.IsNull(_tokens.Single().UsedAt);
        Assert.AreEqual(0, _work.Commits);
    }

    // UT015-05 (Abnormal): unsupported account type is rejected before account lookup or writing.
    [TestMethod]
    [TestCategory("UT015-05")]
    public async Task UT015_05_UpdateAccountStatusAsync_UpdateAccountStatusInvalidAccountTypeThrowsValidationException_UpdateAccountStatusInvalidAccountTypeThrowsValidationException()
    {
        var user = AddUser(code: "U001");

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAccountStatusAsync(
                "U001", "administrator", new UpdateAccountStatusRequest { Status = "suspended" }));

        Assert.AreEqual("Invalid account type.", exception.Message);
        Assert.AreEqual("active", user.Status);
        Assert.IsNull(_devices.Single().RevokedAt);
        Assert.IsNull(_tokens.Single().UsedAt);
        Assert.AreEqual(0, _work.Commits);
    }

    // UT015-06 (Abnormal): unsupported status is rejected before account lookup or writing.
    [TestMethod]
    [TestCategory("UT015-06")]
    public async Task UT015_06_UpdateAccountStatusAsync_InvalidMutationsAreValidationErrorsAndDoNotWrite_InvalidMutationsAreValidationErrorsAndDoNotWrite()
    {
        var user = AddUser(code: "U001");

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAccountStatusAsync(user.ConnectionCode, "user", new() { Status = "inactive" }));

        Assert.AreEqual("Invalid account status.", exception.Message);
        Assert.AreEqual(0, _work.Commits);
        Assert.AreEqual("active", user.Status);
        Assert.IsNull(_devices.Single().RevokedAt);
        Assert.IsNull(_tokens.Single().UsedAt);
    }
    [TestMethod]
    [TestCategory("UT165-02")]
    public void UT165_02_CreateAccount_ControllerRequiresStaffIdentityAndAdminOnlyForCreation_ControllerRequiresStaffIdentityAndAdminOnlyForCreation()
    {
        var attributes = typeof(AccountController).GetCustomAttributes<AuthorizeAttribute>().ToArray();
        Assert.IsTrue(attributes.Any(a => a.Roles == "Administrator"));
        Assert.IsTrue(attributes.Any(a => a.Policy == "StaffAccountManagement"));
        Assert.AreEqual("Administrator", typeof(AccountController).GetMethod("CreateAccount")!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
    }

    [TestMethod]
    [TestCategory("UT165-01")]
    public async Task UT165_01_CreateAccount_AuthorizationEnforcesRealCombinedPoliciesForStaffAndCreate_AuthorizationEnforcesRealCombinedPoliciesForStaffAndCreate()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = new string('k', 32),
            ["Jwt:Issuer"] = "tests",
            ["Jwt:Audience"] = "tests",
            ["ConnectionStrings:Redis"] = "localhost:6379",
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=sos_auth_test"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging(); services.AddPresentation(configuration);
        using var provider = services.BuildServiceProvider();
        var policies = provider.GetRequiredService<IAuthorizationPolicyProvider>();
        var authorization = provider.GetRequiredService<IAuthorizationService>();
        var attributes = typeof(AccountController).GetCustomAttributes<AuthorizeAttribute>().Cast<IAuthorizeData>().ToArray();
        var list = await AuthorizationPolicy.CombineAsync(policies, attributes);
        var create = await AuthorizationPolicy.CombineAsync(policies, attributes.Concat(typeof(AccountController).GetMethod("CreateAccount")!.GetCustomAttributes<AuthorizeAttribute>()));
        foreach (var (role, type, manage, provision) in new[]
        {
            ("Administrator", "STAFF", true, true), ("Dispatcher", "STAFF", false, false), ("MapModerator", "STAFF", false, false),
            ("Customer", "USER", false, false), ("Supporter", "USER", false, false), ("Administrator", "USER", false, false)
        })
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role), new Claim("login_type", type)], "test"));
            Assert.AreEqual(manage, (await authorization.AuthorizeAsync(principal, null, list!)).Succeeded, role + ":" + type);
            Assert.AreEqual(provision, (await authorization.AuthorizeAsync(principal, null, create!)).Succeeded, "create:" + role);
        }
        Assert.IsFalse((await authorization.AuthorizeAsync(new ClaimsPrincipal(), null, list!)).Succeeded);
    }

    // UT015-03 (Normal): an Administrator can be suspended when another active Administrator remains.
    [TestMethod]
    [TestCategory("UT015-03")]
    public async Task UT015_03_UpdateAccountStatusAsync_UpdateAccountStatusSuspendAdministratorSucceedsWhenAnotherActiveAdministratorE_UpdateAccountStatusSuspendAdministratorSucceedsWhenAnotherActiveAdministratorExist()
    {
        var now = new DateTimeOffset(2026, 10, 28, 8, 0, 0, TimeSpan.Zero);
        var target = AddStaff("ADMIN-1", "Target Admin", "target.admin@example.com", role: "Administrator");
        var actor = AddStaff("ADMIN-2", "Second Admin", "second.admin@example.com", role: "Administrator");
        _devices.Add(new LoginDevice { LoginDeviceId = Guid.NewGuid(), StaffId = target.StaffId });
        _devices.Add(new LoginDevice { LoginDeviceId = Guid.NewGuid(), StaffId = actor.StaffId });
        foreach (var purpose in new[] { "otp", "password_reset", "email_verification" })
            _tokens.Add(new AuthToken { TokenId = Guid.NewGuid(), StaffId = target.StaffId, Purpose = purpose });
        _tokens.Add(new AuthToken { TokenId = Guid.NewGuid(), StaffId = actor.StaffId, Purpose = "password_reset" });
        var originalEmail = target.Email;
        var originalPassword = target.PasswordHash;
        var originalRole = target.Position;

        var result = await Service(new FixedTimeProvider(now)).UpdateAccountStatusAsync(
            "ADMIN-1", "staff", new UpdateAccountStatusRequest { Status = "suspended" }, actorId: actor.StaffId);

        Assert.IsTrue(result);
        Assert.AreEqual("suspended", target.Status);
        Assert.AreEqual(now.UtcDateTime, target.UpdatedAt);
        Assert.AreEqual(originalEmail, target.Email);
        Assert.AreEqual(originalPassword, target.PasswordHash);
        Assert.AreEqual(originalRole, target.Position);
        Assert.AreEqual("active", actor.Status);
        Assert.AreEqual((DateTime?)now.UtcDateTime, _devices.Single(d => d.StaffId == target.StaffId).RevokedAt);
        Assert.IsNull(_devices.Single(d => d.StaffId == actor.StaffId).RevokedAt);
        Assert.IsTrue(_tokens.Where(t => t.StaffId == target.StaffId).All(t => t.UsedAt == now.UtcDateTime));
        Assert.IsTrue(_tokens.Where(t => t.StaffId == actor.StaffId).All(t => t.UsedAt == null));
        Assert.AreEqual(1, _work.Commits);
        Assert.AreEqual($"auth:staff-status|auth:owner:{target.StaffId:N}", _work.LastKey);
    }

    // UT015-09 (Abnormal): staff cannot suspend their own account.
    [TestMethod]
    [TestCategory("UT015-09")]
    public async Task UT015_09_UpdateAccountStatusAsync_StaffStatusProtectsSelfAndLastAdministrator_StaffStatusProtectsSelfAndLastAdministrator()
    {
        var staff = AddStaff("S001", "Self Staff", "self.staff@example.com");
        _devices.Add(new LoginDevice { LoginDeviceId = Guid.NewGuid(), StaffId = staff.StaffId });
        _tokens.Add(new AuthToken { TokenId = Guid.NewGuid(), StaffId = staff.StaffId, Purpose = "password_reset" });

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAccountStatusAsync(
                "S001", "staff", new UpdateAccountStatusRequest { Status = "suspended" }, actorId: staff.StaffId));

        Assert.AreEqual("You cannot deactivate your own staff account.", exception.Message);
        Assert.AreEqual("active", staff.Status);
        Assert.IsNull(_devices.Single().RevokedAt);
        Assert.IsNull(_tokens.Single().UsedAt);
        Assert.AreEqual(0, _work.Commits);
    }

    // UT015-10 (Abnormal): the last active Administrator cannot be suspended.
    [TestMethod]
    [TestCategory("UT015-10")]
    public async Task UT015_10_UpdateAccountStatusAsync_UpdateAccountStatusLastActiveAdministratorCannotBeSuspended_UpdateAccountStatusLastActiveAdministratorCannotBeSuspended()
    {
        var admin = AddStaff("ADMIN", "Last Admin", "last.admin@example.com", role: "Administrator");
        AddStaff("DISPATCH", "Dispatcher", "dispatcher@example.com");
        _devices.Add(new LoginDevice { LoginDeviceId = Guid.NewGuid(), StaffId = admin.StaffId });
        _tokens.Add(new AuthToken { TokenId = Guid.NewGuid(), StaffId = admin.StaffId, Purpose = "password_reset" });

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAccountStatusAsync(
                "ADMIN", "staff", new UpdateAccountStatusRequest { Status = "suspended" }, actorId: Guid.NewGuid()));

        Assert.AreEqual("The last active Administrator cannot be deactivated.", exception.Message);
        Assert.AreEqual("active", admin.Status);
        Assert.IsNull(_devices.Single().RevokedAt);
        Assert.IsNull(_tokens.Single().UsedAt);
        Assert.AreEqual(0, _work.Commits);
    }
    [TestMethod]
    [TestCategory("UT164-01")]
    public void UT164_01_AccountController_AccountMutationsRequireAdministrator_AccountMutationsRequireAdministrator()
    {
        foreach (var name in new[] { "UpdateAccountBasicInfo", "UpdateAccountStatus", "PromoteToSupporter" })
            Assert.AreEqual("Administrator", typeof(AccountController).GetMethod(name)!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
    }
    [TestMethod]
    [DataRow("user", "suspended", DisplayName = "UT015_11_UpdateAccountStatusAsync_PendingAccount_RejectsDeactivation")]
    [DataRow("staff", "suspended", DisplayName = "UT015_12_UpdateAccountStatusAsync_PendingAccount_RejectsDeactivation")]
    [DataRow("user", "deleted", DisplayName = "UT015_13_UpdateAccountStatusAsync_PendingAccount_RejectsDeactivation")]
    [DataRow("staff", "deleted", DisplayName = "UT015_14_UpdateAccountStatusAsync_PendingAccount_RejectsDeactivation")]
    public async Task UpdateAccountStatus_PendingAccountCannotBeDeactivated(string type, string status)
    {
        // Arrange: Chuẩn bị tài khoản USER hoặc STAFF chờ xác minh.
        // Act: Gọi UpdateAccountStatusAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không đổi trạng thái và không ghi giao dịch.
        var user = AddUser(status: "pending", code: "U001");
        user.EmailVerifiedAt = null;
        var staff = AddStaff("S001", "Pending Staff", "pending.staff@example.com", "pending");
        staff.EmailVerifiedAt = null;

        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAccountStatusAsync(type == "user" ? "U001" : "S001", type, new() { Status = status }));

        Assert.AreEqual("pending", user.Status);
        Assert.AreEqual("pending", staff.Status);
        Assert.AreEqual(0, _work.Commits);
    }

    [TestMethod]
    [DataRow("suspended", true, DisplayName = "UT015_15_UpdateAccountStatusAsync_DeactivatedRegistration_RequiresRevokedOtp")]
    [DataRow("suspended", false, DisplayName = "UT015_16_UpdateAccountStatusAsync_DeactivatedRegistration_RequiresRevokedOtp")]
    [DataRow("deleted", true, DisplayName = "UT015_17_UpdateAccountStatusAsync_DeactivatedRegistration_RequiresRevokedOtp")]
    [DataRow("deleted", false, DisplayName = "UT015_18_UpdateAccountStatusAsync_DeactivatedRegistration_RequiresRevokedOtp")]
    public async Task UpdateAccountStatus_RecoversOnlyRegistrationDeactivatedWithOutstandingOtp(string status, bool invalidatedByDeactivation)
    {
        // Arrange: Chuẩn bị tài khoản chưa xác minh đã bị đình chỉ hoặc xóa.
        // Act: Gọi UpdateAccountStatusAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ khôi phục khi OTP bị thu hồi do ngừng hoạt động.
        var user = AddUser(status: status, code: "U001");
        user.EmailVerifiedAt = null;
        _registrationChallengeRevokedWithAccountUpdate = invalidatedByDeactivation;

        var service = Service();
        var detail = await service.GetAccountDetailAsync("U001", "user");
        Assert.AreEqual(invalidatedByDeactivation, detail!.CanRestoreRegistration);
        if (invalidatedByDeactivation)
        {
            await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
                service.UpdateAccountStatusAsync("U001", "user", new() { Status = "deleted" }));
            Assert.AreEqual(status, user.Status);
            Assert.IsTrue(await service.UpdateAccountStatusAsync("U001", "user", new() { Status = "pending" }));
            Assert.AreEqual("pending", user.Status);
            Assert.IsNull(user.EmailVerifiedAt);
        }
        else
        {
            await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
                service.UpdateAccountStatusAsync("U001", "user", new() { Status = "pending" }));
            Assert.AreEqual(status, user.Status);
        }
    }

    // UT015-07 (Abnormal): an unverified USER cannot be activated.
    [TestMethod]
    [TestCategory("UT015-07")]
    public async Task UT015_07_UpdateAccountStatusAsync_UnverifiedAccountCannotBeRestoredAroundActivation_UnverifiedAccountCannotBeRestoredAroundActivation()
    {
        var user = AddUser(status: "deleted", code: "U001"); user.EmailVerifiedAt = null;

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAccountStatusAsync(user.ConnectionCode, "user", new() { Status = "active" }));

        Assert.AreEqual("Pending registration must verify its email before activation.", exception.Message);
        Assert.AreEqual("deleted", user.Status);
        Assert.IsNull(_devices.Single().RevokedAt);
        Assert.IsNull(_tokens.Single().UsedAt);
        Assert.AreEqual(0, _work.Commits);
    }

    // UT015-08 (Abnormal): an unverified STAFF account cannot be activated.
    [TestMethod]
    [TestCategory("UT015-08")]
    public async Task UT015_08_UpdateAccountStatusAsync_UpdateAccountStatusUnverifiedStaffCannotBeActivated_UpdateAccountStatusUnverifiedStaffCannotBeActivated()
    {
        var staff = AddStaff("S001", "Pending Staff", "pending.staff@example.com", "pending");
        staff.EmailVerifiedAt = null;
        _devices.Add(new LoginDevice { LoginDeviceId = Guid.NewGuid(), StaffId = staff.StaffId });
        _tokens.Add(new AuthToken { TokenId = Guid.NewGuid(), StaffId = staff.StaffId, Purpose = "password_reset" });

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAccountStatusAsync("S001", "staff", new() { Status = "active" }));

        Assert.AreEqual("Activate this account through email OTP and password setup first.", exception.Message);
        Assert.AreEqual("pending", staff.Status);
        Assert.IsNull(_devices.Single().RevokedAt);
        Assert.IsNull(_tokens.Single().UsedAt);
        Assert.AreEqual(0, _work.Commits);
    }
    // UT014-09 (Abnormal): a Google-linked USER cannot change its email through account management.
    [TestMethod]
    [TestCategory("UT014-07")]
    public async Task UT014_07_UpdateAccountBasicInfoAsync_GoogleLinkedEmailCannotBeReplacedThroughAccountManagement_GoogleLinkedEmailCannotBeReplacedThroughAccountManagement()
    {
        var user = AddUser(code: "U001"); user.GoogleSub = "subject";
        var originalVerifiedAt = user.EmailVerifiedAt;
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAccountBasicInfoAsync(user.ConnectionCode, "user", new()
            { FullName = "Changed", Email = "other@example.com", PhoneNumber = "0912345678" }));

        Assert.AreEqual("A Google-linked email cannot be changed through account management.", exception.Message);
        Assert.AreEqual("user@example.com", user.Email);
        Assert.AreEqual("User", user.FullName);
        Assert.AreEqual(originalVerifiedAt, user.EmailVerifiedAt);
        Assert.IsNull(_devices.Single().RevokedAt);
        Assert.IsNull(_tokens.Single().UsedAt);
        Assert.AreEqual(0, _work.Commits);
    }

    // UT014-08 / UT016-09 (Abnormal): email uniqueness is enforced across USER and STAFF domains.
    [TestMethod]
    // Thiết kế nghiệm thu: UTD-17.05-02, UTD-17.07-02.
    [TestCategory("UT205-02")]
    public async Task UT205_02_CreateAccountAsync_EmailAcrossDomains_RejectsCollisions()
    {
        // Arrange: Chuẩn bị email trùng khác loại tài khoản dù cách viết hoa khác.
        // Act: Gọi CreateAccountAsync / UpdateAccountBasicInfoAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối ở cả hai chiều và không ghi.
        var user = AddUser(email: "user@example.com");
        var staff = new Staff { StaffId = Guid.NewGuid(), StaffCode = "STAFF", Email = "staff@example.com", FullName = "Staff", Status = "active" }; _staff.Add(staff);
        var createStaffException = await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().CreateAccountAsync(new() { AccountType = "Staff", Role = "Dispatcher", FullName = "New Staff", Email = " USER@EXAMPLE.COM ", PhoneNumber = "0987654321", Password = "123456" }));
        var createUserException = await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().CreateAccountAsync(new() { AccountType = "User", Role = "Customer", FullName = "New User", Email = " STAFF@EXAMPLE.COM ", PhoneNumber = "0987654321", Password = "StrongPass1!" }));
        Assert.AreEqual("Email or phone number is already registered.", createStaffException.Message);
        Assert.AreEqual("Email or phone number is already registered.", createUserException.Message);
        Assert.AreEqual(1, _users.Count);
        Assert.AreEqual(1, _staff.Count);
        var staffException = await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().UpdateAccountBasicInfoAsync("STAFF", "staff", new() { FullName = "Staff", Email = "USER@EXAMPLE.COM" }));
        var userException = await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().UpdateAccountBasicInfoAsync(user.ConnectionCode, "user", new() { FullName = "User", Email = "STAFF@EXAMPLE.COM" }));
        Assert.AreEqual("Email or phone number is already registered.", staffException.Message);
        Assert.AreEqual("Email or phone number is already registered.", userException.Message);
        Assert.AreEqual("staff@example.com", staff.Email);
        Assert.AreEqual("user@example.com", user.Email);
        Assert.AreEqual(0, _work.Commits);
    }

    private sealed class Hasher : IPasswordHasher
    {
        public string Hash(string password) => "hashed:" + password;
        public bool Verify(string password, string? hash) => hash == Hash(password);
    }
    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
    private sealed class Work : IAuthUnitOfWork
    {
        public int Commits { get; private set; }
        public string? LastKey { get; private set; }
        public async Task<T> ExecuteAsync<T>(string key, Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
        { LastKey = key; var value = await operation(cancellationToken); Commits++; return value; }
    }
}

public class RepositoryProxy<TEntity> : DispatchProxy where TEntity : class
{
    public List<TEntity> Items { get; set; } = [];
    public IReadOnlyList<TEntity>? PageItemsOverride { get; set; }
    public Exception? SaveFailure { get; set; }
    public int Saves { get; private set; }
    public bool RegistrationChallengeRevokedWithAccountUpdate { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        var name = targetMethod!.Name; var values = args!;
        switch (name)
        {
            case "FirstOrDefaultAsync": return Task.FromResult(Items.FirstOrDefault(((Expression<Func<TEntity, bool>>)values[0]!).Compile()));
            case "ExistsAsync": return Task.FromResult(Items.Any(((Expression<Func<TEntity, bool>>)values[0]!).Compile()));
            case "GetDetailByCodeAsync":
                var code = (string)values[0]!;
                return Task.FromResult(Items.FirstOrDefault(item => item is AppUser u ? u.ConnectionCode == code : item is Staff s && s.StaffCode == code));
            case "GetPageAsync":
                var filtered = Items.Where(((Expression<Func<TEntity, bool>>)values[0]!).Compile()).OrderBy(((Expression<Func<TEntity, object>>)values[1]!).Compile()).ToArray();
                IReadOnlyList<TEntity> page = PageItemsOverride
                    ?? filtered.Skip(((int)values[2]! - 1) * (int)values[3]!).Take((int)values[3]!).ToArray();
                return Task.FromResult((page, filtered.Length));
            case "AddAsync": Items.Add((TEntity)values[0]!); return Task.CompletedTask;
            case "Update": return null;
            case "SaveChangesAsync": if (SaveFailure is not null) throw SaveFailure; Saves++; return Task.FromResult(1);
            case "RevokeAllAsync":
                foreach (var device in Items.Cast<LoginDevice>().Where(d => (bool)values[1]! ? d.StaffId == (Guid)values[0]! : d.AppUserId == (Guid)values[0]!)) device.RevokedAt = (DateTime)values[2]!;
                return Task.CompletedTask;
            case "WasRegistrationChallengeRevokedWithAccountUpdateAsync":
                return Task.FromResult(RegistrationChallengeRevokedWithAccountUpdate);
            case "InvalidateAsync":
                foreach (var token in Items.Cast<AuthToken>().Where(t => ((bool)values[1]! ? t.StaffId == (Guid)values[0]! : t.AppUserId == (Guid)values[0]!) && t.Purpose == (string)values[2]!)) token.UsedAt = (DateTime)values[3]!;
                return Task.CompletedTask;
            default: throw new NotSupportedException(name);
        }
    }
}

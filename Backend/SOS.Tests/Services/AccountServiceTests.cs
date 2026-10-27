using System.Linq.Expressions;
using System.Reflection;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using SOS.API.Extensions;
using Microsoft.AspNetCore.Authorization;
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
    private readonly Work _work = new();
    private AccountService Service() => new(
        Repo<AppUser, IUserRepository>(_users), Repo<Staff, IStaffRepository>(_staff), new Hasher(),
        Repo<LoginDevice, ILoginDeviceRepository>(_devices), Repo<AuthToken, IAuthTokenRepository>(_tokens), _work, TimeProvider.System,
        new AccountListRequestValidator(), new CreateAccountRequestValidator(), new UpdateAccountBasicInfoRequestValidator(),
        new UpdateAccountStatusRequestValidator());
    private static TInterface Repo<TEntity, TInterface>(List<TEntity> items) where TEntity : class where TInterface : class
    {
        var proxy = DispatchProxy.Create<TInterface, RepositoryProxy<TEntity>>();
        ((RepositoryProxy<TEntity>)(object)proxy).Items = items;
        return proxy;
    }
    private AppUser AddUser(string name = "User", string email = "user@example.com", string status = "active")
    {
        var user = new AppUser { AppUserId = Guid.NewGuid(), ConnectionCode = Guid.NewGuid().ToString("N"), FullName = name,
            Email = email, PhoneNumber = "0912345678", Status = status, UserType = "Customer", PasswordHash = "old", EmailVerifiedAt = DateTime.UtcNow };
        _users.Add(user);
        _devices.Add(new LoginDevice { AppUserId = user.AppUserId, LoginDeviceId = Guid.NewGuid() });
        _tokens.Add(new AuthToken { TokenId = Guid.NewGuid(), AppUserId = user.AppUserId, Purpose = "password_reset" });
        return user;
    }
    private static CreateAccountRequest Create(string type = "Staff", string role = "Dispatcher", string password = "123456") => new()
    { AccountType = type, Role = role, Password = password, FullName = " Test ", Email = " STAFF@Example.com ", PhoneNumber = "0912345678" };

    [TestMethod]
    public async Task CreateStaff_KeepsRelaxedPasswordAndNormalizesIdentity()
    {
        var result = await Service().CreateAccountAsync(Create());
        Assert.AreEqual("staff@example.com", result.Email);
        Assert.AreEqual("Test", result.FullName);
        Assert.AreEqual("hashed:123456", _staff.Single().PasswordHash);
        Assert.AreEqual("pending", result.Status);
        Assert.IsNull(_staff.Single().EmailVerifiedAt);
        Assert.IsTrue(_staff.Single().MustChangePassword);
        Assert.AreEqual(1, _work.Commits);
    }
    [TestMethod]
    public async Task CreateUser_RequiresSharedPasswordPolicyAndMatchingRole()
    {
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().CreateAccountAsync(Create("User", "Customer")));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().CreateAccountAsync(Create("User", "Administrator", "Str0ng! Pass")));
        var result = await Service().CreateAccountAsync(Create("User", "Customer", " Str0ng! Pass "));
        Assert.AreEqual("hashed: Str0ng! Pass ", _users.Single().PasswordHash);
        Assert.AreEqual("User", result.AccountType);
    }
    [TestMethod]
    public async Task CreateAndEdit_RejectDuplicateIdentityBeforeWriting()
    {
        var user = AddUser();
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().CreateAccountAsync(new CreateAccountRequest
        { AccountType = "User", Role = "Customer", FullName = "Other", Email = "USER@EXAMPLE.COM", PhoneNumber = "0987654321", Password = "Str0ng! Pass" }));
        var other = AddUser("Other", "other@example.com");
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().UpdateAccountBasicInfoAsync(other.ConnectionCode, "user",
            new UpdateAccountBasicInfoRequest { FullName = "Other", Email = user.Email, PhoneNumber = "0987654321" }));
        Assert.AreEqual("other@example.com", other.Email);
        Assert.AreEqual(2, _users.Count);
    }
    [TestMethod]
    public async Task SuspendAndRestore_DoNotReviveOldSessionsOrResetTokens()
    {
        var user = AddUser();
        await Service().UpdateAccountStatusAsync(user.ConnectionCode, "user", new() { Status = "suspended" });
        Assert.IsNotNull(_devices.Single().RevokedAt);
        Assert.IsNotNull(_tokens.Single().UsedAt);
        Assert.AreEqual($"auth:owner:{user.AppUserId:N}", _work.LastKey);
        await Service().UpdateAccountStatusAsync(user.ConnectionCode, "user", new() { Status = "active" });
        Assert.AreEqual("active", user.Status);
        Assert.IsNotNull(_devices.Single().RevokedAt);
    }
    [TestMethod]
    public async Task EmailChange_RevokesCredentialsAndClearsOldVerification()
    {
        var user = AddUser();
        await Service().UpdateAccountBasicInfoAsync(user.ConnectionCode, "user", new()
        { FullName = " New Name ", Email = " NEW@EXAMPLE.COM ", PhoneNumber = "091 234 5678" });
        Assert.AreEqual("new@example.com", user.Email);
        Assert.AreEqual("0912345678", user.PhoneNumber);
        Assert.IsNull(user.EmailVerifiedAt);
        Assert.IsNotNull(_devices.Single().RevokedAt);
        Assert.IsNotNull(_tokens.Single().UsedAt);
    }
    [TestMethod]
    public async Task List_SearchTreatsQuotesAsDataAndPagesStableResults()
    {
        AddUser("O'Connor", "one@example.com"); AddUser("Other", "two@example.com"); AddUser("O'Connor", "three@example.com", "deleted");
        var service = Service();
        var result = await service.GetAccountsAsync(new() { Search = " O'CONNOR ", PageSize = 1 });
        Assert.AreEqual(1, result.TotalCount);
        Assert.AreEqual("O'Connor", result.Items.Single().FullName);
        result = await service.GetAccountsAsync(new() { Page = 2, PageSize = 1 });
        Assert.AreEqual(2, result.TotalCount);
        Assert.AreEqual(1, result.Items.Count);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.GetAccountsAsync(new() { PageSize = 101 }));
    }
    [TestMethod]
    public async Task InvalidMutations_AreValidationErrorsAndDoNotWrite()
    {
        var user = AddUser();
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateAccountStatusAsync(user.ConnectionCode, "user", new() { Status = "inactive" }));
        Assert.AreEqual(0, _work.Commits);
        Assert.AreEqual("active", user.Status);
    }
    [TestMethod]
    public void Controller_RequiresStaffIdentityAndAdminOnlyForCreation()
    {
        var attributes = typeof(AccountController).GetCustomAttributes<AuthorizeAttribute>().ToArray();
        Assert.IsTrue(attributes.Any(a => a.Roles == "Administrator,Dispatcher,MapModerator"));
        Assert.IsTrue(attributes.Any(a => a.Policy == "StaffAccountManagement"));
        Assert.AreEqual("Administrator", typeof(AccountController).GetMethod("CreateAccount")!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
    }

    [TestMethod]
    public async Task Authorization_EnforcesRealCombinedPoliciesForStaffAndCreate()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = new string('k', 32),
            ["Jwt:Issuer"] = "tests",
            ["Jwt:Audience"] = "tests",
            ["ConnectionStrings:Redis"] = "localhost:6379"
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
            ("Administrator", "STAFF", true, true), ("Dispatcher", "STAFF", true, false), ("MapModerator", "STAFF", true, false),
            ("Customer", "USER", false, false), ("Supporter", "USER", false, false), ("Administrator", "USER", false, false)
        })
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role), new Claim("login_type", type)], "test"));
            Assert.AreEqual(manage, (await authorization.AuthorizeAsync(principal, null, list!)).Succeeded, role + ":" + type);
            Assert.AreEqual(provision, (await authorization.AuthorizeAsync(principal, null, create!)).Succeeded, "create:" + role);
        }
        Assert.IsFalse((await authorization.AuthorizeAsync(new ClaimsPrincipal(), null, list!)).Succeeded);
    }

    [TestMethod]
    public async Task StaffStatus_ProtectsSelfAndLastAdministrator()
    {
        var admin = new Staff { StaffId = Guid.NewGuid(), StaffCode = "ADMIN", Position = "Administrator", Status = "active" };
        _staff.Add(admin);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateAccountStatusAsync("ADMIN", "staff", new() { Status = "deleted" }, actorId: admin.StaffId));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateAccountStatusAsync("ADMIN", "staff", new() { Status = "suspended" }, actorId: Guid.NewGuid()));
        _staff.Add(new Staff { StaffId = Guid.NewGuid(), StaffCode = "SECOND", Position = "Administrator", Status = "active" });
        await Service().UpdateAccountStatusAsync("ADMIN", "staff", new() { Status = "suspended" }, actorId: _staff[1].StaffId);
        Assert.AreEqual("suspended", admin.Status);
    }
    [TestMethod]
    public void AccountMutations_RequireAdministrator()
    {
        foreach (var name in new[] { "UpdateAccountBasicInfo", "UpdateAccountStatus" })
            Assert.AreEqual("Administrator", typeof(AccountController).GetMethod(name)!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
    }
    [TestMethod]
    public async Task UnverifiedAccount_CannotBeRestoredAroundActivation()
    {
        var user = AddUser(status: "deleted"); user.EmailVerifiedAt = null;
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateAccountStatusAsync(user.ConnectionCode, "user", new() { Status = "active" }));
        Assert.AreEqual("deleted", user.Status);
    }
    [TestMethod]
    public async Task GoogleLinkedEmail_CannotBeReplacedThroughAccountManagement()
    {
        var user = AddUser(); user.GoogleSub = "subject";
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateAccountBasicInfoAsync(user.ConnectionCode, "user", new() { FullName = "Changed", Email = "other@example.com", PhoneNumber = "0912345678" }));
        Assert.AreEqual("user@example.com", user.Email); Assert.AreEqual("User", user.FullName);
    }

    [TestMethod]
    public async Task AccountEmailIsUniqueAcrossBothDomainsForCreateAndEdit()
    {
        var user = AddUser(email: "user@example.com");
        var staff = new Staff { StaffId = Guid.NewGuid(), StaffCode = "STAFF", Email = "staff@example.com", FullName = "Staff", Status = "active" }; _staff.Add(staff);
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().CreateAccountAsync(new() { AccountType = "Staff", Role = "Dispatcher", FullName = "New Staff", Email = " USER@EXAMPLE.COM ", PhoneNumber = "0987654321", Password = "123456" }));
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().CreateAccountAsync(new() { AccountType = "User", Role = "Customer", FullName = "New User", Email = " STAFF@EXAMPLE.COM ", PhoneNumber = "0987654321", Password = "StrongPass1!" }));
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().UpdateAccountBasicInfoAsync("STAFF", "staff", new() { FullName = "Staff", Email = "USER@EXAMPLE.COM" }));
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().UpdateAccountBasicInfoAsync(user.ConnectionCode, "user", new() { FullName = "User", Email = "STAFF@EXAMPLE.COM" }));
        Assert.AreEqual("staff@example.com", staff.Email); Assert.AreEqual("user@example.com", user.Email);
    }

    private sealed class Hasher : IPasswordHasher
    {
        public string Hash(string password) => "hashed:" + password;
        public bool Verify(string password, string? hash) => hash == Hash(password);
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
    public Exception? SaveFailure { get; set; }
    public int Saves { get; private set; }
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
                IReadOnlyList<TEntity> page = filtered.Skip(((int)values[2]! - 1) * (int)values[3]!).Take((int)values[3]!).ToArray();
                return Task.FromResult((page, filtered.Length));
            case "AddAsync": Items.Add((TEntity)values[0]!); return Task.CompletedTask;
            case "Update": return null;
            case "SaveChangesAsync": if (SaveFailure is not null) throw SaveFailure; Saves++; return Task.FromResult(1);
            case "RevokeAllAsync":
                foreach (var device in Items.Cast<LoginDevice>().Where(d => (bool)values[1]! ? d.StaffId == (Guid)values[0]! : d.AppUserId == (Guid)values[0]!)) device.RevokedAt = (DateTime)values[2]!;
                return Task.CompletedTask;
            case "InvalidateAsync":
                foreach (var token in Items.Cast<AuthToken>().Where(t => ((bool)values[1]! ? t.StaffId == (Guid)values[0]! : t.AppUserId == (Guid)values[0]!) && t.Purpose == (string)values[2]!)) token.UsedAt = (DateTime)values[3]!;
                return Task.CompletedTask;
            default: throw new NotSupportedException(name);
        }
    }
}

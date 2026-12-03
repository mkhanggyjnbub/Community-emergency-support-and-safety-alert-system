using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using SOS.BLL.DTOs.Auth;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Validators;
using SOS.DAL.Database;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Security;
using SOS.DAL.Repositories.Implementations;
using SOS.Shared.Options;

namespace SOS.Tests.Integration;

[TestClass]
public sealed class AuthPersistenceTests
{
    private string _connection = "";
    private string _schema = "";
    private readonly List<SosDbContext> _contexts = [];
    private readonly List<MemoryCache> _caches = [];
    private readonly Mailbox _mail = new();
    private static readonly JwtOptions Jwt = new() { Key = new string('k', 32), Issuer = "tests", Audience = "tests" };

    [TestInitialize]
    public async Task Initialize()
    {
        var connection = Environment.GetEnvironmentVariable("SOS_AUTH_TEST_DATABASE");
        if (string.IsNullOrEmpty(connection)) Assert.Inconclusive("Set SOS_AUTH_TEST_DATABASE to an isolated localhost database named sos_auth_test.");
        var builder = new NpgsqlConnectionStringBuilder(connection);
        Assert.IsTrue(builder.Host is "localhost" or "127.0.0.1");
        Assert.AreEqual("sos_auth_test", builder.Database);
        _schema = "auth_test_" + Guid.NewGuid().ToString("N");
        await using var admin = new NpgsqlConnection(builder.ConnectionString);
        await admin.OpenAsync();
        await using var create = new NpgsqlCommand($"CREATE SCHEMA {_schema}", admin);
        await create.ExecuteNonQueryAsync();
        builder.SearchPath = _schema + ",public";
        _connection = builder.ConnectionString;
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Database", "production_migration.sql"))) root = root.Parent;
        Assert.IsNotNull(root);
        var sql = await File.ReadAllTextAsync(Path.Combine(root.FullName, "Database", "production_migration.sql"));
        var accountTables = string.Join("\n", new[] { "ekyc_verification", "supporter_performance" }
            .Select(name => System.Text.RegularExpressions.Regex.Match(sql, $@"CREATE TABLE {name} \(.*?\n\);", System.Text.RegularExpressions.RegexOptions.Singleline).Value));
        sql = sql[sql.IndexOf("CREATE TABLE app_user (", StringComparison.Ordinal)..sql.IndexOf("CREATE TABLE ekyc_verification (", StringComparison.Ordinal)]
            .Replace("uuidv7()", "gen_random_uuid()", StringComparison.Ordinal);
        sql += accountTables.Replace("uuidv7()", "gen_random_uuid()", StringComparison.Ordinal);
        sql += """
            ALTER TABLE app_user ADD COLUMN province_code varchar(2), ADD COLUMN commune_code varchar(5);
            ALTER TABLE login_device ADD COLUMN push_token varchar(4096), ADD COLUMN push_token_updated_at timestamptz;
            ALTER TABLE supporter_performance ADD COLUMN lifecycle_data jsonb NOT NULL
                DEFAULT '{"version":1,"events":[],"summary":{}}'::jsonb;
            ALTER TABLE auth_token ADD FOREIGN KEY (app_user_id) REFERENCES app_user(app_user_id);
            ALTER TABLE auth_token ADD FOREIGN KEY (staff_id) REFERENCES staff(staff_id);
            ALTER TABLE login_device ADD FOREIGN KEY (app_user_id) REFERENCES app_user(app_user_id);
            ALTER TABLE login_device ADD FOREIGN KEY (staff_id) REFERENCES staff(staff_id);
            """;
        await using var connectionWithSchema = new NpgsqlConnection(_connection);
        await connectionWithSchema.OpenAsync();
        await using var tables = new NpgsqlCommand(sql, connectionWithSchema);
        await tables.ExecuteNonQueryAsync();
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        foreach (var context in _contexts) await context.DisposeAsync();
        foreach (var cache in _caches) cache.Dispose();
        if (string.IsNullOrEmpty(_connection)) return;
        await using var connection = new NpgsqlConnection(_connection);
        await connection.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP SCHEMA {_schema} CASCADE", connection);
        await drop.ExecuteNonQueryAsync();
    }

    [TestMethod]
    public async Task Registration_CommitsWrongAttemptsAndActivatesExactlyOnceAcrossContexts()
    {
        var challenge = await Service().InitiateRegistrationAsync(Register());
        var inspect = Context();
        var pending = await inspect.AppUsers.AsNoTracking().SingleAsync();
        Assert.AreEqual("pending", pending.Status);
        Assert.IsNull(pending.EmailVerifiedAt);
        await Assert.ThrowsExactlyAsync<AccountDisabledException>(() => Service().LoginAsync(Login()));
        var wrong = new VerifyOtpRequest { Email = pending.Email, ChallengeId = challenge.ChallengeId, Otp = "000000" };
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().VerifyRegistrationOtpAsync(wrong));
        Assert.AreEqual(1, (await inspect.AuthTokens.AsNoTracking().SingleAsync()).AttemptCount);
        var otp = new VerifyOtpRequest { Email = pending.Email, ChallengeId = challenge.ChallengeId, Otp = _mail.Otp };
        async Task<bool> Verify()
        {
            try { await Service().VerifyRegistrationOtpAsync(otp); return true; }
            catch (RequestValidationException) { return false; }
        }
        Assert.AreEqual(1, (await Task.WhenAll(Verify(), Verify())).Count(x => x));
        var active = await inspect.AppUsers.AsNoTracking().SingleAsync();
        Assert.AreEqual("active", active.Status);
        Assert.IsNotNull(active.EmailVerifiedAt);
        Assert.IsNotNull((await inspect.AuthTokens.AsNoTracking().SingleAsync()).UsedAt);
    }

    [TestMethod]
    public async Task SafetyCircleCodeLookup_MatchesLegacyCaseWithoutMatchingOtherCodes()
    {
        await Activate();
        var context = Context();
        var user = await context.AppUsers.SingleAsync();
        user.ConnectionCode = "S-a1b2c3d4e5f60718293a4b5c6d7e8f90";
        await context.SaveChangesAsync();

        var repository = new SafetyCircleRepository(Context());
        var matched = await repository.GetActiveUserByConnectionCodeAsync(
            "S-A1B2C3D4E5F60718293A4B5C6D7E8F90");
        Assert.AreEqual(user.AppUserId, matched?.AppUserId);

        user.ConnectionCode = "Sxabc";
        await context.SaveChangesAsync();
        Assert.IsNull(await repository.GetActiveUserByConnectionCodeAsync("S_ABC"));

        user.ConnectionCode = "S_abc";
        await context.SaveChangesAsync();
        Assert.AreEqual(user.AppUserId,
            (await repository.GetActiveUserByConnectionCodeAsync("S_ABC"))?.AppUserId);

        user.Status = "suspended";
        await context.SaveChangesAsync();
        Assert.IsNull(await repository.GetActiveUserByConnectionCodeAsync("S_ABC"));
    }

    [TestMethod]
    public async Task ConcurrentRefresh_RotatesOnlyOnceWithoutAuthTokenWrites()
    {
        await Activate();
        var login = await Service().LoginAsync(Login());
        var before = await Context().LoginDevices.AsNoTracking().SingleAsync();
        async Task<LoginResponse?> Rotate()
        {
            try { return await Service().RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = login.RefreshToken }); }
            catch (InvalidAuthTokenException) { return null; }
        }
        var rotations = await Task.WhenAll(Rotate(), Rotate());
        Assert.AreEqual(1, rotations.Count(x => x != null));
        var after = await Context().LoginDevices.AsNoTracking().SingleAsync();
        Assert.AreEqual(before.LoginDeviceId, after.LoginDeviceId);
        Assert.AreEqual(before.ExpiresAt, after.ExpiresAt);
        Assert.AreNotEqual(before.RefreshTokenHash, after.RefreshTokenHash);
        Assert.AreEqual(1, await Context().AuthTokens.CountAsync()); // Only the consumed registration OTP.
    }

    [TestMethod]
    public async Task LogoutRacingRefresh_LeavesSessionRevokedAndOtherDeviceActive()
    {
        await Activate();
        var first = await Service().LoginAsync(Login());
        var firstDevice = await Context().LoginDevices.AsNoTracking().SingleAsync();
        var second = await Service().LoginAsync(Login());
        LoginResponse? rotated = null;
        async Task Refresh()
        {
            try { rotated = await Service().RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = first.RefreshToken }); }
            catch (InvalidAuthTokenException) { }
        }
        await Task.WhenAll(Refresh(), Service().LogoutAsync(first.UserId, "USER", firstDevice.LoginDeviceId));
        var devices = await Context().LoginDevices.AsNoTracking().ToListAsync();
        Assert.IsNotNull(devices.Single(d => d.LoginDeviceId == firstDevice.LoginDeviceId).RevokedAt);
        Assert.IsNull(devices.Single(d => d.LoginDeviceId != firstDevice.LoginDeviceId).RevokedAt);
        Assert.IsFalse(await Service().IsAccessTokenActiveAsync(first.UserId, "USER", firstDevice.LoginDeviceId));
        await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() => Service().RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = rotated?.RefreshToken ?? first.RefreshToken }));
        await Service().RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = second.RefreshToken });
    }

    [TestMethod]
    public async Task FailedPasswordSave_RollsBackTokenConsumptionAndSessionRevocation()
    {
        await Activate();
        var login = await Service().LoginAsync(Login());
        await Service().InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = "user@example.test", LoginType = "USER" });
        var reset = await Service().VerifyForgotPasswordOtpAsync(new VerifyForgotPasswordOtpRequest { Email = "user@example.test", LoginType = "USER", Otp = _mail.Otp });
        var request = new ResetPasswordRequest { Email = "user@example.test", LoginType = "USER", ResetToken = reset, NewPassword = "An0ther!Pass", ConfirmPassword = "An0ther!Pass" };
        await Assert.ThrowsExactlyAsync<DbUpdateException>(() => Service(new OversizedHash()).ResetPasswordAsync(request));
        Assert.IsNull((await Context().AuthTokens.AsNoTracking().SingleAsync(t => t.Purpose == "password_reset")).UsedAt);
        Assert.IsNull((await Context().LoginDevices.AsNoTracking().SingleAsync()).RevokedAt);
        await Service().ResetPasswordAsync(request);
        Assert.IsNotNull((await Context().LoginDevices.AsNoTracking().SingleAsync()).RevokedAt);
        await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() => Service().RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = login.RefreshToken }));
    }

    [TestMethod]
    public async Task AccountPaging_ExecutesFiltersAndIncludesInPostgres()
    {
        await Activate();
        var context = Context();
        var user = await context.AppUsers.SingleAsync();
        user.FullName = "O'Connor";
        await context.SaveChangesAsync();
        var result = await Accounts().GetAccountsAsync(new() { Search = " O'CONNOR ", PageSize = 1 });
        Assert.AreEqual(1, result.TotalCount);
        Assert.AreEqual("O'Connor", result.Items.Single().FullName);
        Assert.IsFalse(result.Items.Single().HasEkyc);
        result = await Accounts().GetAccountsAsync(new() { Ekyc = true });
        Assert.AreEqual(0, result.TotalCount);
        result = await Accounts().GetAccountsAsync(new() { Page = 2, PageSize = 1 });
        Assert.AreEqual(1, result.TotalCount);
        Assert.AreEqual(0, result.Items.Count);
    }

    [TestMethod]
    public async Task AccountSuspension_RevokesRefreshAcrossContextsAndRestoreDoesNotReviveIt()
    {
        await Activate();
        var login = await Service().LoginAsync(Login());
        var user = await Context().AppUsers.AsNoTracking().SingleAsync();
        await Accounts().UpdateAccountStatusAsync(user.ConnectionCode, "user", new() { Status = "suspended" });
        Assert.IsNotNull((await Context().LoginDevices.AsNoTracking().SingleAsync()).RevokedAt);
        await Accounts().UpdateAccountStatusAsync(user.ConnectionCode, "user", new() { Status = "active" });
        await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() => Service().RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = login.RefreshToken }));
    }

    [TestMethod]
    public async Task ConcurrentAccountCreation_DuplicatePhoneReturnsConflictAndNoPartialAccount()
    {
        async Task<bool> Create(string email)
        {
            try
            {
                await Accounts().CreateAccountAsync(new SOS.BLL.DTOs.Account.CreateAccountRequest
                { AccountType = "staff", Role = "Dispatcher", Email = email, FullName = "Test Staff", PhoneNumber = "0912345678", Password = "123456" });
                return true;
            }
            catch (ConflictException) { return false; }
        }
        Assert.AreEqual(1, (await Task.WhenAll(Create("one@example.test"), Create("two@example.test"))).Count(success => success));
        Assert.AreEqual(1, await Context().Staff.CountAsync());
    }

    [TestMethod]
    public async Task ConcurrentUserAndStaffCreation_ReservesEmailAcrossDomains()
    {
        async Task<bool> RegisterUser()
        {
            try { await Service().InitiateRegistrationAsync(Register()); return true; }
            catch (ConflictException) { return false; }
        }
        async Task<bool> CreateStaff()
        {
            try
            {
                await Accounts().CreateAccountAsync(new SOS.BLL.DTOs.Account.CreateAccountRequest
                { AccountType = "staff", Role = "Dispatcher", Email = " USER@EXAMPLE.TEST ", FullName = "Staff", PhoneNumber = "0912345678", Password = "123456" });
                return true;
            }
            catch (ConflictException) { return false; }
        }
        Assert.AreEqual(1, (await Task.WhenAll(RegisterUser(), CreateStaff())).Count(result => result));
        Assert.AreEqual(1, await Context().AppUsers.CountAsync() + await Context().Staff.CountAsync());
    }

    private AccountService Accounts()
    {
        var context = Context();
        return new(new UserRepository(context), new StaffRepository(context), new BcryptPasswordHasher(),
            new LoginDeviceRepository(context), new AuthTokenRepository(context), new AuthUnitOfWork(context), TimeProvider.System,
            new AccountListRequestValidator(), new CreateAccountRequestValidator(), new UpdateAccountBasicInfoRequestValidator(),
            new UpdateAccountStatusRequestValidator(), new SupporterPerformanceRepository(context));
    }

    private async Task Activate()
    {
        var challenge = await Service().InitiateRegistrationAsync(Register());
        await Service().VerifyRegistrationOtpAsync(new VerifyOtpRequest { Email = "user@example.test", Otp = _mail.Otp, ChallengeId = challenge.ChallengeId });
    }
    private static RegisterRequest Register() => new() { Email = "user@example.test", FullName = "Test User", Phone = "0918765432", Password = "Str0ng!Pass" };
    private static LoginRequest Login() => new() { Username = "user@example.test", Password = "Str0ng!Pass", LoginType = "USER", DeviceIdentifier = "test-device", Platform = "web" };
    private SosDbContext Context()
    {
        var context = new SosDbContext(new DbContextOptionsBuilder<SosDbContext>()
            .UseNpgsql(_connection, o => o.UseNetTopologySuite()).Options);
        _contexts.Add(context);
        return context;
    }
    private AuthService Service(IPasswordHasher? passwordHasher = null)
    {
        var context = Context();
        var cache = new MemoryCache(new MemoryCacheOptions());
        _caches.Add(cache);
        return new AuthService(new UserRepository(context), new StaffRepository(context), new AuthTokenRepository(context),
            passwordHasher ?? new BcryptPasswordHasher(), new JwtAccessTokenProvider(Options.Create(Jwt), TimeProvider.System),
            TimeProvider.System, cache, _mail, new LoginRequestValidator(), new RegisterRequestValidator(),
            new VerifyOtpRequestValidator(), new ChangePasswordRequestValidator(), new ResetPasswordRequestValidator(),
            new LoginDeviceRepository(context), new AuthUnitOfWork(context),
            new VerificationTokenHasher(Options.Create(Jwt), new ConfigurationBuilder().Build()));
    }
    private sealed class Mailbox : IEmailSender
    {
        public string Otp { get; private set; } = "";
        public Task SendEmailAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
        {
            Otp = System.Text.RegularExpressions.Regex.Match(body, @"\d{6}").Value;
            return Task.CompletedTask;
        }
    }
    private sealed class OversizedHash : IPasswordHasher
    {
        public string Hash(string password) => new('x', 61);
        public bool Verify(string password, string? passwordHash) => true;
    }
}

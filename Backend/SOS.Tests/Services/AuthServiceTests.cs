using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Validators;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Security;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.BLL.DTOs.Auth;
using SOS.BLL.Exceptions;

namespace SOS.Tests.Services;

[TestClass]
public sealed class AuthServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 29, 1, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public async Task LoginAsync_WithValidUser_IssuesAndPersistsHashedToken()
    {
        var user = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = "user@example.com",
            FullName = "Test User",
            UserType = "Customer",
            Status = "Active",
            PasswordHash = "stored-hash",
            ContentTemplate = "Please help me",
            CountdownSeconds = 3,
            AutoRecordEvidence = true,
            NotifyContacts = false,
            ShareLiveLocation = true
        };
        var tokenRepository = new AuthTokenRepositoryStub();
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            tokenRepository,
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("signed-token", Now.AddDays(7)));

        var response = await service.LoginAsync(new LoginRequest
        {
            Username = user.Email,
            Password = "correct-password",
            LoginType = "user"
        });

        Assert.AreEqual("signed-token", response.Token);
        Assert.AreEqual(user.AppUserId, response.UserId);
        Assert.AreEqual(user.Email, response.Email);
        Assert.AreEqual(user.UserType, response.Role);
        Assert.AreEqual(user.ContentTemplate, response.ContentTemplate);
        Assert.AreEqual(user.CountdownSeconds, response.CountdownSeconds);
        Assert.AreEqual(user.AutoRecordEvidence, response.AutoRecordEvidence);
        Assert.AreEqual(user.NotifyContacts, response.NotifyContacts);
        Assert.AreEqual(user.ShareLiveLocation, response.ShareLiveLocation);
        Assert.AreEqual(AuthConstants.UserLoginType, response.LoginType);
        Assert.IsNotNull(tokenRepository.Added);
        Assert.AreEqual(user.AppUserId, tokenRepository.Added.AppUserId);
        Assert.AreNotEqual("signed-token", tokenRepository.Added.TokenHash);
        Assert.AreEqual(1, tokenRepository.SaveChangesCallCount);
    }

    [TestMethod]
    public async Task LoginAsync_WithInvalidPassword_DoesNotIssueToken()
    {
        var user = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = "user@example.com",
            FullName = "Test User",
            UserType = "Customer",
            Status = "Active",
            PasswordHash = "stored-hash"
        };
        var tokenRepository = new AuthTokenRepositoryStub();
        var tokenProvider = new AccessTokenProviderStub("signed-token", Now.AddDays(7));
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            tokenRepository,
            new PasswordHasherStub(verifyResult: false),
            tokenProvider);

        await Assert.ThrowsExactlyAsync<AuthenticationFailedException>(() =>
            service.LoginAsync(new LoginRequest
            {
                Username = user.Email,
                Password = "wrong-password",
                LoginType = AuthConstants.UserLoginType
            }));

        Assert.AreEqual(0, tokenProvider.CreateCallCount);
        Assert.IsNull(tokenRepository.Added);
    }

    [TestMethod]
    public async Task ChangePasswordAsync_HashesPasswordBeforeSaving()
    {
        var user = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = "user@example.com",
            FullName = "Test User",
            UserType = "Customer",
            Status = "Active",
            PasswordHash = "old-hash"
        };
        var userRepository = new UserRepositoryStub(user);
        var passwordHasher = new PasswordHasherStub(verifyResult: true);
        var service = CreateService(
            userRepository,
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            passwordHasher,
            new AccessTokenProviderStub("unused", Now.AddDays(7)));

        await service.ChangePasswordAsync(
            user.AppUserId,
            AuthConstants.UserLoginType,
            new ChangePasswordRequest
            {
                OldPassword = "old-password",
                NewPassword = "Str0ng!Password",
                ConfirmPassword = "Str0ng!Password"
            });

        Assert.AreEqual("hashed:Str0ng!Password", user.PasswordHash);
        Assert.AreEqual(Now.UtcDateTime, user.UpdatedAt);
        Assert.AreEqual(1, userRepository.SaveChangesCallCount);
    }

    [TestMethod]
    public async Task LogoutAsync_RejectsTokenOwnedByAnotherAccount()
    {
        var callerId = Guid.NewGuid();
        var tokenRepository = new AuthTokenRepositoryStub
        {
            Existing = new AuthToken
            {
                TokenId = Guid.NewGuid(),
                AppUserId = Guid.NewGuid(),
                Purpose = AuthConstants.AccessTokenPurpose,
                TokenHash = "irrelevant",
                ExpiresAt = Now.AddDays(1).UtcDateTime,
                CreatedAt = Now.UtcDateTime
            }
        };
        var service = CreateService(
            new UserRepositoryStub(null),
            new StaffRepositoryStub(null),
            tokenRepository,
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("unused", Now.AddDays(7)));

        await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() =>
            service.LogoutAsync(
                callerId,
                AuthConstants.UserLoginType,
                new LogoutRequest { Token = "another-token" }));
    }

    [TestMethod]
    public async Task IsAccessTokenActiveAsync_RejectsRevokedToken()
    {
        const string rawToken = "signed-token";
        var userId = Guid.NewGuid();
        var tokenRepository = new AuthTokenRepositoryStub
        {
            Existing = new AuthToken
            {
                TokenId = Guid.NewGuid(),
                AppUserId = userId,
                Purpose = AuthConstants.AccessTokenPurpose,
                TokenHash = Convert.ToBase64String(
                    SHA256.HashData(Encoding.UTF8.GetBytes(rawToken))),
                ExpiresAt = Now.AddDays(1).UtcDateTime,
                UsedAt = Now.UtcDateTime,
                CreatedAt = Now.AddDays(-1).UtcDateTime
            }
        };
        var service = CreateService(
            new UserRepositoryStub(null),
            new StaffRepositoryStub(null),
            tokenRepository,
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("unused", Now.AddDays(7)));

        var active = await service.IsAccessTokenActiveAsync(
            userId,
            AuthConstants.UserLoginType,
            rawToken);

        Assert.IsFalse(active);
    }

    [TestMethod]
    public async Task LoginAsync_WithSuspendedAccount_ThrowsAccountDisabled()
    {
        var user = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = "user@example.com",
            FullName = "Test User",
            UserType = "Customer",
            Status = "suspended",
            PasswordHash = "stored-hash"
        };
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("signed-token", Now.AddDays(7)));

        await Assert.ThrowsExactlyAsync<AccountDisabledException>(() =>
            service.LoginAsync(new LoginRequest
            {
                Username = user.Email,
                Password = "correct-password",
                LoginType = AuthConstants.UserLoginType
            }));
    }

    [TestMethod]
    public async Task LoginAsync_WithMissingPassword_ThrowsValidationBeforeLookup()
    {
        var service = CreateService(
            new UserRepositoryStub(null),
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("signed-token", Now.AddDays(7)));

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.LoginAsync(new LoginRequest
            {
                Username = "user@example.com",
                Password = "",
                LoginType = "user"
            }));

        CollectionAssert.Contains(exception.Errors.ToArray(), "Password is required.");
    }

    [TestMethod]
    public async Task Registration_WithValidOtp_CreatesCustomerWithHashedPassword()
    {
        var userRepository = new UserRepositoryStub(null);
        var emailSender = new EmailSenderStub();
        var service = CreateService(
            userRepository,
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("unused", Now.AddDays(7)),
            emailSender);

        await service.InitiateRegistrationAsync(ValidRegisterRequest("New.User@Example.com "));
        await service.VerifyRegistrationOtpAsync(new VerifyOtpRequest
        {
            Email = "new.user@example.com",
            Otp = emailSender.LastOtp
        });

        var created = userRepository.Added;
        Assert.IsNotNull(created);
        Assert.AreEqual("new.user@example.com", created.Email);
        Assert.AreEqual("0918765432", created.PhoneNumber);
        Assert.AreEqual("hashed:Str0ng!Pass", created.PasswordHash);
        Assert.AreEqual(AuthConstants.CustomerUserType, created.UserType);
        Assert.AreEqual(AuthConstants.ActiveStatus, created.Status);
        Assert.AreEqual(1, userRepository.SaveChangesCallCount);
    }

    [TestMethod]
    public async Task Registration_WithExistingEmail_ThrowsConflict()
    {
        var existing = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = "new.user@example.com",
            FullName = "Existing",
            UserType = "Customer",
            Status = "active"
        };
        var emailSender = new EmailSenderStub();
        var service = CreateService(
            new UserRepositoryStub(existing),
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("unused", Now.AddDays(7)),
            emailSender);

        await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            service.InitiateRegistrationAsync(ValidRegisterRequest("new.user@example.com")));

        Assert.IsNull(emailSender.LastBody);
    }

    [TestMethod]
    public async Task Registration_WithWrongOtp_InvalidatesAfterTooManyAttempts()
    {
        var userRepository = new UserRepositoryStub(null);
        var emailSender = new EmailSenderStub();
        var service = CreateService(
            userRepository,
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("unused", Now.AddDays(7)),
            emailSender);
        await service.InitiateRegistrationAsync(ValidRegisterRequest("new.user@example.com"));
        var wrongOtp = emailSender.LastOtp == "000000" ? "111111" : "000000";
        var attempt = new VerifyOtpRequest { Email = "new.user@example.com", Otp = wrongOtp };

        for (var i = 0; i < 5; i++)
            await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
                service.VerifyRegistrationOtpAsync(attempt));

        // Even the correct OTP no longer works once the attempt limit is exhausted.
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.VerifyRegistrationOtpAsync(new VerifyOtpRequest
            {
                Email = "new.user@example.com",
                Otp = emailSender.LastOtp
            }));

        Assert.AreEqual("OTP expired or invalid email.", exception.Message);
        Assert.IsNull(userRepository.Added);
    }

    [TestMethod]
    public void BcryptPasswordHasher_WithMalformedHash_ReturnsFalse()
    {
        var passwordHasher = new BcryptPasswordHasher();

        Assert.IsFalse(passwordHasher.Verify("password", "plain-text-password"));
    }

    private static RegisterRequest ValidRegisterRequest(string email) =>
        new()
        {
            FullName = "New User",
            Phone = "091 876 5432",
            Email = email,
            Password = "Str0ng!Pass"
        };

    private static AuthService CreateService(
        IUserRepository userRepository,
        IStaffRepository staffRepository,
        IAuthTokenRepository tokenRepository,
        IPasswordHasher passwordHasher,
        IAccessTokenProvider tokenProvider,
        EmailSenderStub? emailSender = null) =>
        new(
            userRepository,
            staffRepository,
            tokenRepository,
            passwordHasher,
            tokenProvider,
            new TestTimeProvider(Now),
            new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()),
            emailSender ?? new EmailSenderStub(),
            new LoginRequestValidator(),
            new RegisterRequestValidator(),
            new VerifyOtpRequestValidator(),
            new ChangePasswordRequestValidator(),
            new LogoutRequestValidator());

    private sealed class UserRepositoryStub(AppUser? entity)
        : GenericRepositoryStub<AppUser>(entity), IUserRepository
    {
        public AppUser? Added { get; private set; }

        public override Task AddAsync(
            AppUser entityToAdd,
            CancellationToken cancellationToken = default)
        {
            Added = entityToAdd;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AppUser>> GetUsersAsync(string? role, string? status, string? search, bool? ekyc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<AppUser>>([]);
        public IQueryable<AppUser> GetUsersQuery() => Array.Empty<AppUser>().AsQueryable();
        public Task<AppUser?> GetDetailByCodeAsync(string code, CancellationToken cancellationToken = default) => Task.FromResult<AppUser?>(null);
    }

    private sealed class StaffRepositoryStub(Staff? entity)
        : GenericRepositoryStub<Staff>(entity), IStaffRepository
    {
        public Task<IReadOnlyList<Staff>> GetStaffsAsync(string? role, string? status, string? search, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Staff>>([]);
        public IQueryable<Staff> GetStaffsQuery() => Array.Empty<Staff>().AsQueryable();
        public Task<Staff?> GetDetailByCodeAsync(string code, CancellationToken cancellationToken = default) => Task.FromResult<Staff?>(null);
    }

    private sealed class AuthTokenRepositoryStub()
        : GenericRepositoryStub<AuthToken>(null), IAuthTokenRepository
    {
        public AuthToken? Existing { get; init; }
        public AuthToken? Added { get; private set; }

        public override Task<AuthToken?> FirstOrDefaultAsync(
            Expression<Func<AuthToken, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                Existing is not null && predicate.Compile()(Existing)
                    ? Existing
                    : null);

        public override Task AddAsync(
            AuthToken entity,
            CancellationToken cancellationToken = default)
        {
            Added = entity;
            return Task.CompletedTask;
        }
    }

    private abstract class GenericRepositoryStub<TEntity>(TEntity? entity)
        : IGenericRepository<TEntity> where TEntity : class
    {
        public int SaveChangesCallCount { get; private set; }

        public Task<TEntity?> GetByIdAsync(
            object[] keyValues,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<TEntity?>(null);

        public Task<IReadOnlyList<TEntity>> GetAllAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TEntity>>([]);

        public virtual Task<TEntity?> FirstOrDefaultAsync(
            Expression<Func<TEntity, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                entity is not null && predicate.Compile()(entity)
                    ? entity
                    : null);

        public Task<bool> ExistsAsync(
            Expression<Func<TEntity, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(entity is not null && predicate.Compile()(entity));

        public Task<int> CountAsync(
            Expression<Func<TEntity, bool>>? predicate = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(entity is null ? 0 : 1);

        public virtual Task AddAsync(
            TEntity entityToAdd,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AddRangeAsync(
            IEnumerable<TEntity> entities,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public void Update(TEntity entityToUpdate) { }
        public void Delete(TEntity entityToDelete) { }
        public void DeleteRange(IEnumerable<TEntity> entities) { }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }
    }

    private sealed class PasswordHasherStub(bool verifyResult) : IPasswordHasher
    {
        public bool Verify(string password, string? passwordHash) => verifyResult;
        public string Hash(string password) => $"hashed:{password}";
    }

    private sealed class AccessTokenProviderStub(string token, DateTimeOffset expiresAt)
        : IAccessTokenProvider
    {
        public int CreateCallCount { get; private set; }

        public IssuedAccessToken Create(
            Guid subjectId,
            string role,
            string loginType,
            string email)
        {
            CreateCallCount++;
            return new IssuedAccessToken(token, expiresAt.UtcDateTime);
        }
    }

    private sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class EmailSenderStub : IEmailSender
    {
        public string? LastBody { get; private set; }

        public string LastOtp => System.Text.RegularExpressions.Regex.Match(LastBody ?? string.Empty, @"\d{6}").Value;

        public Task SendEmailAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
        {
            LastBody = body;
            return Task.CompletedTask;
        }
    }
}

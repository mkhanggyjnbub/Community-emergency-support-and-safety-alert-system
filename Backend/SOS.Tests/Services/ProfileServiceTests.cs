using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.Profile;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.Validators;
using SOS.DAL.Entities;
using SOS.DAL.Exceptions;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.Policies.Credibility;

namespace SOS.Tests.Services;

[TestClass]
public sealed class ProfileServiceTests
{
    private readonly AppUser _user = new() { AppUserId = Guid.NewGuid(), FullName = "Old", Email = "u@example.test", PhoneNumber = "0912345678", Address = "Vĩnh Long - Trà Ôn", Gender = "Other", DateOfBirth = new DateOnly(2000,1,1), AvatarUrl = "https://example.test/old.png" };
    private readonly AvatarStore _storage = new();
    private RepositoryProxy<AppUser>? _lastUserRepository;
    private RepositoryProxy<Staff>? _lastStaffRepository;
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jC3sAAAAASUVORK5CYII=");
    private ProfileService Service(Exception? saveFailure = null, bool exists = true, bool duplicatePhone = false,
        Staff? staffProfile = null, bool userPageReturnsEmpty = false,
        ILogger<ProfileService>? logger = null, IAuthUnitOfWork? work = null,
        IRescueArrivalService? rescueArrival = null, CredibilityAccessPolicy? credibilityPolicy = null)
    {
        var users = DispatchProxy.Create<IUserRepository, RepositoryProxy<AppUser>>();
        var proxy = (RepositoryProxy<AppUser>)(object)users;
        _lastUserRepository = proxy;
        if (exists) proxy.Items.Add(_user);
        if (duplicatePhone) proxy.Items.Add(new AppUser { AppUserId = Guid.NewGuid(), PhoneNumber = "0987654321" });
        if (userPageReturnsEmpty) proxy.PageItemsOverride = [];
        proxy.SaveFailure = saveFailure;
        var staff = DispatchProxy.Create<IStaffRepository, RepositoryProxy<Staff>>();
        _lastStaffRepository = (RepositoryProxy<Staff>)(object)staff;
        if (staffProfile is not null) _lastStaffRepository.Items.Add(staffProfile);
        var addresses = SOS.API.Configurations.ProfileAddressConfiguration.Load(AppContext.BaseDirectory);
        return new(users, staff, _storage, new UpdateProfileRequestValidator(addresses),
            logger ?? NullLogger<ProfileService>.Instance, work ?? new Work(), addresses,
            rescueArrival, credibilityPolicy);
    }
    private sealed class Work : IAuthUnitOfWork
    {
        public Task<T> ExecuteAsync<T>(string key, Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
            => operation(cancellationToken);
    }
    private sealed class ArrivalServiceStub : IRescueArrivalService
    {
        public Guid SupporterUserId { get; private set; }
        public double Latitude { get; private set; }
        public double Longitude { get; private set; }

        public Task EvaluateAsync(Guid supporterUserId, double latitude, double longitude,
            CancellationToken cancellationToken = default)
        {
            SupporterUserId = supporterUserId;
            Latitude = latitude;
            Longitude = longitude;
            return Task.CompletedTask;
        }
    }
    [TestMethod]
    [TestCategory("UT047-01")]
    public async Task ExplicitClearFlags_CannotEraseRequiredProfileFields()
    {
        _user.PasswordHash = "private-hash"; _user.Status = "active";
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearPhoneNumber = true }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearAddress = true }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearDateOfBirth = true }));
        Assert.AreEqual("0912345678", _user.PhoneNumber); Assert.AreEqual("Vĩnh Long - Trà Ôn", _user.Address); Assert.IsNotNull(_user.DateOfBirth);
        Assert.AreEqual("private-hash", _user.PasswordHash); Assert.AreEqual("active", _user.Status);
    }
    [TestMethod]
    public async Task ActiveSupporterCanChangeSupportAvailability()
    {
        _user.UserType = "Supporter";
        _user.Status = "active";
        _user.SupporterStatus = "active";

        var result = await Service().UpdateSupportAvailabilityAsync(
            _user.AppUserId, "USER", true);

        Assert.IsTrue(result.IsAvailableForSupport);
        Assert.IsTrue(_user.IsAvailableForSupport);
        Assert.AreEqual(1, _lastUserRepository!.Saves);
    }

    [TestMethod]
    public async Task InactiveSupporterCannotEnableSupportAvailability()
    {
        _user.UserType = "Supporter";
        _user.Status = "active";
        _user.SupporterStatus = "suspended";

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            Service().UpdateSupportAvailabilityAsync(_user.AppUserId, "USER", true));

        Assert.IsFalse(_user.IsAvailableForSupport);
        Assert.AreEqual(0, _lastUserRepository!.Saves);
    }
    [TestMethod]
    public async Task SupporterBelowFiftyCannotEnableButCanDisableAvailability()
    {
        _user.UserType = "Supporter";
        _user.Status = "active";
        _user.SupporterStatus = "active";
        _user.CredibilityScore = 49;
        _user.IsAvailableForSupport = true;
        var service = Service(credibilityPolicy: new CredibilityAccessPolicy());

        await Assert.ThrowsExactlyAsync<CredibilityAccessException>(() =>
            service.UpdateSupportAvailabilityAsync(_user.AppUserId, "USER", true));
        var disabled = await service.UpdateSupportAvailabilityAsync(_user.AppUserId, "USER", false);

        Assert.IsFalse(disabled.IsAvailableForSupport);
    }
    [TestMethod]
    public async Task DisablingSupportAvailabilityClearsRoutingLocation()
    {
        _user.UserType = "Supporter";
        _user.Status = "active";
        _user.SupporterStatus = "active";
        _user.IsAvailableForSupport = true;
        _user.SupportLocation = new NetTopologySuite.Geometries.Point(106.7, 10.776) { SRID = 4326 };
        _user.SupportLocationCapturedAt = DateTime.UtcNow;

        var result = await Service().UpdateSupportAvailabilityAsync(
            _user.AppUserId, "USER", false);

        Assert.IsFalse(result.IsAvailableForSupport);
        Assert.IsNull(_user.SupportLocation);
        Assert.IsNull(_user.SupportLocationCapturedAt);
        Assert.AreEqual(1, _lastUserRepository!.Saves);
    }
    [TestMethod]
    public async Task AvailableSupporterCanRefreshRoutingLocation()
    {
        _user.UserType = "Supporter";
        _user.Status = "active";
        _user.SupporterStatus = "active";
        _user.IsAvailableForSupport = true;
        var capturedAt = DateTimeOffset.UtcNow.AddSeconds(-5);

        await Service().UpdateSupportLocationAsync(_user.AppUserId, "USER",
            new UpdateSupportLocationRequest(10.776, 106.7, capturedAt));

        Assert.IsNotNull(_user.SupportLocation);
        Assert.AreEqual(106.7, _user.SupportLocation.X, 0.000001);
        Assert.AreEqual(10.776, _user.SupportLocation.Y, 0.000001);
        Assert.AreEqual(capturedAt.UtcDateTime, _user.SupportLocationCapturedAt);
        Assert.AreEqual(1, _lastUserRepository!.Saves);
    }

    [TestMethod]
    public async Task FreshSupportLocationEvaluatesAutomaticArrival()
    {
        _user.UserType = "Supporter";
        _user.Status = "active";
        _user.SupporterStatus = "active";
        _user.IsAvailableForSupport = true;
        var arrival = new ArrivalServiceStub();

        await Service(rescueArrival: arrival).UpdateSupportLocationAsync(
            _user.AppUserId,
            "USER",
            new UpdateSupportLocationRequest(10.776, 106.7, DateTimeOffset.UtcNow.AddSeconds(-1)));

        Assert.AreEqual(_user.AppUserId, arrival.SupporterUserId);
        Assert.AreEqual(10.776, arrival.Latitude, 0.000001);
        Assert.AreEqual(106.7, arrival.Longitude, 0.000001);
    }

    [TestMethod]
    public async Task UnavailableSupporterCannotRefreshRoutingLocation()
    {
        _user.UserType = "Supporter";
        _user.Status = "active";
        _user.SupporterStatus = "active";
        _user.IsAvailableForSupport = false;

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            Service().UpdateSupportLocationAsync(_user.AppUserId, "USER",
                new UpdateSupportLocationRequest(10.776, 106.7, DateTimeOffset.UtcNow)));

        Assert.IsNull(_user.SupportLocation);
        Assert.AreEqual(0, _lastUserRepository!.Saves);
    }

    [TestMethod]
    public async Task StaleSupportLocationIsRejectedBeforeLookup()
    {
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateSupportLocationAsync(_user.AppUserId, "USER",
                new UpdateSupportLocationRequest(10.776, 106.7, DateTimeOffset.UtcNow.AddMinutes(-11))));

        Assert.AreEqual(0, _lastUserRepository!.Saves);
    }
    [TestMethod]
    public async Task OlderSupportLocationDoesNotOverwriteLatestSample()
    {
        _user.UserType = "Supporter";
        _user.Status = "active";
        _user.SupporterStatus = "active";
        _user.IsAvailableForSupport = true;
        _user.SupportLocation = new NetTopologySuite.Geometries.Point(106.8, 10.8) { SRID = 4326 };
        _user.SupportLocationCapturedAt = DateTime.UtcNow.AddSeconds(-5);

        await Service().UpdateSupportLocationAsync(_user.AppUserId, "USER",
            new UpdateSupportLocationRequest(10.7, 106.7,
                new DateTimeOffset(_user.SupportLocationCapturedAt.Value.AddSeconds(-1), TimeSpan.Zero)));

        Assert.AreEqual(106.8, _user.SupportLocation.X, 0.000001);
        Assert.AreEqual(10.8, _user.SupportLocation.Y, 0.000001);
        Assert.AreEqual(0, _lastUserRepository!.Saves);
    }
    [TestMethod]
    [TestCategory("UT047-02")]
    public async Task ConflictingClearAndReplacement_IsRejected()
    {
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearPhoneNumber = true, PhoneNumber = "0912345678" }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearAddress = true, Address = "Address" }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearDateOfBirth = true, DateOfBirth = new DateOnly(2000,1,1) }));
        Assert.AreEqual("Vĩnh Long - Trà Ôn", _user.Address);
    }
    private static UpdateProfileRequest Photo(byte[]? content = null, string name = "photo.png", long? declared = null) => new()
    { Avatar = new MemoryStream(content ?? Png), AvatarFileName = name, AvatarSizeBytes = declared ?? (content ?? Png).Length, AvatarContentType = "application/octet-stream" };
    [TestMethod]
    [DataRow("phone")]
    [DataRow("address")]
    [DataRow("gender")]
    [DataRow("dob")]
    public async Task UpdateRequiresCompleteProfileBeforeUploadingAvatar(string missing)
    {
        if (missing == "phone") _user.PhoneNumber = null;
        if (missing == "address") _user.Address = "Legacy address";
        if (missing == "gender") _user.Gender = null;
        if (missing == "dob") _user.DateOfBirth = null;
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateProfileAsync(_user.AppUserId, "USER", Photo()));
        Assert.HasCount(0, _storage.Uploaded);
        Assert.AreEqual("https://example.test/old.png", _user.AvatarUrl);
    }
    [TestMethod]
    [DataRow(false, true)]
    [DataRow(true, true)]
    [DataRow(true, false)]
    [TestCategory("UT046-01")]
    public async Task OwnProfileIncludesPasswordAndGoogleFlagsWithoutCredentials(bool hasPassword, bool googleLinked)
    {
        _user.PasswordHash = hasPassword ? "private-password-hash" : null;
        _user.GoogleSub = googleLinked ? "private-google-subject" : null;
        var response = await Service().GetProfileAsync(_user.AppUserId, "USER");
        Assert.AreEqual(hasPassword, response.HasPassword);
        Assert.AreEqual(googleLinked, response.IsGoogleLinked);
        var json = System.Text.Json.JsonSerializer.Serialize(response);
        Assert.IsFalse(json.Contains("private-password-hash"));
        Assert.IsFalse(json.Contains("private-google-subject"));
    }
    [TestMethod]
    [TestCategory("UT046-02")]
    public async Task GetProfileAsync_ForStaff_ReturnsStaffProfile()
    {
        var employee = new Staff
        {
            StaffId = Guid.NewGuid(), FullName = "Dispatcher", Email = "staff@example.test",
            Position = "Dispatcher", Status = "active"
        };

        var result = await Service(staffProfile: employee).GetProfileAsync(employee.StaffId, "STAFF");

        Assert.AreEqual(employee.StaffId, result.Id);
        Assert.AreEqual("Dispatcher", result.FullName);
    }
    [TestMethod]
    [TestCategory("UT046-03")]
    public async Task GetProfileAsync_WithUnsupportedLoginType_ThrowsValidationException()
    {
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().GetProfileAsync(_user.AppUserId, "UNKNOWN"));

        Assert.AreEqual("Unsupported login type.", exception.Message);
    }
    [TestMethod]
    [TestCategory("UT046-04")]
    public async Task GetProfileAsync_WhenProfileDoesNotExist_ThrowsKeyNotFound()
    {
        var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            Service(exists: false).GetProfileAsync(_user.AppUserId, "USER"));

        Assert.AreEqual("Profile not found.", exception.Message);
    }
    [TestMethod]
    [TestCategory("UT046-05")]
    public async Task GetProfileAsync_WhenPagedLookupIsEmpty_UsesFallbackLookup()
    {
        _user.PasswordHash = "password-hash";
        _user.GoogleSub = "google-subject";

        var result = await Service(userPageReturnsEmpty: true)
            .GetProfileAsync(_user.AppUserId, "USER");

        Assert.AreEqual(_user.AppUserId, result.Id);
        Assert.IsTrue(result.HasPassword);
        Assert.IsTrue(result.IsGoogleLinked);
    }
    [TestMethod]
    [TestCategory("UT047-03")]
    public async Task InvalidProfile_IsRejectedBeforeUpload()
    {
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { PhoneNumber = "invalid" }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)) }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { FullName = new string('x', 151) }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { Gender = "invalid" }));
        Assert.AreEqual(0, _storage.Uploaded.Count);
    }
    [TestMethod]
    [TestCategory("UT047-04")]
    public async Task DuplicatePhone_IsConflictBeforeUpload()
    {
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service(duplicatePhone: true).UpdateProfileAsync(_user.AppUserId, "USER", new() { PhoneNumber = "098 765 4321" }));
        Assert.AreEqual(0, _storage.Uploaded.Count);
        Assert.AreEqual("0912345678", _user.PhoneNumber);
    }
    [TestMethod]
    [TestCategory("UT047-05")]
    public async Task EmptyFields_DoNotEraseExistingValues()
    {
        await Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { FullName = " ", PhoneNumber = "", Address = "", Gender = "" });
        Assert.AreEqual("Old", _user.FullName); Assert.AreEqual("Vĩnh Long - Trà Ôn", _user.Address);
        Assert.AreEqual("0912345678", _user.PhoneNumber); Assert.AreEqual(new DateOnly(2000,1,1), _user.DateOfBirth);
        await Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { FullName = " New ", Address = " vĩnh long - trà ôn " });
        Assert.AreEqual("New", _user.FullName); Assert.AreEqual("Vĩnh Long - Trà Ôn", _user.Address);
    }
    [TestMethod]
    public async Task Images_RejectWrongExtensionsSignaturesAndSize()
    {
        var service = Service();
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.UpdateProfileAsync(_user.AppUserId, "USER", Photo(name: "photo.gif")));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.UpdateProfileAsync(_user.AppUserId, "USER", Photo(name: "photo.jpg")));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.UpdateProfileAsync(_user.AppUserId, "USER", Photo(content: new byte[40])));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.UpdateProfileAsync(_user.AppUserId, "USER", Photo(declared: 5 * 1024 * 1024 + 1)));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.UpdateProfileAsync(_user.AppUserId, "USER", Photo(new byte[5 * 1024 * 1024 + 1], declared: 1)));
        Assert.AreEqual(0, _storage.Uploaded.Count);
        new UpdateProfileRequestValidator(SOS.API.Configurations.ProfileAddressConfiguration.Load(AppContext.BaseDirectory))
            .ValidateAndThrow(Photo(declared: 5 * 1024 * 1024));
        Assert.AreEqual("image/jpeg", UpdateProfileRequestValidator.ValidateImage(new byte[] {255,216,255,217}, "PHOTO.JPEG", "image/jpeg"));
    }
    [TestMethod]
    [TestCategory("UT047-07")]
    public async Task SuccessfulAvatar_UsesNewPublicIdAndVerifiedMime()
    {
        await Service().UpdateProfileAsync(_user.AppUserId, "USER", Photo());
        Assert.AreEqual(1, _storage.Uploaded.Count); Assert.AreEqual(0, _storage.Deleted.Count);
        Assert.AreEqual("image/png", _storage.Mime);
        Assert.AreEqual("https://example.test/new.png", _user.AvatarUrl);
        StringAssert.StartsWith(_storage.Uploaded[0], $"avatars/user/{_user.AppUserId:N}/");
    }

    // UT047-06: the exact avatar size limit is accepted by the service upload path.
    [TestMethod]
    [TestCategory("UT047-06")]
    public async Task AvatarAtFiveMegabyteLimit_IsAcceptedAndUploadedAsPng()
    {
        var content = new byte[UpdateProfileRequestValidator.MaxAvatarBytes];
        Png.CopyTo(content, 0);

        await Service().UpdateProfileAsync(_user.AppUserId, "USER", Photo(content));

        Assert.HasCount(1, _storage.Uploaded);
        Assert.AreEqual("image/png", _storage.Mime);
        Assert.AreEqual("https://example.test/new.png", _user.AvatarUrl);
        Assert.AreEqual(1, _lastUserRepository!.Saves);
    }
    [TestMethod]
    [TestCategory("UT047-08")]
    public async Task FailedDatabaseSave_CleansNewUpload()
    {
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service(new PersistenceConflictException(new Exception())).UpdateProfileAsync(_user.AppUserId, "USER", Photo()));
        CollectionAssert.AreEqual(_storage.Uploaded, _storage.Deleted);
    }
    [TestMethod]
    [TestCategory("UT047-09")]
    public async Task MissingProfile_DoesNotUpload_AndStorageFailureHasSafeMessage()
    {
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service(exists: false).UpdateProfileAsync(_user.AppUserId, "USER", Photo()));
        Assert.AreEqual(0, _storage.Uploaded.Count);
        _storage.Fail = true;
        await Assert.ThrowsExactlyAsync<ProfileStorageUnavailableException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", Photo()));
        Assert.AreEqual("https://example.test/old.png", _user.AvatarUrl);
        CollectionAssert.AreEqual(_storage.Uploaded, _storage.Deleted);
    }
    [TestMethod]
    [TestCategory("UT047-10")]
    public async Task UpdateProfileAsync_ForStaff_UpdatesFieldsAndSavesStaffRepository()
    {
        var employee = new Staff
        {
            StaffId = Guid.NewGuid(),
            FullName = "Old staff",
            PhoneNumber = "0900000000",
            Status = "active"
        };

        var result = await Service(staffProfile: employee).UpdateProfileAsync(
            employee.StaffId,
            "STAFF",
            new UpdateProfileRequest
            {
                FullName = "  Updated staff  ",
                PhoneNumber = "098 765 4321"
            });

        Assert.AreEqual("Updated staff", result.FullName);
        Assert.AreEqual("0987654321", result.PhoneNumber);
        Assert.AreEqual("Updated staff", employee.FullName);
        Assert.AreEqual("0987654321", employee.PhoneNumber);
        Assert.AreEqual(1, _lastStaffRepository!.Saves);
    }

    [TestMethod]
    [TestCategory("UT047-11")]
    public async Task UpdateProfileAsync_WhenSaveAndCleanupFail_PropagatesSaveFailureAndLogsCleanupWarning()
    {
        var saveFailure = new InvalidOperationException("Database save failed.");
        var logger = new LoggerStub<ProfileService>();
        _storage.DeleteFail = true;

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            Service(saveFailure: saveFailure, logger: logger).UpdateProfileAsync(
                _user.AppUserId, "USER", Photo()));

        Assert.AreSame(saveFailure, exception);
        Assert.HasCount(1, _storage.Uploaded);
        Assert.HasCount(1, _storage.Deleted);
        Assert.IsTrue(logger.Messages.Any(message =>
            message.Contains("Could not clean up", StringComparison.Ordinal)));
    }
    [TestMethod]
    [DataRow("approved", true)]
    [DataRow("pending", false)]
    [DataRow("rejected", false)]
    public async Task ProfileEkycFlagUsesApprovedIdentityRecord(string status, bool expected)
    {
        _user.EmailVerifiedAt = DateTime.UtcNow;
        _user.EkycVerifications.Add(new EkycVerification { AppUserId = _user.AppUserId, Status = status });
        var result = await Service().GetProfileAsync(_user.AppUserId, "USER");
        Assert.AreEqual(expected, result.IsEkycVerified);
    }
    [TestMethod]
    [DataRow(true, "approved", true)]
    [DataRow(false, "approved", true)]
    [DataRow(true, "pending", false)]
    [DataRow(false, "rejected", false)]
    public async Task AvailabilityResponseKeepsPersistedEkycStatus(bool available, string status, bool expected)
    {
        _user.UserType = "Supporter";
        _user.Status = "active";
        _user.SupporterStatus = "active";
        _user.EkycVerifications.Add(new EkycVerification { AppUserId = _user.AppUserId, Status = status });
        var result = await Service().UpdateSupportAvailabilityAsync(_user.AppUserId, "USER", available);
        Assert.AreEqual(available, result.IsAvailableForSupport);
        Assert.AreEqual(expected, result.IsEkycVerified);
        Assert.AreEqual(status, _user.EkycVerifications.Single().Status);
    }
    [TestMethod]
    public async Task ReplacedAvatarIsDeletedOnlyAfterTransactionCommits()
    {
        _user.AvatarUrl = "https://example.test/owned.png";
        var work = new CommitWork(() => Assert.HasCount(0, _storage.Deleted));
        await Service(work: work).UpdateProfileAsync(_user.AppUserId, "USER", Photo());
        Assert.IsTrue(work.Committed);
        CollectionAssert.AreEqual(new[] { $"avatars/user/{_user.AppUserId:N}/old" }, _storage.Deleted);
    }

    [TestMethod]
    public async Task CommitFailureDoesNotDeletePreviousAvatar()
    {
        _user.AvatarUrl = "https://example.test/owned.png";
        var work = new CommitWork(() => throw new InvalidOperationException("Commit failed."));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            Service(work: work).UpdateProfileAsync(_user.AppUserId, "USER", Photo()));
        Assert.HasCount(0, _storage.Deleted);
    }

    [TestMethod]
    public async Task OldAvatarCleanupFailureDoesNotFailCommittedProfileUpdate()
    {
        _user.AvatarUrl = "https://example.test/owned.png";
        _storage.DeleteFail = true;
        var logger = new LoggerStub<ProfileService>();
        var result = await Service(logger: logger).UpdateProfileAsync(_user.AppUserId, "USER", Photo());
        Assert.AreEqual("https://example.test/new.png", result.AvatarUrl);
        Assert.IsTrue(logger.Messages.Any(m => m.Contains("replaced profile avatar")));
    }

    [TestMethod]
    public async Task UpdateWithoutNewImageKeepsPreviousAvatar()
    {
        _user.AvatarUrl = "https://example.test/owned.png";
        await Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { FullName = "Updated" });
        Assert.HasCount(0, _storage.Deleted);
        Assert.AreEqual("https://example.test/owned.png", _user.AvatarUrl);
    }

    private sealed class CommitWork(Action beforeCommit) : IAuthUnitOfWork
    {
        public bool Committed { get; private set; }
        public async Task<T> ExecuteAsync<T>(string key, Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
        {
            var result = await operation(cancellationToken);
            beforeCommit();
            Committed = true;
            return result;
        }
    }
    private sealed class AvatarStore : IAvatarStorage
    {
        public string? GetOwnedPublicId(string? url, string prefix) =>
            url == "https://example.test/owned.png" ? prefix + "old" : null;
        public List<string> Uploaded { get; } = [];
        public List<string> Deleted { get; } = [];
        public string? Mime { get; private set; }
        public bool Fail { get; set; }
        public bool DeleteFail { get; set; }
        public Task<string> UploadAsync(string id, Stream content, string name, string? mime, long size, CancellationToken ct = default)
        { Uploaded.Add(id); Mime = mime; if (Fail) throw new AvatarStorageException(); return Task.FromResult("https://example.test/new.png"); }
        public Task DeleteAsync(string id, CancellationToken ct = default)
        {
            Deleted.Add(id);
            if (DeleteFail) throw new InvalidOperationException("Avatar cleanup failed.");
            return Task.CompletedTask;
        }
    }
    private sealed class LoggerStub<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }
}

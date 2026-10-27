using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.Profile;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Validators;
using SOS.DAL.Entities;
using SOS.DAL.Exceptions;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class ProfileServiceTests
{
    private readonly AppUser _user = new() { AppUserId = Guid.NewGuid(), FullName = "Old", Email = "u@example.test", PhoneNumber = "0912345678", Address = "Old address", Gender = "Other", DateOfBirth = new DateOnly(2000,1,1), AvatarUrl = "https://example.test/old.png" };
    private readonly AvatarStore _storage = new();
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jC3sAAAAASUVORK5CYII=");
    private ProfileService Service(Exception? saveFailure = null, bool exists = true, bool duplicatePhone = false)
    {
        var users = DispatchProxy.Create<IUserRepository, RepositoryProxy<AppUser>>();
        var proxy = (RepositoryProxy<AppUser>)(object)users;
        if (exists) proxy.Items.Add(_user);
        if (duplicatePhone) proxy.Items.Add(new AppUser { AppUserId = Guid.NewGuid(), PhoneNumber = "0987654321" });
        proxy.SaveFailure = saveFailure;
        var staff = DispatchProxy.Create<IStaffRepository, RepositoryProxy<Staff>>();
        return new(users, staff, _storage, new UpdateProfileRequestValidator(), NullLogger<ProfileService>.Instance, new Work());
    }
    private sealed class Work : IAuthUnitOfWork
    {
        public Task<T> ExecuteAsync<T>(string key, Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
            => operation(cancellationToken);
    }
    [TestMethod]
    public async Task ExplicitClearFlags_RemoveOptionalFieldsButKeepIdentity()
    {
        _user.PasswordHash = "private-hash"; _user.Status = "active";
        await Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearPhoneNumber = true, ClearAddress = true, ClearDateOfBirth = true });
        Assert.IsNull(_user.PhoneNumber); Assert.IsNull(_user.Address); Assert.IsNull(_user.DateOfBirth);
        Assert.AreEqual("private-hash", _user.PasswordHash); Assert.AreEqual("active", _user.Status);
    }
    [TestMethod]
    public async Task ConflictingClearAndReplacement_IsRejected()
    {
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearPhoneNumber = true, PhoneNumber = "0912345678" }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearAddress = true, Address = "Address" }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearDateOfBirth = true, DateOfBirth = new DateOnly(2000,1,1) }));
        Assert.AreEqual("Old address", _user.Address);
    }
    private static UpdateProfileRequest Photo(byte[]? content = null, string name = "photo.png", long? declared = null) => new()
    { Avatar = new MemoryStream(content ?? Png), AvatarFileName = name, AvatarSizeBytes = declared ?? (content ?? Png).Length, AvatarContentType = "application/octet-stream" };
    [TestMethod]
    [DataRow(false, true)]
    [DataRow(true, true)]
    [DataRow(true, false)]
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
    public async Task InvalidProfile_IsRejectedBeforeUpload()
    {
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { PhoneNumber = "invalid" }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)) }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { FullName = new string('x', 151) }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { Gender = "invalid" }));
        Assert.AreEqual(0, _storage.Uploaded.Count);
    }
    [TestMethod]
    public async Task DuplicatePhone_IsConflictBeforeUpload()
    {
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service(duplicatePhone: true).UpdateProfileAsync(_user.AppUserId, "USER", new() { PhoneNumber = "098 765 4321" }));
        Assert.AreEqual(0, _storage.Uploaded.Count);
        Assert.AreEqual("0912345678", _user.PhoneNumber);
    }
    [TestMethod]
    public async Task EmptyFields_DoNotEraseExistingValues()
    {
        await Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { FullName = " ", PhoneNumber = "", Address = "", Gender = "" });
        Assert.AreEqual("Old", _user.FullName); Assert.AreEqual("Old address", _user.Address);
        Assert.AreEqual("0912345678", _user.PhoneNumber); Assert.AreEqual(new DateOnly(2000,1,1), _user.DateOfBirth);
        await Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { FullName = " New ", Address = " New address " });
        Assert.AreEqual("New", _user.FullName); Assert.AreEqual("New address", _user.Address);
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
        new UpdateProfileRequestValidator().ValidateAndThrow(Photo(declared: 5 * 1024 * 1024));
        Assert.AreEqual("image/jpeg", UpdateProfileRequestValidator.ValidateImage(new byte[] {255,216,255,217}, "PHOTO.JPEG", "image/jpeg"));
    }
    [TestMethod]
    public async Task SuccessfulAvatar_UsesNewPublicIdAndVerifiedMime()
    {
        await Service().UpdateProfileAsync(_user.AppUserId, "USER", Photo());
        Assert.AreEqual(1, _storage.Uploaded.Count); Assert.AreEqual(0, _storage.Deleted.Count);
        Assert.AreEqual("image/png", _storage.Mime);
        Assert.AreEqual("https://example.test/new.png", _user.AvatarUrl);
        StringAssert.StartsWith(_storage.Uploaded[0], $"avatars/user/{_user.AppUserId:N}/");
    }
    [TestMethod]
    public async Task FailedDatabaseSave_CleansNewUpload()
    {
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service(new PersistenceConflictException(new Exception())).UpdateProfileAsync(_user.AppUserId, "USER", Photo()));
        CollectionAssert.AreEqual(_storage.Uploaded, _storage.Deleted);
    }
    [TestMethod]
    public async Task MissingProfile_DoesNotUpload_AndStorageFailureHasSafeMessage()
    {
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service(exists: false).UpdateProfileAsync(_user.AppUserId, "USER", Photo()));
        Assert.AreEqual(0, _storage.Uploaded.Count);
        _storage.Fail = true;
        await Assert.ThrowsExactlyAsync<ProfileStorageUnavailableException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", Photo()));
        Assert.AreEqual("https://example.test/old.png", _user.AvatarUrl);
        CollectionAssert.AreEqual(_storage.Uploaded, _storage.Deleted);
    }
    private sealed class AvatarStore : IAvatarStorage
    {
        public List<string> Uploaded { get; } = [];
        public List<string> Deleted { get; } = [];
        public string? Mime { get; private set; }
        public bool Fail { get; set; }
        public Task<string> UploadAsync(string id, Stream content, string name, string? mime, long size, CancellationToken ct = default)
        { Uploaded.Add(id); Mime = mime; if (Fail) throw new AvatarStorageException(); return Task.FromResult("https://example.test/new.png"); }
        public Task DeleteAsync(string id, CancellationToken ct = default) { Deleted.Add(id); return Task.CompletedTask; }
    }
}

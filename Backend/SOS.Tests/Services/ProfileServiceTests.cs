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
    // Mục đích: kiểm tra UpdateProfile với điều kiện cờ xóa trường bắt buộc.
    [TestMethod]
    [TestCategory("UT047-01")]
    public async Task UT047_01_UpdateProfileAsync_ClearRequiredFields_RejectsRequest()
    {
        // Arrange: cờ xóa trường bắt buộc.
        // Act: cập nhật hồ sơ.
        // Assert: không cho xóa dữ liệu bắt buộc.
        _user.PasswordHash = "private-hash"; _user.Status = "active";
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearPhoneNumber = true }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearAddress = true }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearDateOfBirth = true }));
        Assert.AreEqual("0912345678", _user.PhoneNumber); Assert.AreEqual("Vĩnh Long - Trà Ôn", _user.Address); Assert.IsNotNull(_user.DateOfBirth);
        Assert.AreEqual("private-hash", _user.PasswordHash); Assert.AreEqual("active", _user.Status);
    }
    [TestMethod]
    [TestCategory("UT290-01")]
    public async Task UT290_01_UpdateSupportAvailabilityAsync_ActiveSupporter_PersistsAvailability()
    {
        // Arrange: Chuẩn bị người hỗ trợ đang hoạt động.
        // Act: Gọi UpdateSupportAvailabilityAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh lưu trạng thái sẵn sàng và ghi một lần.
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
    [TestCategory("UT290-02")]
    public async Task UT290_02_UpdateSupportAvailabilityAsync_InactiveSupporter_DeniesEnable()
    {
        // Arrange: Chuẩn bị người hỗ trợ không hoạt động.
        // Act: Gọi UpdateSupportAvailabilityAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối bật và không ghi.
        _user.UserType = "Supporter";
        _user.Status = "active";
        _user.SupporterStatus = "suspended";

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            Service().UpdateSupportAvailabilityAsync(_user.AppUserId, "USER", true));

        Assert.IsFalse(_user.IsAvailableForSupport);
        Assert.AreEqual(0, _lastUserRepository!.Saves);
    }
    [TestMethod]
    [TestCategory("UT290-03")]
    public async Task UT290_03_UpdateSupportAvailabilityAsync_LowCredibility_OnlyAllowsDisable()
    {
        // Arrange: Chuẩn bị người hỗ trợ có điểm dưới ngưỡng.
        // Act: Gọi UpdateSupportAvailabilityAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh khóa bật nhưng vẫn cho phép tắt.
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
    [TestCategory("UT290-04")]
    public async Task UT290_04_UpdateSupportAvailabilityAsync_Disable_ClearsRoutingLocation()
    {
        // Arrange: Chuẩn bị chế độ cứu hộ đang bật và có tọa độ.
        // Act: Gọi UpdateSupportAvailabilityAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh xóa tọa độ và thời điểm khi tắt.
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
    [TestCategory("UT291-01")]
    public async Task UT291_01_UpdateSupportLocationAsync_AvailableSupporter_SavesSample()
    {
        // Arrange: Chuẩn bị người hỗ trợ đang sẵn sàng với mẫu vị trí mới.
        // Act: Gọi UpdateSupportLocationAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh lưu đúng tọa độ và thời điểm.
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
    [TestCategory("UT291-02")]
    public async Task UT291_02_UpdateSupportLocationAsync_FreshSample_EvaluatesArrival()
    {
        // Arrange: Chuẩn bị mẫu vị trí còn mới.
        // Act: Gọi UpdateSupportLocationAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chuyển đúng vị trí sang bộ đánh giá đã đến.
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
    [TestCategory("UT291-03")]
    public async Task UT291_03_UpdateSupportLocationAsync_UnavailableSupporter_RejectsSample()
    {
        // Arrange: Chuẩn bị người hỗ trợ chưa bật sẵn sàng.
        // Act: Gọi UpdateSupportLocationAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không lưu tọa độ mới.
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
    [TestCategory("UT291-04")]
    public async Task UT291_04_UpdateSupportLocationAsync_StaleSample_RejectsBeforeSave()
    {
        // Arrange: Chuẩn bị mẫu vị trí đã quá hạn.
        // Act: Gọi UpdateSupportLocationAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối và không ghi dữ liệu.
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateSupportLocationAsync(_user.AppUserId, "USER",
                new UpdateSupportLocationRequest(10.776, 106.7, DateTimeOffset.UtcNow.AddMinutes(-11))));

        Assert.AreEqual(0, _lastUserRepository!.Saves);
    }
    [TestMethod]
    [TestCategory("UT291-05")]
    public async Task UT291_05_UpdateSupportLocationAsync_OutOfOrderSample_PreservesNewest()
    {
        // Arrange: Chuẩn bị mẫu gửi đến cũ hơn mẫu đã lưu.
        // Act: Gọi UpdateSupportLocationAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh giữ tọa độ mới nhất.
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
    // Mục đích: kiểm tra UpdateProfile với điều kiện cùng yêu cầu vừa xóa vừa thay trường.
    [TestMethod]
    [TestCategory("UT047-02")]
    public async Task UT047_02_UpdateProfileAsync_ClearAndReplaceConflict_RejectsRequest()
    {
        // Arrange: cùng yêu cầu vừa xóa vừa thay trường.
        // Act: cập nhật hồ sơ.
        // Assert: báo xung đột đầu vào.
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearPhoneNumber = true, PhoneNumber = "0912345678" }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearAddress = true, Address = "Address" }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { ClearDateOfBirth = true, DateOfBirth = new DateOnly(2000,1,1) }));
        Assert.AreEqual("Vĩnh Long - Trà Ôn", _user.Address);
    }
    private static UpdateProfileRequest Photo(byte[]? content = null, string name = "photo.png", long? declared = null) => new()
    { Avatar = new MemoryStream(content ?? Png), AvatarFileName = name, AvatarSizeBytes = declared ?? (content ?? Png).Length, AvatarContentType = "application/octet-stream" };
    [TestMethod]
    [DataRow("phone", DisplayName = "UT047_13_UpdateProfileAsync_MissingRequiredField_SkipsAvatarUpload")]
    [DataRow("address", DisplayName = "UT047_14_UpdateProfileAsync_MissingRequiredField_SkipsAvatarUpload")]
    [DataRow("gender", DisplayName = "UT047_15_UpdateProfileAsync_MissingRequiredField_SkipsAvatarUpload")]
    [DataRow("dob", DisplayName = "UT047_16_UpdateProfileAsync_MissingRequiredField_SkipsAvatarUpload")]
    public async Task UpdateRequiresCompleteProfileBeforeUploadingAvatar(string missing)
    {
        // Arrange: Chuẩn bị hồ sơ thiếu trường bắt buộc.
        // Act: Gọi UpdateProfileAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không tải ảnh và giữ ảnh cũ.
        if (missing == "phone") _user.PhoneNumber = null;
        if (missing == "address") _user.Address = "Legacy address";
        if (missing == "gender") _user.Gender = null;
        if (missing == "dob") _user.DateOfBirth = null;
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateProfileAsync(_user.AppUserId, "USER", Photo()));
        Assert.HasCount(0, _storage.Uploaded);
        Assert.AreEqual("https://example.test/old.png", _user.AvatarUrl);
    }
    /// <summary>
    /// UT046-01 - Xem hồ sơ: tài khoản có mật khẩu và liên kết Google.
    /// Kỳ vọng: hai cờ đúng và JSON không lộ hash/GoogleSub; loại Normal;
    /// BR: chưa đối chiếu.
    /// </summary>
    [TestMethod]
    [TestCategory("UT046-01")]
    public async Task UT046_01_GetProfileAsync_PasswordAndGoogleLinked_ExposesFlagsWithoutCredentials()
        => await AssertOwnProfileCredentialFlagsAsync(true, true);

    /// <summary>
    /// UT046-06 - Xem hồ sơ: chỉ liên kết Google, không có mật khẩu.
    /// Kỳ vọng: cờ đúng và JSON không lộ thông tin xác thực; loại Normal;
    /// BR: chưa đối chiếu.
    /// </summary>
    [TestMethod]
    [TestCategory("UT046-06")]
    public async Task UT046_06_GetProfileAsync_GoogleLinkedOnly_ExposesFlagsWithoutCredentials()
        => await AssertOwnProfileCredentialFlagsAsync(false, true);

    /// <summary>
    /// UT046-07 - Xem hồ sơ: chỉ có mật khẩu, không liên kết Google.
    /// Kỳ vọng: cờ đúng và JSON không lộ thông tin xác thực; loại Normal;
    /// BR: chưa đối chiếu.
    /// </summary>
    [TestMethod]
    [TestCategory("UT046-07")]
    public async Task UT046_07_GetProfileAsync_PasswordOnly_ExposesFlagsWithoutCredentials()
        => await AssertOwnProfileCredentialFlagsAsync(true, false);

    private async Task AssertOwnProfileCredentialFlagsAsync(bool hasPassword, bool googleLinked)
    {
        // Arrange: Chỉ đặt dữ liệu xác thực tương ứng với tổ hợp đang kiểm thử.
        _user.PasswordHash = hasPassword ? "private-password-hash" : null;
        _user.GoogleSub = googleLinked ? "private-google-subject" : null;
        // Act: Đọc hồ sơ của chính người dùng.
        var response = await Service().GetProfileAsync(_user.AppUserId, "USER");
        // Assert: Cờ kết nối đúng nhưng giá trị bí mật không có trong JSON trả về.
        Assert.AreEqual(hasPassword, response.HasPassword);
        Assert.AreEqual(googleLinked, response.IsGoogleLinked);
        var json = System.Text.Json.JsonSerializer.Serialize(response);
        Assert.IsFalse(json.Contains("private-password-hash"));
        Assert.IsFalse(json.Contains("private-google-subject"));
    }
    // Mục đích: kiểm tra ViewProfile với điều kiện staff Dispatcher đã tồn tại.
    [TestMethod]
    [TestCategory("UT046-02")]
    public async Task UT046_02_GetProfileAsync_StaffAccount_ReturnsStaffFields()
    {
        // Arrange: staff Dispatcher đã tồn tại.
        // Act: đọc hồ sơ Staff.
        // Assert: ID và tên trả về đúng.
        var employee = new Staff
        {
            StaffId = Guid.NewGuid(), FullName = "Dispatcher", Email = "staff@example.test",
            Position = "Dispatcher", Status = "active"
        };

        var result = await Service(staffProfile: employee).GetProfileAsync(employee.StaffId, "STAFF");

        Assert.AreEqual(employee.StaffId, result.Id);
        Assert.AreEqual("Dispatcher", result.FullName);
    }
    // Mục đích: kiểm tra ViewProfile với điều kiện login type UNKNOWN.
    [TestMethod]
    [TestCategory("UT046-03")]
    public async Task UT046_03_GetProfileAsync_UnsupportedLoginType_RejectsRequest()
    {
        // Arrange: login type UNKNOWN.
        // Act: đọc hồ sơ.
        // Assert: báo kiểu đăng nhập không hỗ trợ.
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().GetProfileAsync(_user.AppUserId, "UNKNOWN"));

        Assert.AreEqual("Unsupported login type.", exception.Message);
    }
    // Mục đích: kiểm tra ViewProfile với điều kiện ID tài khoản không tồn tại.
    [TestMethod]
    [TestCategory("UT046-04")]
    public async Task UT046_04_GetProfileAsync_MissingAccount_RejectsLookup()
    {
        // Arrange: ID tài khoản không tồn tại.
        // Act: đọc hồ sơ.
        // Assert: báo không tìm thấy hồ sơ.
        var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            Service(exists: false).GetProfileAsync(_user.AppUserId, "USER"));

        Assert.AreEqual("Profile not found.", exception.Message);
    }
    // Mục đích: kiểm tra ViewProfile với điều kiện truy vấn trang rỗng nhưng tài khoản vẫn tồn tại.
    [TestMethod]
    [TestCategory("UT046-05")]
    public async Task UT046_05_GetProfileAsync_EmptyPage_UsesFallbackLookup()
    {
        // Arrange: truy vấn trang rỗng nhưng tài khoản vẫn tồn tại.
        // Act: đọc hồ sơ.
        // Assert: fallback trả đúng ID và cờ xác thực.
        _user.PasswordHash = "password-hash";
        _user.GoogleSub = "google-subject";

        var result = await Service(userPageReturnsEmpty: true)
            .GetProfileAsync(_user.AppUserId, "USER");

        Assert.AreEqual(_user.AppUserId, result.Id);
        Assert.IsTrue(result.HasPassword);
        Assert.IsTrue(result.IsGoogleLinked);
    }
    // Mục đích: kiểm tra UpdateProfile với điều kiện số điện thoại, ngày sinh, tên hoặc giới tính sai.
    [TestMethod]
    [TestCategory("UT047-03")]
    public async Task UT047_03_UpdateProfileAsync_InvalidFields_RejectsBeforeUpload()
    {
        // Arrange: số điện thoại, ngày sinh, tên hoặc giới tính sai.
        // Act: cập nhật hồ sơ.
        // Assert: từ chối trước khi upload ảnh.
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { PhoneNumber = "invalid" }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)) }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { FullName = new string('x', 151) }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { Gender = "invalid" }));
        Assert.AreEqual(0, _storage.Uploaded.Count);
    }
    // Mục đích: kiểm tra UpdateProfile với điều kiện số điện thoại đã có người dùng khác.
    [TestMethod]
    [TestCategory("UT047-04")]
    public async Task UT047_04_UpdateProfileAsync_DuplicatePhone_RejectsBeforeUpload()
    {
        // Arrange: số điện thoại đã có người dùng khác.
        // Act: cập nhật hồ sơ.
        // Assert: báo xung đột và giữ dữ liệu cũ.
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service(duplicatePhone: true).UpdateProfileAsync(_user.AppUserId, "USER", new() { PhoneNumber = "098 765 4321" }));
        Assert.AreEqual(0, _storage.Uploaded.Count);
        Assert.AreEqual("0912345678", _user.PhoneNumber);
    }
    // Mục đích: kiểm tra UpdateProfile với điều kiện các trường văn bản rỗng.
    [TestMethod]
    [TestCategory("UT047-05")]
    public async Task UT047_05_UpdateProfileAsync_BlankFields_PreservesExistingValues()
    {
        // Arrange: các trường văn bản rỗng.
        // Act: cập nhật hồ sơ.
        // Assert: giữ giá trị cũ và chuẩn hóa cập nhật hợp lệ.
        await Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { FullName = " ", PhoneNumber = "", Address = "", Gender = "" });
        Assert.AreEqual("Old", _user.FullName); Assert.AreEqual("Vĩnh Long - Trà Ôn", _user.Address);
        Assert.AreEqual("0912345678", _user.PhoneNumber); Assert.AreEqual(new DateOnly(2000,1,1), _user.DateOfBirth);
        await Service().UpdateProfileAsync(_user.AppUserId, "USER", new() { FullName = " New ", Address = " vĩnh long - trà ôn " });
        Assert.AreEqual("New", _user.FullName); Assert.AreEqual("Vĩnh Long - Trà Ôn", _user.Address);
    }
    // Mục đích: kiểm tra UpdateProfile với điều kiện ảnh sai đuôi, chữ ký hoặc vượt dung lượng.
    [TestMethod]
    [TestCategory("UT047-12")]
    public async Task UT047_12_UpdateProfileAsync_InvalidAvatarFormatOrSize_RejectsUpload()
    {
        // Arrange: ảnh sai đuôi, chữ ký hoặc vượt dung lượng.
        // Act: cập nhật avatar.
        // Assert: từ chối trước upload; ảnh hợp lệ ở giới hạn được chấp nhận.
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
    // Mục đích: kiểm tra UpdateProfile với điều kiện ảnh hợp lệ và kho lưu trữ giả lập.
    [TestMethod]
    [TestCategory("UT047-07")]
    public async Task UT047_07_UpdateProfileAsync_ValidAvatar_UsesOwnedPublicIdAndMime()
    {
        // Arrange: ảnh hợp lệ và kho lưu trữ giả lập.
        // Act: cập nhật avatar.
        // Assert: public ID thuộc người dùng và MIME đã xác minh.
        await Service().UpdateProfileAsync(_user.AppUserId, "USER", Photo());
        Assert.AreEqual(1, _storage.Uploaded.Count); Assert.AreEqual(0, _storage.Deleted.Count);
        Assert.AreEqual("image/png", _storage.Mime);
        Assert.AreEqual("https://example.test/new.png", _user.AvatarUrl);
        StringAssert.StartsWith(_storage.Uploaded[0], $"avatars/user/{_user.AppUserId:N}/");
    }

    // UT047-06: the exact avatar size limit is accepted by the service upload path.
    // Mục đích: kiểm tra UpdateProfile với điều kiện ảnh PNG đúng giới hạn 5 MB.
    [TestMethod]
    [TestCategory("UT047-06")]
    public async Task UT047_06_UpdateProfileAsync_AvatarAtFiveMegabytes_AcceptsUpload()
    {
        // Arrange: ảnh PNG đúng giới hạn 5 MB.
        // Act: cập nhật avatar.
        // Assert: upload và lưu URL mới thành công.
        var content = new byte[UpdateProfileRequestValidator.MaxAvatarBytes];
        Png.CopyTo(content, 0);

        await Service().UpdateProfileAsync(_user.AppUserId, "USER", Photo(content));

        Assert.HasCount(1, _storage.Uploaded);
        Assert.AreEqual("image/png", _storage.Mime);
        Assert.AreEqual("https://example.test/new.png", _user.AvatarUrl);
        Assert.AreEqual(1, _lastUserRepository!.Saves);
    }
    // Mục đích: kiểm tra UpdateProfile với điều kiện lưu database thất bại sau upload.
    [TestMethod]
    [TestCategory("UT047-08")]
    public async Task UT047_08_UpdateProfileAsync_SaveFailure_CleansNewUpload()
    {
        // Arrange: lưu database thất bại sau upload.
        // Act: cập nhật avatar.
        // Assert: ảnh vừa upload được dọn dẹp.
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service(new PersistenceConflictException(new Exception())).UpdateProfileAsync(_user.AppUserId, "USER", Photo()));
        CollectionAssert.AreEqual(_storage.Uploaded, _storage.Deleted);
    }
    // Mục đích: kiểm tra UpdateProfile với điều kiện hồ sơ thiếu hoặc storage thất bại.
    [TestMethod]
    [TestCategory("UT047-09")]
    public async Task UT047_09_UpdateProfileAsync_MissingAccountOrStorageFailure_PreservesAvatar()
    {
        // Arrange: hồ sơ thiếu hoặc storage thất bại.
        // Act: cập nhật avatar.
        // Assert: không thay avatar cũ và báo lỗi an toàn.
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service(exists: false).UpdateProfileAsync(_user.AppUserId, "USER", Photo()));
        Assert.AreEqual(0, _storage.Uploaded.Count);
        _storage.Fail = true;
        await Assert.ThrowsExactlyAsync<ProfileStorageUnavailableException>(() => Service().UpdateProfileAsync(_user.AppUserId, "USER", Photo()));
        Assert.AreEqual("https://example.test/old.png", _user.AvatarUrl);
        CollectionAssert.AreEqual(_storage.Uploaded, _storage.Deleted);
    }
    // Mục đích: kiểm tra UpdateProfile với điều kiện hồ sơ Staff và tên/số điện thoại có khoảng trắng.
    [TestMethod]
    [TestCategory("UT047-10")]
    public async Task UT047_10_UpdateProfileAsync_StaffFields_NormalizesAndSaves()
    {
        // Arrange: hồ sơ Staff và tên/số điện thoại có khoảng trắng.
        // Act: cập nhật hồ sơ.
        // Assert: trường được chuẩn hóa và lưu vào Staff repository.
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

    // Mục đích: kiểm tra UpdateProfile với điều kiện lưu và dọn ảnh đều thất bại.
    [TestMethod]
    [TestCategory("UT047-11")]
    public async Task UT047_11_UpdateProfileAsync_SaveAndCleanupFail_PropagatesOriginalError()
    {
        // Arrange: lưu và dọn ảnh đều thất bại.
        // Act: cập nhật avatar.
        // Assert: giữ lỗi lưu gốc và ghi cảnh báo dọn dẹp.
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
    [DataRow("approved", true, DisplayName = "UT046_08_GetProfileAsync_IdentityRecord_ReturnsExpectedVerificationFlag")]
    [DataRow("pending", false, DisplayName = "UT046_09_GetProfileAsync_IdentityRecord_ReturnsExpectedVerificationFlag")]
    [DataRow("rejected", false, DisplayName = "UT046_10_GetProfileAsync_IdentityRecord_ReturnsExpectedVerificationFlag")]
    public async Task ProfileEkycFlagUsesApprovedIdentityRecord(string status, bool expected)
    {
        // Arrange: Chuẩn bị hồ sơ có trạng thái eKYC theo từng bộ dữ liệu.
        // Act: Gọi GetProfileAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả cờ xác minh chính xác.
        _user.EmailVerifiedAt = DateTime.UtcNow;
        _user.EkycVerifications.Add(new EkycVerification { AppUserId = _user.AppUserId, Status = status });
        var result = await Service().GetProfileAsync(_user.AppUserId, "USER");
        Assert.AreEqual(expected, result.IsEkycVerified);
    }
    [TestMethod]
    [DataRow(true, "approved", true, DisplayName = "UT290_05_UpdateSupportAvailabilityAsync_UpdateAvailability_PreservesIdentityStatus")]
    [DataRow(false, "approved", true, DisplayName = "UT290_06_UpdateSupportAvailabilityAsync_UpdateAvailability_PreservesIdentityStatus")]
    [DataRow(true, "pending", false, DisplayName = "UT290_07_UpdateSupportAvailabilityAsync_UpdateAvailability_PreservesIdentityStatus")]
    [DataRow(false, "rejected", false, DisplayName = "UT290_08_UpdateSupportAvailabilityAsync_UpdateAvailability_PreservesIdentityStatus")]
    public async Task AvailabilityResponseKeepsPersistedEkycStatus(bool available, string status, bool expected)
    {
        // Arrange: Chuẩn bị cập nhật sẵn sàng khi đã có bản ghi eKYC.
        // Act: Gọi UpdateSupportAvailabilityAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả trạng thái mới nhưng giữ kết quả eKYC.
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
    [TestCategory("UT047-17")]
    public async Task UT047_17_UpdateProfileAsync_ReplacedAvatar_DeletesOldAfterCommit()
    {
        // Arrange: Chuẩn bị thay ảnh đại diện cũ bằng ảnh mới.
        // Act: Gọi UpdateProfileAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ xóa ảnh cũ sau khi giao dịch xác nhận.
        _user.AvatarUrl = "https://example.test/owned.png";
        var work = new CommitWork(() => Assert.HasCount(0, _storage.Deleted));
        await Service(work: work).UpdateProfileAsync(_user.AppUserId, "USER", Photo());
        Assert.IsTrue(work.Committed);
        CollectionAssert.AreEqual(new[] { $"avatars/user/{_user.AppUserId:N}/old" }, _storage.Deleted);
    }

    [TestMethod]
    [TestCategory("UT047-18")]
    public async Task UT047_18_UpdateProfileAsync_CommitFailure_PreservesOldAvatar()
    {
        // Arrange: Chuẩn bị giao dịch cập nhật ảnh thất bại.
        // Act: Gọi UpdateProfileAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không xóa ảnh đại diện trước đó.
        _user.AvatarUrl = "https://example.test/owned.png";
        var work = new CommitWork(() => throw new InvalidOperationException("Commit failed."));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            Service(work: work).UpdateProfileAsync(_user.AppUserId, "USER", Photo()));
        Assert.HasCount(0, _storage.Deleted);
    }

    [TestMethod]
    [TestCategory("UT047-19")]
    public async Task UT047_19_UpdateProfileAsync_CleanupFailure_ReturnsCommittedAvatar()
    {
        // Arrange: Chuẩn bị giao dịch thành công nhưng xóa ảnh cũ lỗi.
        // Act: Gọi UpdateProfileAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả ảnh mới và ghi cảnh báo.
        _user.AvatarUrl = "https://example.test/owned.png";
        _storage.DeleteFail = true;
        var logger = new LoggerStub<ProfileService>();
        var result = await Service(logger: logger).UpdateProfileAsync(_user.AppUserId, "USER", Photo());
        Assert.AreEqual("https://example.test/new.png", result.AvatarUrl);
        Assert.IsTrue(logger.Messages.Any(m => m.Contains("replaced profile avatar")));
    }

    [TestMethod]
    [TestCategory("UT047-20")]
    public async Task UT047_20_UpdateProfileAsync_WithoutImage_PreservesOldAvatar()
    {
        // Arrange: Chuẩn bị cập nhật tên và không gửi ảnh mới.
        // Act: Gọi UpdateProfileAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh giữ ảnh đại diện hiện tại.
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

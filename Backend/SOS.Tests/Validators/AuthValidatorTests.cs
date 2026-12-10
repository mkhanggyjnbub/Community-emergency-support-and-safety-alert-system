using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.Auth;
using SOS.BLL.Exceptions;
using SOS.BLL.Validators;

namespace SOS.Tests.Validators;

[TestClass]
public sealed class AuthValidatorTests
{
    private static RegisterRequest Register(
        string fullName = "Nguyen Van An",
        string phone = "091 876 5432",
        string email = "an@example.com",
        string password = "Str0ng!Pass") =>
        new() { FullName = fullName, Phone = phone, Email = email, Password = password };

    [TestMethod]
    [TestCategory("UT351-01")]
    public void UT351_01_ValidateAndThrow_ValidRequiredFields_PassesValidation()
    {
        // Arrange: Dùng họ tên, số điện thoại, email và mật khẩu hợp lệ.
        // Act: Kiểm tra dữ liệu đăng ký.
        // Assert: Không phát sinh lỗi xác thực đầu vào.
        new RegisterRequestValidator().ValidateAndThrow(Register());
    }

    [TestMethod]
    [DataRow("", "091 876 5432", "an@example.com", "Str0ng!Pass", "Full name is required.", DisplayName = "UT351_02_ValidateAndThrow_EmptyFullName_ReportsRequiredName")]
    [DataRow("An", "abc", "an@example.com", "Str0ng!Pass", "Phone number is not valid.", DisplayName = "UT351_03_ValidateAndThrow_NonNumericPhone_ReportsInvalidPhone")]
    [DataRow("An", "091 876 5432", "not-an-email", "Str0ng!Pass", "Email is not valid.", DisplayName = "UT351_04_ValidateAndThrow_MalformedEmail_ReportsInvalidEmail")]
    [DataRow("An", "091 876 5432", "an@example.com", "weakpass", "Password must be at least 8 characters long and contain at least one uppercase letter, one lowercase letter, one number and one special character.", DisplayName = "UT351_05_ValidateAndThrow_WeakPassword_ReportsPasswordRules")]
    public void RegisterValidator_WithInvalidField_ReportsError(
        string fullName, string phone, string email, string password, string expected)
    {
        // Arrange: Mỗi bộ dữ liệu có một trường đăng ký không hợp lệ và thông báo tương ứng.
        // Act: Gửi dữ liệu qua bộ kiểm tra đăng ký.
        // Assert: Danh sách lỗi chứa thông báo chính xác của trường đó.
        var exception = Assert.ThrowsExactly<RequestValidationException>(() =>
            new RegisterRequestValidator().ValidateAndThrow(Register(fullName, phone, email, password)));

        CollectionAssert.Contains(exception.Errors.ToArray(), expected);
    }

    [TestMethod]
    [TestCategory("UT351-06")]
    public void UT351_06_ValidateAndThrow_AllFieldsEmpty_ReportsFourErrors()
    {
        // Arrange: Bỏ trống cả bốn trường đăng ký.
        // Act: Kiểm tra yêu cầu đăng ký thiếu dữ liệu.
        // Assert: Bộ kiểm tra trả đủ bốn lỗi trong cùng một lần.
        var exception = Assert.ThrowsExactly<RequestValidationException>(() =>
            new RegisterRequestValidator().ValidateAndThrow(Register("", "", "", "")));

        Assert.HasCount(4, exception.Errors);
    }

    [TestMethod]
    [DataRow("user", DisplayName = "UT348_01_ValidateAndThrow_LowercaseUserType_PassesValidation")]
    [DataRow("STAFF", DisplayName = "UT348_02_ValidateAndThrow_StaffType_PassesValidation")]
    public void LoginValidator_WithSupportedLoginType_Passes(string loginType)
    {
        // Arrange: Chuẩn bị tên đăng nhập, mật khẩu và loại tài khoản được hỗ trợ.
        // Act: Kiểm tra yêu cầu đăng nhập với loại tài khoản của từng bộ dữ liệu.
        // Assert: Yêu cầu hợp lệ không phát sinh lỗi kiểm tra đầu vào.
        new LoginRequestValidator().ValidateAndThrow(new LoginRequest
        {
            Username = "a@example.com",
            Password = "secret",
            LoginType = loginType
        });
    }

    [TestMethod]
    [TestCategory("UT348-03")]
    public void UT348_03_ValidateAndThrow_AdminType_ReportsUnsupportedLoginType()
    {
        // Arrange: Dùng ADMIN làm loại đăng nhập.
        // Act: Kiểm tra yêu cầu đăng nhập có loại không được hỗ trợ.
        // Assert: Trả lỗi nêu rõ hai loại đăng nhập USER và STAFF.
        var exception = Assert.ThrowsExactly<RequestValidationException>(() =>
            new LoginRequestValidator().ValidateAndThrow(new LoginRequest
            {
                Username = "a@example.com",
                Password = "secret",
                LoginType = "ADMIN"
            }));

        CollectionAssert.Contains(exception.Errors.ToArray(), "LoginType must be USER or STAFF.");
    }

    [TestMethod]
    [DataRow("12345", DisplayName = "UT352_01_ValidateAndThrow_FiveDigits_RejectsOtp")]
    [DataRow("1234567", DisplayName = "UT352_02_ValidateAndThrow_SevenDigits_RejectsOtp")]
    [DataRow("12a456", DisplayName = "UT352_03_ValidateAndThrow_ContainsLetter_RejectsOtp")]
    public void VerifyOtpValidator_WithMalformedOtp_Fails(string otp)
    {
        // Arrange: Dùng mã OTP thiếu chữ số, thừa chữ số hoặc chứa chữ cái.
        // Act: Kiểm tra định dạng OTP với email hợp lệ.
        // Assert: Ném RequestValidationException.
        Assert.ThrowsExactly<RequestValidationException>(() =>
            new VerifyOtpRequestValidator().ValidateAndThrow(
                new VerifyOtpRequest { Email = "an@example.com", Otp = otp }));
    }

    [TestMethod]
    [TestCategory("UT352-04")]
    public void UT352_04_ValidateAndThrow_SixDigits_PassesValidation()
    {
        // Arrange: Dùng email hợp lệ và OTP gồm đúng sáu chữ số.
        // Act: Kiểm tra định dạng yêu cầu xác minh OTP.
        // Assert: Không phát sinh lỗi kiểm tra đầu vào.
        new VerifyOtpRequestValidator().ValidateAndThrow(
            new VerifyOtpRequest { Email = "an@example.com", Otp = "123456" });
    }
}

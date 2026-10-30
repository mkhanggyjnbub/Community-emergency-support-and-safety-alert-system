using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.Auth;
using SOS.BLL.Exceptions;
using SOS.BLL.Validators;

namespace SOS.Tests.Validators;

[TestClass]
public sealed class AuthValidatorTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void GoogleLogin_SeparateRequestsValidateTokenAndDeviceFields(bool staffLogin)
    {
        void Validate(string token, string platform = "android", string? password = null)
        {
            if (staffLogin)
                new GoogleStaffLoginRequestValidator().ValidateAndThrow(new() { IdToken = token, Platform = platform, ExistingPassword = password });
            else
                new GoogleUserLoginRequestValidator().ValidateAndThrow(new() { IdToken = token, Platform = platform, ExistingPassword = password });
        }
        Validate("token");
        Assert.ThrowsExactly<RequestValidationException>(() => Validate(""));
        Assert.ThrowsExactly<RequestValidationException>(() => Validate(new string('x', 16385)));
        Assert.ThrowsExactly<RequestValidationException>(() => Validate("token", "invalid"));
        Assert.ThrowsExactly<RequestValidationException>(() => Validate("token", password: new string('x', 257)));
    }

    private static RegisterRequest Register(
        string fullName = "Nguyen Van An",
        string phone = "091 876 5432",
        string email = "an@example.com",
        string password = "Str0ng!Pass") =>
        new() { FullName = fullName, Phone = phone, Email = email, Password = password };

    [TestMethod]
    public void RegisterValidator_WithValidRequest_Passes() =>
        new RegisterRequestValidator().ValidateAndThrow(Register());

    [TestMethod]
    [DataRow("", "091 876 5432", "an@example.com", "Str0ng!Pass", "Full name is required.")]
    [DataRow("An", "abc", "an@example.com", "Str0ng!Pass", "Phone number is not valid.")]
    [DataRow("An", "091 876 5432", "not-an-email", "Str0ng!Pass", "Email is not valid.")]
    [DataRow("An", "091 876 5432", "an@example.com", "weakpass", "Password must be at least 8 characters long and contain at least one uppercase letter, one lowercase letter, one number and one special character.")]
    public void RegisterValidator_WithInvalidField_ReportsError(
        string fullName, string phone, string email, string password, string expected)
    {
        var exception = Assert.ThrowsExactly<RequestValidationException>(() =>
            new RegisterRequestValidator().ValidateAndThrow(Register(fullName, phone, email, password)));

        CollectionAssert.Contains(exception.Errors.ToArray(), expected);
    }

    [TestMethod]
    public void RegisterValidator_CollectsEveryError()
    {
        var exception = Assert.ThrowsExactly<RequestValidationException>(() =>
            new RegisterRequestValidator().ValidateAndThrow(Register("", "", "", "")));

        Assert.HasCount(4, exception.Errors);
    }

    [TestMethod]
    public void PasswordLoginValidators_AcceptCredentialsWithoutLoginType()
    {
        new UserLoginRequestValidator().ValidateAndThrow(new UserLoginRequest
        { Username = "a@example.com", Password = "secret" });
        new StaffLoginRequestValidator().ValidateAndThrow(new StaffLoginRequest
        { Username = "a@example.com", Password = "secret" });
        Assert.IsNull(typeof(UserLoginRequest).GetProperty("LoginType"));
        Assert.IsNull(typeof(StaffLoginRequest).GetProperty("LoginType"));
    }

    [TestMethod]
    public void PasswordLoginValidators_RejectMissingCredentialsAndInvalidDeviceData()
    {
        var userError = Assert.ThrowsExactly<RequestValidationException>(() =>
            new UserLoginRequestValidator().ValidateAndThrow(new UserLoginRequest
            { Username = "", Password = "", Platform = "unsupported", DeviceIdentifier = new string('x', 201) }));
        var staffError = Assert.ThrowsExactly<RequestValidationException>(() =>
            new StaffLoginRequestValidator().ValidateAndThrow(new StaffLoginRequest
            { Username = "", Password = "", Platform = "unsupported", DeviceIdentifier = new string('x', 201) }));
        CollectionAssert.AreEquivalent(userError.Errors.ToArray(), staffError.Errors.ToArray());
        Assert.HasCount(4, userError.Errors);
    }

    [TestMethod]
    [DataRow("12345")]
    [DataRow("1234567")]
    [DataRow("12a456")]
    public void VerifyOtpValidator_WithMalformedOtp_Fails(string otp) =>
        Assert.ThrowsExactly<RequestValidationException>(() =>
            new VerifyOtpRequestValidator().ValidateAndThrow(
                new VerifyOtpRequest { Email = "an@example.com", Otp = otp }));

    [TestMethod]
    public void VerifyOtpValidator_WithSixDigits_Passes() =>
        new VerifyOtpRequestValidator().ValidateAndThrow(
            new VerifyOtpRequest { Email = "an@example.com", Otp = "123456" });
}

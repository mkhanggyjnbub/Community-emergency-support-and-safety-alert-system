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
    [DataRow("user")]
    [DataRow("STAFF")]
    public void LoginValidator_WithSupportedLoginType_Passes(string loginType) =>
        new LoginRequestValidator().ValidateAndThrow(new LoginRequest
        {
            Username = "a@example.com",
            Password = "secret",
            LoginType = loginType
        });

    [TestMethod]
    public void LoginValidator_WithUnsupportedLoginType_Fails()
    {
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

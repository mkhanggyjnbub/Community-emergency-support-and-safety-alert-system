using SOS.BLL.DTOs.Auth;
using SOS.DAL.Entities;
using SOS.Shared.Constants;

namespace SOS.BLL.Mappings;

public static class AuthMappings
{
    public static LoginResponse ToLoginResponse(
        Guid subjectId,
        string role,
        string loginType,
        string email,
        string fullName,
        string token,
        DateTime expiresAt,
        string refreshToken,
        AppUser? appUser) =>
        new()
        {
            Token = token,
            UserId = subjectId,
            FullName = fullName,
            Email = email,
            Role = role,
            LoginType = loginType,
            ExpiresAt = expiresAt,
            RefreshToken = refreshToken,
            PhoneNumber = appUser?.PhoneNumber,
            AvatarUrl = appUser?.AvatarUrl,
            CredibilityScore = appUser?.CredibilityScore ?? 0,
            SupporterStatus = appUser?.SupporterStatus,
            IsAvailableForSupport = appUser?.IsAvailableForSupport ?? false,
            ContentTemplate = appUser?.ContentTemplate ?? string.Empty,
            CountdownSeconds = appUser?.CountdownSeconds ?? 5,
            AutoRecordEvidence = appUser?.AutoRecordEvidence ?? false,
            NotifyContacts = appUser?.NotifyContacts ?? true,
            NotifySafetyCircle = appUser?.NotifySafetyCircle ?? false,
            UseContactSettings = appUser?.UseContactSettings ?? true,
            SosSettingsUpdatedAt = appUser?.SosSettingsUpdatedAt,
            UpdatedAt = appUser?.UpdatedAt
        };

    public static AppUser ToNewCustomer(
        string fullName,
        string email,
        string? phone,
        string? passwordHash,
        DateTime now) =>
        new()
        {
            AppUserId = Guid.NewGuid(),
            Email = email,
            PhoneNumber = phone,
            FullName = fullName,
            PasswordHash = passwordHash,
            UserType = AuthConstants.CustomerUserType,
            CredibilityScore = 100,
            Status = AuthConstants.ActiveStatus,
            ConnectionCode = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            CreatedAt = now,
            UpdatedAt = now,
            ContentTemplate = "I am in danger. Please help me!",
            CountdownSeconds = 5,
            AutoRecordEvidence = false,
            NotifyContacts = true,
            NotifySafetyCircle = false,
            UseContactSettings = true,
            SosSettingsUpdatedAt = now,
            EmailVerifiedAt = now
        };
}

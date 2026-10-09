using SOS.BLL.DTOs.Auth;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.BLL.Mappings;

internal static class AuthMappings
{
    public static LoginResponse ToLoginResponse(
        this IssuedAccessToken token,
        Guid subjectId,
        string fullName,
        string email,
        string role,
        string loginType,
        string refreshToken,
        AppUser? appUser) => new()
    {
        Token = token.Value,
        UserId = subjectId,
        FullName = fullName,
        Email = email,
        Role = role,
        LoginType = loginType,
        ExpiresAt = token.ExpiresAt,
        RefreshToken = refreshToken,
        PhoneNumber = appUser?.PhoneNumber,
        AvatarUrl = appUser?.AvatarUrl,
        CredibilityScore = appUser?.CredibilityScore ?? 0,
        SupporterStatus = appUser?.SupporterStatus,
        ContentTemplate = appUser?.ContentTemplate ?? string.Empty,
        CountdownSeconds = appUser?.CountdownSeconds ?? 5,
        AutoRecordEvidence = appUser?.AutoRecordEvidence ?? false,
        NotifyContacts = appUser?.NotifyContacts ?? false,
        NotifySafetyCircle = appUser?.NotifySafetyCircle ?? false,
        UseContactSettings = appUser?.UseContactSettings ?? true,
        SosSettingsUpdatedAt = appUser?.SosSettingsUpdatedAt,
        UpdatedAt = appUser?.UpdatedAt
    };
}

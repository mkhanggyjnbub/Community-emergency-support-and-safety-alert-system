namespace SOS.BLL.DTOs.Profile;

public sealed record SosUserProfileResponse(Guid UserId, string FullName, string? AvatarUrl,
    string Role, string? Address, bool? IsVerified, string Status);

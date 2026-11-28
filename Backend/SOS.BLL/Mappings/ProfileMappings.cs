using SOS.BLL.DTOs.Profile;
using SOS.DAL.Entities;

namespace SOS.BLL.Mappings;

internal static class ProfileMappings
{
    public static ProfileResponse ToProfileResponse(this AppUser user) => new UserProfileResponse
    {
        Id = user.AppUserId,
        HasPassword = !string.IsNullOrEmpty(user.PasswordHash),
        IsGoogleLinked = !string.IsNullOrEmpty(user.GoogleSub),
        FullName = user.FullName,
        Email = user.Email,
        PhoneNumber = user.PhoneNumber,
        AvatarUrl = user.AvatarUrl,
        CreatedAt = user.CreatedAt,
        Status = user.Status,
        EmailVerifiedAt = user.EmailVerifiedAt,
        ConnectionCode = user.ConnectionCode,
        CredibilityScore = user.CredibilityScore,
        SupportPoints = user.SupporterPerformance?.CurrentSupportPoints,
        Role = user.UserType,
        DateOfBirth = user.DateOfBirth,
        Gender = user.Gender,
        Address = user.Address,
        ProvinceCode = user.ProvinceCode,
        CommuneCode = user.CommuneCode,
        SupporterStatus = user.SupporterStatus,
        IsAvailableForSupport = user.IsAvailableForSupport
    };

    public static ProfileResponse ToProfileResponse(this Staff staff) => new StaffProfileResponse
    {
        Id = staff.StaffId,
        HasPassword = !string.IsNullOrEmpty(staff.PasswordHash),
        IsGoogleLinked = !string.IsNullOrEmpty(staff.GoogleSub),
        FullName = staff.FullName,
        Email = staff.Email,
        PhoneNumber = staff.PhoneNumber,
        AvatarUrl = staff.AvatarUrl,
        CreatedAt = staff.CreatedAt,
        Status = staff.Status,
        EmailVerifiedAt = staff.EmailVerifiedAt,
        Position = staff.Position,
        StaffCode = staff.StaffCode,
        AssignedArea = staff.AssignedArea
    };
}

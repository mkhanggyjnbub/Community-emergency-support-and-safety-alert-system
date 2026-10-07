using SOS.BLL.DTOs.Profile;
using SOS.DAL.Entities;

namespace SOS.BLL.Mappings;

internal static class ProfileMappings
{
    public static ProfileResponse ToProfileResponse(this AppUser user) => new()
    {
        Id = user.AppUserId,
        FullName = user.FullName,
        Email = user.Email,
        PhoneNumber = user.PhoneNumber,
        AvatarUrl = user.AvatarUrl,
        CreatedAt = user.CreatedAt,
        ConnectionCode = user.ConnectionCode,
        CredibilityScore = user.CredibilityScore
    };

    public static ProfileResponse ToProfileResponse(this Staff staff) => new()
    {
        Id = staff.StaffId,
        FullName = staff.FullName,
        Email = staff.Email,
        PhoneNumber = staff.PhoneNumber,
        AvatarUrl = staff.AvatarUrl,
        CreatedAt = staff.CreatedAt,
        Position = staff.Position,
        StaffCode = staff.StaffCode,
        AssignedArea = staff.AssignedArea
    };
}

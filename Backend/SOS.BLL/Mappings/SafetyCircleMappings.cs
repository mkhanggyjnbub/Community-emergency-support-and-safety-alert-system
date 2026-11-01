using SOS.BLL.DTOs.SafetyCircles;
using SOS.DAL.Entities;

namespace SOS.BLL.Mappings;

internal static class SafetyCircleMappings
{
    public static SafetyCircleOverviewResponse ToOverviewResponse(this SafetyCircle circle) => new()
    {
        CircleId = circle.CircleId,
        CircleName = circle.CircleName,
        Owner = new SafetyCircleOwnerResponse
        {
            UserId = circle.OwnerUserId,
            ConnectionCode = circle.OwnerUser.ConnectionCode,
            FullName = circle.OwnerUser.FullName,
            UserType = circle.OwnerUser.UserType,
            PhoneNumber = circle.OwnerUser.PhoneNumber,
            DateOfBirth = circle.OwnerUser.DateOfBirth,
            Gender = circle.OwnerUser.Gender,
            Address = circle.OwnerUser.Address,
            AvatarUrl = circle.OwnerUser.AvatarUrl
        },
        Members = circle.SafetyCircleMembers
            .OrderBy(member => member.JoinedAt ?? member.InvitedAt)
            .ThenBy(member => member.CircleMemberId)
            .Select(member => new SafetyCircleOverviewMemberResponse
            {
                CircleMemberId = member.CircleMemberId,
                UserId = member.MemberUserId,
                ConnectionCode = member.MemberUser.ConnectionCode,
                FullName = member.MemberUser.FullName,
                EvocativeName = member.EvocativeName,
                UserType = member.MemberUser.UserType,
                PhoneNumber = member.MemberUser.PhoneNumber,
                DateOfBirth = member.MemberUser.DateOfBirth,
                Gender = member.MemberUser.Gender,
                Address = member.MemberUser.Address,
                Status = member.Status,
                LocationSharingConsent = member.LocationSharingConsent,
                AvatarUrl = member.MemberUser.AvatarUrl
            })
            .ToList()
    };

    public static SafetyCircleMembershipResponse ToMembershipResponse(
        this SafetyCircleMember member) => new()
    {
        CircleId = member.CircleId,
        CircleName = member.Circle.CircleName,
        OwnerName = member.Circle.OwnerUser.FullName,
        OwnerUserType = member.Circle.OwnerUser.UserType,
        OwnerPhoneNumber = member.Circle.OwnerUser.PhoneNumber,
        OwnerDateOfBirth = member.Circle.OwnerUser.DateOfBirth,
        OwnerGender = member.Circle.OwnerUser.Gender,
        OwnerAddress = member.Circle.OwnerUser.Address,
        OwnerAvatarUrl = member.Circle.OwnerUser.AvatarUrl,
        Status = member.Status,
        JoinedAt = member.JoinedAt,
        LocationSharingConsent = member.LocationSharingConsent,
        Members = member.Status == "accepted"
            ? member.Circle.SafetyCircleMembers
                .Where(other => other.Status == "accepted")
                .OrderBy(other => other.JoinedAt)
                .Select(other => new SafetyCircleParticipantResponse
                {
                    UserId = other.MemberUserId,
                    FullName = other.MemberUser.FullName,
                    UserType = other.MemberUser.UserType,
                    PhoneNumber = other.MemberUser.PhoneNumber,
                    DateOfBirth = other.MemberUser.DateOfBirth,
                    Gender = other.MemberUser.Gender,
                    Address = other.MemberUser.Address,
                    AvatarUrl = other.MemberUser.AvatarUrl
                })
                .ToList()
            : []
    };

    public static SafetyCircleMemberResponse ToResponse(this SafetyCircleMember member) => new()
    {
        CircleMemberId = member.CircleMemberId,
        MemberUserId = member.MemberUserId,
        FullName = member.MemberUser.FullName,
        AvatarUrl = member.MemberUser.AvatarUrl,
        EvocativeName = member.EvocativeName,
        Status = member.Status
    };

    public static SafetyCircleJoinPreviewResponse ToJoinPreviewResponse(
        this SafetyCircle circle) => new()
    {
        ConnectionCode = circle.OwnerUser.ConnectionCode,
        CircleName = circle.CircleName,
        OwnerName = circle.OwnerUser.FullName
    };

    public static SafetyCircleJoinRequestResponse ToJoinRequestResponse(
        this SafetyCircle circle,
        SafetyCircleMember member) => new()
    {
        CircleMemberId = member.CircleMemberId,
        CircleName = circle.CircleName,
        OwnerName = circle.OwnerUser.FullName,
        Status = member.Status
    };
}
